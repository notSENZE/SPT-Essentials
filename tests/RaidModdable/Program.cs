using System.Reflection;
using EFT.UI;
using EFT.UI.DragAndDrop;
using SlotLockState = Il2CppSystem.Collections.Generic.KeyValuePair<EFT.UI.DragAndDrop.EModLockedState, EFT.UI.DragAndDrop.ModSlotView.TooltipData>;
using Comfort.Common;
using Diz.LanguageExtensions;
using EFT;
using EFT.InventoryLogic;
using SPTEssentials.Client;
using SPTEssentials.Client.RaidModdable;

const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;
var module = typeof(RaidModdableModule);
var patch = module.GetNestedType("MovePathCheckPatch", BindingFlags.NonPublic);
var prefix = patch.GetMethod("Prefix", Hidden);
var postfix = patch.GetMethod("Postfix", Hidden);
var finalizer = patch.GetMethod("Finalizer", Hidden);
var allowed = module.GetMethod("CanUseMultitool", Hidden);
var passed = 0;
void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
    passed++;
}
void Setup(bool tool = true)
{
    InGameStatus.InRaid = true;
    SPTEssentialsPlugin.Settings.EnableRaidModdable.Value = true;
    Singleton<GameWorld>.Instance = new();
    if (tool) Singleton<GameWorld>.Instance.MainPlayer.Inventory.AllRealPlayerItems.Add(new Item { StringTemplateId = "544fb5454bdc2df8738b456a" });
}
bool Allowed(Mod item) => (bool)allowed.Invoke(null, new object[] { item });
Option<None> CheckMove(Item item, bool required)
{
    object[] args = { item, null };
    prefix.Invoke(null, args);
    try
    {
        var result = ItemManipulator.MovePathCheck(item, new ItemAddress { Slot = new Slot { Required = required } }, new());
        object[] after = { item, result };
        postfix.Invoke(null, after);
        return (Option<None>)after[1];
    }
    finally { finalizer.Invoke(null, new[] { args[1] }); }
}

Setup();
var grip = new Mod { ToolModdable = true };
Check(Allowed(grip), "A tool-moddable grip must be eligible with a Leatherman.");
Check(!CheckMove(grip, false).Failed, "MovePathCheck must see the temporary RaidModdable flag before the native NotRaidModdable check.");
Check(!grip.Template.RaidModdable, "The template must be restored after moving a non-vital attachment.");
Check(!CheckMove(grip, true).Failed, "A vital attachment must be movable with the required tool.");
Check(!grip.Template.RaidModdable, "The template must also be restored after bypassing the vital-slot error.");
var handguard = new Mod { Template = new ModTemplate { ParentId = "55818a104bdc2db9688b4569" } };
Check(Allowed(handguard) && !CheckMove(handguard, true).Failed, "A handguard must be eligible even without the ToolModdable flag.");
Check(!Allowed(new Mod()), "Unrelated non-tool-moddable parts must keep their restrictions.");
Check(!Allowed(null), "A missing mod must not be eligible.");
Setup(false);
Check(CheckMove(grip, false).Error is NotRaidModdableError, "Without a Leatherman, the original NotRaidModdable error must remain.");
Check(!grip.Template.RaidModdable, "Rejected operations must leave the template unchanged.");
Setup();
InGameStatus.InRaid = false;
Check(!Allowed(grip), "Out-of-raid checks must not modify shared templates.");
InGameStatus.InRaid = true;
SPTEssentialsPlugin.Settings.EnableRaidModdable.Value = false;
Check(!Allowed(grip), "A disabled module must not change behavior.");
Setup();
Singleton<GameWorld>.Instance.MainPlayer.IsYourPlayer = false;
Check(!Allowed(grip), "Other players must not inherit the local tool allowance.");
Setup();
object[] unrelated = { grip, (Option<None>)new UnrelatedError() };
postfix.Invoke(null, unrelated);
Check(((Option<None>)unrelated[1]).Error is UnrelatedError, "Unrelated move errors must remain intact.");

object[] outer = { grip, null };
prefix.Invoke(null, outer);
object[] inner = { grip, null };
prefix.Invoke(null, inner);
finalizer.Invoke(null, new[] { inner[1] });
Check(grip.Template.RaidModdable, "A nested operation must retain the outer operation's temporary flag.");
finalizer.Invoke(null, new[] { outer[1] });
Check(!grip.Template.RaidModdable, "Finishing the outer operation must restore the original template.");

Setup();
var chargingHandle = new Mod { Template = new ModTemplate { ParentId = "55818a6f4bdc2db9688b456b" } };
Check(Allowed(chargingHandle) && !CheckMove(chargingHandle, false).Failed,
    "A charging handle with ToolModdable=false must work by category, without a weapon-ID exception.");
Check(!chargingHandle.Template.RaidModdable, "The charging handle template must be restored after moving.");
var otherGrip = new Mod { Template = new ModTemplate { ParentId = "55818a684bdc2ddd698b456d" } };
Check(Allowed(otherGrip), "Pistol grips with ToolModdable=false must work across weapons by category.");
var barrel = new Mod { ToolModdable = true, Template = new ModTemplate { ParentId = "unrelated-category" } };
Check(Allowed(barrel), "Tool-moddable parts from other categories must retain the original general allowance.");

var lockPatch = module.GetNestedType("ModSlotLockPatch", BindingFlags.NonPublic).GetMethod("Postfix", Hidden);
SlotLockState UiState(Slot slot, EModLockedState state = EModLockedState.RaidLock, bool chamberLocked = false)
{
    var before = new SlotLockState(state, new ModSlotView.TooltipData { ItemName = "Test attachment", Error = "Original lock" });
    object[] args = { new ItemSpecificationPanel { ChamberLocked = chamberLocked }, slot, before };
    lockPatch.Invoke(null, args);
    return (SlotLockState)args[2];
}
Check(UiState(new Slot { ContainedItem = handguard, Required = true }).Key == EModLockedState.Unlocked,
    "The item viewer must unlock an eligible handguard even when the slot is vital.");
var uiHandle = UiState(new Slot { ContainedItem = chargingHandle });
Check(uiHandle.Key == EModLockedState.Unlocked && uiHandle.Value.ItemName == "Test attachment" && uiHandle.Value.Error == "",
    "A charging handle must unlock in the viewer while keeping its name and clearing the raid-lock tooltip.");
Check(!chargingHandle.Template.RaidModdable, "The UI correction must not leave the template changed.");
Check(UiState(new Slot { ContainedItem = otherGrip }).Key == EModLockedState.Unlocked,
    "The viewer must apply the same generic pistol-grip rule.");
Check(UiState(new Slot { ID = "mod_handguard", Required = true }).Key == EModLockedState.Unlocked,
    "An empty vital weapon attachment slot must remain available for reinstallation with a multitool.");
Check(UiState(new Slot { ContainedItem = handguard, Locked = true }).Key == EModLockedState.RaidLock,
    "A genuinely locked slot must remain locked.");
Check(UiState(new Slot { ContainedItem = handguard }, EModLockedState.TraderLock).Key == EModLockedState.TraderLock,
    "Trader restrictions must remain unchanged.");
Check(UiState(new Slot { ContainedItem = handguard }, EModLockedState.ChamberUnchecked).Key == EModLockedState.ChamberUnchecked,
    "Unchecked chamber restrictions must remain unchanged.");
Check(UiState(new Slot { ContainedItem = handguard }, chamberLocked: true).Key == EModLockedState.RaidLock,
    "The native chamber lock must not be bypassed.");
Check(UiState(new Slot { ContainedItem = new Mod() }).Key == EModLockedState.RaidLock,
    "An unrelated restricted mod must remain locked in the viewer.");
Check(UiState(new Slot { ContainedItem = new Item() }).Key == EModLockedState.RaidLock,
    "Non-mod items must remain locked.");
Check(UiState(new Slot { ID = "chamber_000" }).Key == EModLockedState.RaidLock,
    "An empty chamber must not be unlocked as an attachment slot.");
Check(UiState(new Slot { ID = "mod_handguard", ParentItem = new Item() }).Key == EModLockedState.RaidLock,
    "An attachment-like slot on an unrelated item must not be unlocked.");
Setup(false);
Check(!Allowed(chargingHandle) && UiState(new Slot { ContainedItem = handguard }).Key == EModLockedState.RaidLock,
    "Without a Leatherman, both movement and viewer restrictions must remain.");
Setup();
InGameStatus.InRaid = false;
Check(UiState(new Slot { ContainedItem = handguard }).Key == EModLockedState.RaidLock,
    "The new UI patch must not alter checks outside a raid.");
Setup();
SPTEssentialsPlugin.Settings.EnableRaidModdable.Value = false;
Check(UiState(new Slot { ContainedItem = handguard }).Key == EModLockedState.RaidLock,
    "Disabling Raid Moddable must also disable the UI allowance.");

Console.WriteLine($"Raid Modding: {passed} checks passed. These use the actual module with test substitutes, not the EFT runtime.");

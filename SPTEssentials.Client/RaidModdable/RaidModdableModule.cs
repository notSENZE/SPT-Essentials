using System;
using System.Linq;
using System.Reflection;
using Comfort.Common;
using Diz.LanguageExtensions;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using SlotLockState = Il2CppSystem.Collections.Generic.KeyValuePair<EFT.UI.DragAndDrop.EModLockedState, EFT.UI.DragAndDrop.ModSlotView.TooltipData>;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace SPTEssentials.Client.RaidModdable;

internal sealed class RaidModdableModule : ClientModule
{
    private const string MultitoolTemplateId = "544fb5454bdc2df8738b456a";
    private const string HandguardParentId = "55818a104bdc2db9688b4569";
    private const string PistolGripParentId = "55818a684bdc2ddd698b456d";
    private const string ChargingHandleParentId = "55818a6f4bdc2db9688b456b";
    protected override string Name => "Raid Moddable";

    protected override void Enable()
    {
        Patch(new CanBeMovedPatch());
        Patch(new MovePathCheckPatch());
        Patch(new CompoundApplyPatch());
        Patch(new ModSlotLockPatch());
    }

    private static bool CanUseMultitool(Mod mod) => CanModifyWithMultitool(mod) && HasMultitool();

    private static bool CanModifyWithMultitool(Mod mod)
    {
        if (mod == null) return false;
        var parent = mod.Template?.ParentId?.ToString();
        return mod.ToolModdable
            || string.Equals(parent, HandguardParentId, StringComparison.OrdinalIgnoreCase)
            || string.Equals(parent, PistolGripParentId, StringComparison.OrdinalIgnoreCase)
            || string.Equals(parent, ChargingHandleParentId, StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasMultitool()
    {
        if (!SPTEssentialsPlugin.Settings.EnableRaidModdable.Value || !InGameStatus.InRaid
            || !Singleton<GameWorld>.Instantiated)
        {
            return false;
        }
        var player = Singleton<GameWorld>.Instance?.MainPlayer;
        return player != null && player.IsYourPlayer && player.Inventory?.AllRealPlayerItems != null
            && player.Inventory.AllRealPlayerItems.Any(item => item != null && item.StringTemplateId == MultitoolTemplateId);
    }

    private static TemplateState AllowForOperation(Mod mod)
    {
        if (!CanUseMultitool(mod)) return null;
        var state = new TemplateState { Template = mod.Template, RaidModdable = mod.Template.RaidModdable };
        state.Template.RaidModdable = true;
        return state;
    }

    private sealed class TemplateState
    {
        internal ModTemplate Template;
        internal bool RaidModdable;
        internal void Restore() => Template.RaidModdable = RaidModdable;
    }

    private sealed class CanBeMovedPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(Mod), nameof(Mod.CanBeMoved));

        [PatchPrefix]
        private static void Prefix(Mod __instance, out TemplateState __state) => __state = AllowForOperation(__instance);

        [PatchPostfix]
        private static void Postfix(TemplateState __state, ref Option<bool> __result)
        {
            if (__state != null && __result.Failed && __result.Error is CannotModifyVitalInRaidError) __result = true;
        }

        [PatchFinalizer]
        private static void Finalizer(TemplateState __state) => __state?.Restore();
    }

    private sealed class MovePathCheckPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(ItemManipulator), nameof(ItemManipulator.MovePathCheck),
            new[] { typeof(Item), typeof(ItemAddress), typeof(ItemController) });

        [PatchPrefix]
        private static void Prefix(Item __0, out TemplateState __state) => __state = AllowForOperation(__0 as Mod);

        [PatchPostfix]
        private static void Postfix(Item __0, ref Option<None> __result)
        {
            if (__0 is Mod mod && CanUseMultitool(mod) && __result.Failed && __result.Error is CannotModifyVitalInRaidError) __result = None._;
        }

        [PatchFinalizer]
        private static void Finalizer(TemplateState __state) => __state?.Restore();
    }

    private sealed class CompoundApplyPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(CompoundItem), nameof(CompoundItem.Apply),
            new[] { typeof(ItemController), typeof(Item), typeof(int), typeof(bool) });

        [PatchPrefix]
        private static void Prefix(Item item, out TemplateState __state) => __state = AllowForOperation(item as Mod);

        [PatchPostfix]
        private static void Postfix(CompoundItem __instance, ItemController itemController, Item item, bool simulate,
            TemplateState __state, ref OperationResult __result)
        {
            if (__state == null || __result.Succeeded || __result.Error is not NotModdableWithoutMultitoolError) return;
            foreach (var slot in __instance.AllSlots)
            {
                if (!slot.Required || !slot.CanAccept(item)) continue;
                var move = ItemManipulator.Move(item, slot.CreateItemAddress(), itemController, simulate);
                if (move.Succeeded)
                {
                    __result = move;
                    return;
                }
            }
        }

        [PatchFinalizer]
        private static void Finalizer(TemplateState __state) => __state?.Restore();
    }

    private sealed class ModSlotLockPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(ItemSpecificationPanel),
            nameof(ItemSpecificationPanel.GetModLockedState), new[] { typeof(Slot) });

        [PatchPostfix]
        private static void Postfix(ItemSpecificationPanel __instance, Slot slot, ref SlotLockState __result)
        {
            if (__result.Key != EModLockedState.RaidLock || slot == null || slot.Locked || !HasMultitool()) return;
            if (slot.ContainedItem is Mod mod)
            {
                if (!CanModifyWithMultitool(mod)) return;
            }
            else if (slot.ContainedItem != null || !(slot.ParentItem is Weapon || slot.ParentItem is Mod)
                || !slot.ID.StartsWith("mod_", StringComparison.Ordinal))
            {
                return;
            }
            if (__instance.IsChamberLocked(slot)) return;

            __result = new SlotLockState(EModLockedState.Unlocked, new ModSlotView.TooltipData
            {
                ItemName = __result.Value?.ItemName ?? string.Empty,
                Error = string.Empty
            });
        }
    }

}

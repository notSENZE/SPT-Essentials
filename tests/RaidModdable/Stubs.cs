using System.Reflection;
using Diz.LanguageExtensions;

namespace SPTushonka.Reflection.Patching
{
    internal abstract class ModulePatch { protected abstract MethodBase GetTargetMethod(); }
    internal sealed class PatchPrefix : Attribute { }
    internal sealed class PatchPostfix : Attribute { }
    internal sealed class PatchFinalizer : Attribute { }
}
namespace HarmonyLib
{
    internal static class AccessTools
    {
        internal static MethodInfo Method(Type type, string name, Type[] parameters = null) => parameters == null ? type.GetMethod(name) : type.GetMethod(name, parameters);
    }
}
namespace SPTEssentials.Client
{
    internal abstract class ClientModule
    {
        protected abstract string Name { get; }
        protected abstract void Enable();
        protected void Patch(object patch) { }
    }
    internal static class SPTEssentialsPlugin
    {
        internal static Settings Settings = new();
    }
    internal class Settings { internal Setting EnableRaidModdable = new(); }
    internal class Setting { internal bool Value = true; }
}
namespace Comfort.Common
{
    internal static class Singleton<T>
    {
        public static T Instance;
        public static bool Instantiated => Instance != null;
    }
}
namespace EFT
{
    internal static class InGameStatus { public static bool InRaid = true; }
    internal class GameWorld { public Player MainPlayer = new(); }
    internal class Player { public bool IsYourPlayer = true; public Inventory Inventory = new(); }
    internal class Inventory { public List<InventoryLogic.Item> AllRealPlayerItems = new(); }
}
namespace Diz.LanguageExtensions
{
    internal class Error { }
    internal struct None { internal static None _ = new(); }
    internal struct Option<T>
    {
        public Error Error;
        public bool Failed => Error != null;
        public static implicit operator Option<T>(T value) => new();
        public static implicit operator Option<T>(Error error) => new() { Error = error };
    }
    internal class OperationResult
    {
        public bool Succeeded;
        public Error Error { get; set; }
    }
}
namespace EFT.InventoryLogic
{
    internal class Item { public string StringTemplateId; }
    internal class Mod : Item
    {
        public bool ToolModdable;
        public ModTemplate Template = new();
        public Option<bool> CanBeMoved(IContainer target) => true;
    }
    internal class ModTemplate { public bool RaidModdable; public string ParentId; }
    internal interface IContainer { }
    internal class ItemAddress { public Slot Slot; }
    internal class ItemController { }
    internal class Slot : IContainer
    {
        public bool Required;
        public bool Locked;
        public string ID = "mod_test";
        public Item ParentItem = new Weapon();
        public Item ContainedItem;
        public bool Accepts { get; set; }
        public bool CanAccept(Item item) => Accepts;
        public ItemAddress CreateItemAddress() => new() { Slot = this };
    }
    internal class CompoundItem : Item
    {
        public List<Slot> AllSlots = new();
        public OperationResult Apply(ItemController controller, Item item, int count, bool simulate) => new();
    }
    internal class CannotModifyVitalInRaidError : Error { }
    internal class NotRaidModdableError : Error { }
    internal class NotModdableWithoutMultitoolError : Error { }
    internal class UnrelatedError : Error { }
    internal static class ItemManipulator
    {
        public static bool MoveSucceeded = true;
        public static bool LastSimulate;
        public static Option<None> MovePathCheck(Item item, ItemAddress to, ItemController controller)
        {
            if (EFT.InGameStatus.InRaid)
            {
                if (item is Mod mod && !mod.Template.RaidModdable) return new NotRaidModdableError();
                if (to.Slot.Required) return new CannotModifyVitalInRaidError();
            }
            return None._;
        }
        public static OperationResult Move(Item item, ItemAddress address, ItemController controller, bool simulate)
        {
            LastSimulate = simulate;
            return new() { Succeeded = MoveSucceeded };
        }
    }
}

namespace EFT.InventoryLogic
{
    internal class Weapon : CompoundItem { }
}
namespace Il2CppSystem.Collections.Generic
{
    internal class KeyValuePair<TKey, TValue>
    {
        public TKey Key { get; }
        public TValue Value { get; }
        public KeyValuePair(TKey key, TValue value) { Key = key; Value = value; }
    }
}
namespace EFT.UI.DragAndDrop
{
    internal enum EModLockedState { Unlocked, TraderLock, RaidLock, ChamberUnchecked }
    internal class ModSlotView
    {
        internal class TooltipData { public string ItemName; public string Error; }
    }
}
namespace EFT.UI
{
    internal class ItemSpecificationPanel
    {
        public bool ChamberLocked;
        public bool IsChamberLocked(InventoryLogic.Slot slot) => ChamberLocked;
        public Il2CppSystem.Collections.Generic.KeyValuePair<DragAndDrop.EModLockedState, DragAndDrop.ModSlotView.TooltipData>
            GetModLockedState(InventoryLogic.Slot slot) => new(DragAndDrop.EModLockedState.RaidLock, new());
    }
}

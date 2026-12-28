using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using EFT;
using Comfort.Common;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace SPTEssentials.Client.Sprint;

internal sealed class SprintWhilePackingMagazinesModule : ClientModule
{
    private const string ControllerTypeName = "ContinuousLoadAmmo.Controllers.LoadAmmoController";
    [ThreadStatic] private static int _packingCallDepth;
    private static bool _sprintConditionWasApplied;
    private static bool _speedLimitWasApplied;
    private static MethodBase _moveNext;
    protected override string Name => "Sprint While Packing Magazines";

    protected override void Enable()
    {
        if (!IL2CPPChainloader.Instance.Plugins.TryGetValue("com.ozen.continuousloadammo", out var plugin)) return;
        var controller = plugin.Instance.GetType().Assembly.GetType(ControllerTypeName);
        if (controller == null) return;
        var method = AccessTools.Method(controller, "SetPlayerStateAsync", new[] { typeof(bool) });
        var stateMachine = method?.GetCustomAttribute<AsyncStateMachineAttribute>()?.StateMachineType;
        _moveNext = stateMachine == null ? null : AccessTools.Method(stateMachine, "MoveNext");
        if (_moveNext == null)
        {
            SPTEssentialsPlugin.Log.LogWarning("Continuous Load Ammo has an unsupported state handler; sprint compatibility is inactive.");
            return;
        }
        Patch(new PackingCallPatch());
        Patch(new SetConditionPatch());
        Patch(new SetSpeedPatch());
    }

    private sealed class SpeedState
    {
        internal MovementContext Movement;
        internal float Speed;
        internal bool HasTiming;
        internal float Timing;
    }

    private sealed class PackingCallPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => _moveNext;
        [PatchPrefix]
        private static void Prefix(out SpeedState __state)
        {
            __state = null;
            var movement = Singleton<GameWorld>.Instantiated ? Singleton<GameWorld>.Instance.MainPlayer?.MovementContext : null;
            if (movement != null && !_speedLimitWasApplied && movement._speedLimits.TryGetValue((Player.ESpeedLimit)0, out var speed))
            {
                __state = new SpeedState { Movement = movement, Speed = speed };
                __state.HasTiming = movement._speedLimitTimings.TryGetValue((Player.ESpeedLimit)0, out __state.Timing);
            }
            _packingCallDepth++;
        }
        [PatchFinalizer]
        private static void Finalizer(SpeedState __state)
        {
            _packingCallDepth--;
            if (__state != null && !__state.Movement._speedLimits.ContainsKey((Player.ESpeedLimit)0))
            {
                __state.Movement._speedLimits[(Player.ESpeedLimit)0] = __state.Speed;
                if (__state.HasTiming) __state.Movement._speedLimitTimings[(Player.ESpeedLimit)0] = __state.Timing;
                __state.Movement.MarkSpeedLimitForUpdate();
            }
        }
    }

    private sealed class SetConditionPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(MovementContext), nameof(MovementContext.SetPhysicalCondition));
        [PatchPrefix]
        private static bool Prefix(EPhysicalCondition c, bool val, ref bool __result)
        {
            if (_packingCallDepth == 0 || c != EPhysicalCondition.SprintDisabled) return true;
            if (val)
            {
                _sprintConditionWasApplied = !SPTEssentialsPlugin.Settings.EnableSprintWhilePackingMagazines.Value;
                if (_sprintConditionWasApplied) return true;
            }
            else if (_sprintConditionWasApplied)
            {
                _sprintConditionWasApplied = false;
                return true;
            }
            __result = false;
            return false;
        }
    }

    private sealed class SetSpeedPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(MovementContext), nameof(MovementContext.ChangeSpeedLimit),
            new[] { typeof(float), typeof(Player.ESpeedLimit) });
        [PatchPrefix]
        private static bool Prefix()
        {
            if (_packingCallDepth == 0) return true;
            _speedLimitWasApplied = !SPTEssentialsPlugin.Settings.EnableSprintWhilePackingMagazines.Value;
            return _speedLimitWasApplied;
        }
    }

}

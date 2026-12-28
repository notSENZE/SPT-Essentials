using SPTushonka.Reflection.Patching;
using System.Reflection;
using EFT.Hideout;
using HarmonyLib;

namespace SPTEssentials.Client.AirFilter;

internal sealed class RaidOnlyAirFilterModule : ClientModule
{

    protected override string Name => "Smart Air Filter";

    protected override void Enable()
    {
        Patch(new AirFilterStartPatch());
        Patch(new AirFilterUpdatePatch());
    }

    private sealed class AirFilterStartPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(AirFilteringUnitBehaviour), nameof(AirFilteringUnitBehaviour.Start), new[] { typeof(float) });

        [PatchPrefix]
        private static void Prefix(ref float profileDecayTime)
        {
            if (!SPTEssentialsPlugin.Settings.EnableSmartAirFilter.Value)
            {
                return;
            }

            profileDecayTime = 0f;
        }
    }

    private sealed class AirFilterUpdatePatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(AirFilteringUnitBehaviour), nameof(AirFilteringUnitBehaviour.Update), new[] { typeof(float) });

        [PatchPrefix]
        private static void Prefix(AirFilteringUnitBehaviour __instance, out ConsumptionState __state)
        {
            __state = default;
            if (!SPTEssentialsPlugin.Settings.EnableSmartAirFilter.Value)
            {
                return;
            }

            var consumer = __instance?.ResourceConsumer;
            if (consumer == null)
            {
                return;
            }

            __state = new ConsumptionState(true, consumer, consumer.Consumption);
            consumer.Consumption = 0f;
        }

        [PatchPostfix]
        private static void Postfix(ConsumptionState __state)
        {
            if (__state.Applied && __state.Consumer != null)
            {
                __state.Consumer.Consumption = __state.OriginalConsumption;
            }
        }
    }

    private readonly struct ConsumptionState
    {
        internal ConsumptionState(bool applied, ResourceConsumer consumer, float originalConsumption)
        {
            Applied = applied;
            Consumer = consumer;
            OriginalConsumption = originalConsumption;
        }

        internal bool Applied { get; }
        internal ResourceConsumer Consumer { get; }
        internal float OriginalConsumption { get; }
    }
}

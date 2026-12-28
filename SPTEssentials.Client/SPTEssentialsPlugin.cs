using System;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using UnityEngine;
using BepInEx.Logging;
using SPTEssentials.Client.AirFilter;
using SPTEssentials.Client.AttachmentMover;
using SPTEssentials.Client.Breacher;
using SPTEssentials.Client.CompactHud;
using SPTEssentials.Client.FieldRepair;
using SPTEssentials.Client.Pause;
using SPTEssentials.Client.RaidModdable;
using SPTEssentials.Client.Reload;
using SPTEssentials.Client.SpecialSlots;
using SPTEssentials.Client.Sprint;
using SPTEssentials.Client.Tripwire;

namespace SPTEssentials.Client;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
[BepInDependency("com.sptushonka.core", ">=5.0.0")]
[BepInDependency("com.wtt.commonlib", ">=4.0.0")]
[BepInDependency("com.ozen.continuousloadammo", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class SPTEssentialsPlugin : BasePlugin
{
    internal const string PluginGuid = "com.senze.sptessentials";
    internal const string PluginName = "Senze - SPT-Essentials";
    internal const string PluginVersion = "2.0.0";

    internal new static ManualLogSource Log { get; private set; }
    internal static EssentialsConfig Settings { get; private set; }
    internal static SPTEssentialsPlugin Instance { get; private set; }

    internal EssentialsBehaviour Behaviour { get; private set; }

    public override void Load()
    {
        Il2CppInterop.Runtime.Injection.ClassInjector.RegisterTypeInIl2Cpp<PlacedBreachingCharge>();
        Instance = this;
        Log = base.Log;
        Settings = new EssentialsConfig(Config);
        CompactHudSettings.Bind(Config, Settings.EnableCompactHud);
        Behaviour = AddComponent<EssentialsBehaviour>();
        Behaviour.Initialize();
        Log.LogInfo($"{PluginName} {PluginVersion} loaded for SPT 5.0.x.");
    }

    public override bool Unload()
    {
        Behaviour.Shutdown();
        ClientModule.DisablePatches();
        BreachingChargeIconModule.ReleaseAssets();
        UnityEngine.Object.Destroy(Behaviour);
        Instance = null;
        return true;
    }
}

public sealed class EssentialsBehaviour : MonoBehaviour
{
    public EssentialsBehaviour(IntPtr pointer) : base(pointer) { }

    private RaidPauseModule _pause;
    private CompactHudController _compactHud;
    private BreacherModule _breacher;
    private BreachingChargeModule _breachingCharge;
    private AttachmentMoverModule _attachmentMover;

    internal void Initialize()
    {
        _pause = new RaidPauseModule();
        _compactHud = new CompactHudController();
        _breacher = new BreacherModule();
        _breachingCharge = new BreachingChargeModule();
        _attachmentMover = new AttachmentMoverModule();

        _pause.EnableSafely();
        new MagazineRetentionModule().EnableSafely();
        new KeepTripwireKitModule().EnableSafely();
        new ExtraSpecialSlotsLayoutModule().EnableSafely();
        new FieldArmorRepairModule().EnableSafely();
        new RaidOnlyAirFilterModule().EnableSafely();
        new RaidModdableModule().EnableSafely();
        new SprintWhileHealingModule().EnableSafely();
        new SprintWhilePackingMagazinesModule().EnableSafely();
        _breacher.EnableSafely();
        _breachingCharge.EnableSafely();
        new BreachingChargeIconModule().EnableSafely();
        _attachmentMover.EnableSafely();

    }

    private void Update()
    {
        _pause?.Update();
        _compactHud?.Tick();
        _breachingCharge?.Update();
        _attachmentMover?.Update();
    }

    private void LateUpdate()
    {
        _attachmentMover?.LateUpdate();
    }

    private void OnGUI()
    {
        _pause?.OnGui();
        _compactHud?.Draw();
        _breachingCharge?.OnGui();
        _attachmentMover?.Draw();
    }

    internal void Shutdown()
    {
        _pause?.Shutdown();
        _compactHud?.Dispose();
        _breacher?.Shutdown();
        _breachingCharge?.Shutdown();
        _attachmentMover?.Shutdown();
    }
}

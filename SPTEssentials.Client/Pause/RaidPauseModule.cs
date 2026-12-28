using SPTushonka.Reflection.Patching;
using System.Reflection;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Comfort.Common;
using EFT;
using EFT.UI.BattleTimer;
using HarmonyLib;
using UnityEngine;

namespace SPTEssentials.Client.Pause;

internal sealed class RaidPauseModule : ClientModule
{

    protected override string Name => "Raid Pause";

    protected override void Enable()
    {
        Patch(new GameTimerStartPatch());
        Patch(new TimerPanelShowPatch());
        Patch(new WorldTickPatch());
        Patch(new OtherWorldTickPatch());
        Patch(new EndByTimerPatch());
        Patch(new MainTimerPanelPatch());
    }

    internal void Update()
    {
        var raidActive = RaidPauseController.IsRaidActive();
        if (!SPTEssentialsPlugin.Settings.EnableRaidPause.Value)
        {
            RaidPauseController.Resume();
            return;
        }

        if (RaidPauseController.IsPaused && !raidActive)
        {
            RaidPauseController.Resume();
            return;
        }

        if (IsPauseShortcutDown())
        {
            RaidPauseController.Toggle();
        }
    }

    private static bool IsPauseShortcutDown()
    {
        var shortcut = SPTEssentialsPlugin.Settings.PauseShortcut.Value;
        if (shortcut.IsDown())
        {
            return true;
        }

        return !shortcut.Modifiers.Any() && Input.GetKeyDown(shortcut.MainKey);
    }

    internal void OnGui()
    {
        RaidPauseController.DrawOverlay();
    }

    internal void Shutdown()
    {
        RaidPauseController.Resume();
    }

    private sealed class GameTimerStartPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(GameTimer), nameof(GameTimer.Start));

        [PatchPostfix]
        private static void Postfix(GameTimer __instance)
        {
            RaidPauseController.RegisterTimer(__instance);
        }
    }

    private sealed class TimerPanelShowPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(TimerPanel), nameof(TimerPanel.Show), new[] { typeof(Il2CppSystem.DateTime), typeof(Il2CppSystem.Text.StringBuilder) });

        [PatchPostfix]
        private static void Postfix(TimerPanel __instance)
        {
            RaidPauseController.RegisterTimerPanel(__instance);
        }
    }

    private sealed class WorldTickPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(GameWorld), nameof(GameWorld.DoWorldTick));

        [PatchPrefix]
        private static bool Prefix()
        {
            return !RaidPauseController.IsPaused;
        }
    }

    private sealed class OtherWorldTickPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(GameWorld), nameof(GameWorld.SafePlayerOperation));

        [PatchPrefix]
        private static bool Prefix()
        {
            return !RaidPauseController.IsPaused;
        }
    }

    private sealed class EndByTimerPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(EndByTimerScenario), nameof(EndByTimerScenario.Update));

        [PatchPrefix]
        private static bool Prefix()
        {
            return !RaidPauseController.IsPaused;
        }
    }

    private sealed class MainTimerPanelPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(MainTimerPanel), nameof(MainTimerPanel.UpdateTimer));

        [PatchPrefix]
        private static bool Prefix(MainTimerPanel __instance)
        {
            if (!RaidPauseController.IsPaused)
            {
                return true;
            }

            if (__instance.TimerText != null)
            {
                __instance.TimerText.text = "PAUSED";
            }

            return false;
        }
    }
}

internal static class RaidPauseController
{
    private static readonly HashSet<GameTimer> Timers = new HashSet<GameTimer>();
    private static readonly HashSet<TimerPanel> TimerPanels = new HashSet<TimerPanel>();

    private static DateTime _pausedAt;
    private static float _previousTimeScale = 1f;
    private static GameDateTime _lockedGameDateTime;
    private static GUIStyle _overlayStyle;

    internal static bool IsPaused { get; private set; }

    internal static void RegisterTimer(GameTimer timer)
    {
        if (timer != null)
        {
            Timers.Add(timer);
        }
    }

    internal static void RegisterTimerPanel(TimerPanel timerPanel)
    {
        if (timerPanel != null)
        {
            TimerPanels.Add(timerPanel);
        }
    }

    internal static void Toggle()
    {
        if (IsPaused)
        {
            Resume();
        }
        else
        {
            Pause();
        }
    }

    internal static bool IsRaidActive()
    {
        try
        {
            return Singleton<GameWorld>.Instantiated
                && Singleton<GameWorld>.Instance?.MainPlayer != null;
        }
        catch
        {
            return false;
        }
    }

    internal static void Resume()
    {
        if (!IsPaused)
        {
            return;
        }

        var pausedDuration = DateTime.Now - _pausedAt;
        ShiftTimers(pausedDuration);
        ShiftTimerPanels(pausedDuration);

        try
        {
            _lockedGameDateTime?.Unlock();
        }
        catch (Exception exception)
        {
            SPTEssentialsPlugin.Log.LogWarning($"Raid clock unlock failed: {exception.Message}");
        }

        _lockedGameDateTime = null;
        Time.timeScale = _previousTimeScale <= 0f ? 1f : _previousTimeScale;
        IsPaused = false;
    }

    internal static void DrawOverlay()
    {
        if (!IsPaused)
        {
            return;
        }

        if (_overlayStyle == null)
        {
            _overlayStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 30,
                fontStyle = FontStyle.Bold
            };
            _overlayStyle.normal.textColor = Color.white;
        }

        GUI.Label(new Rect(0f, 32f, Screen.width, 52f), "PAUSED", _overlayStyle);
    }

    private static void Pause()
    {
        if (!IsRaidActive())
        {
            return;
        }

        _pausedAt = DateTime.Now;
        _previousTimeScale = Time.timeScale;

        try
        {
            _lockedGameDateTime = Singleton<GameWorld>.Instance.GameDateTime;
            _lockedGameDateTime?.Lock();
        }
        catch (Exception exception)
        {
            SPTEssentialsPlugin.Log.LogWarning($"Raid clock lock failed: {exception.Message}");
        }

        IsPaused = true;
        Time.timeScale = 0f;
    }

    private static void ShiftTimers(TimeSpan duration)
    {
        Timers.RemoveWhere(timer => timer == null);
        foreach (var timer in Timers)
        {
            if (timer._start != null && timer._start.HasValue)
            {
                timer._start = new Il2CppSystem.Nullable<Il2CppSystem.DateTime>(timer._start.Value.AddTicks(duration.Ticks));
            }
            if (timer._escape != null && timer._escape.HasValue)
            {
                timer._escape = new Il2CppSystem.Nullable<Il2CppSystem.DateTime>(timer._escape.Value.AddTicks(duration.Ticks));
            }
            if (timer._stop != null && timer._stop.HasValue)
            {
                timer._stop = new Il2CppSystem.Nullable<Il2CppSystem.DateTime>(timer._stop.Value.AddTicks(duration.Ticks));
            }
        }
    }

    private static void ShiftTimerPanels(TimeSpan duration)
    {
        TimerPanels.RemoveWhere(timerPanel => timerPanel == null);

        foreach (var timerPanel in TimerPanels)
        {
            try
            {
                timerPanel._dateTime = timerPanel._dateTime.AddTicks(duration.Ticks);
            }
            catch (Exception exception)
            {
                SPTEssentialsPlugin.Log.LogWarning($"Raid timer adjustment failed: {exception.Message}");
            }
        }
    }
}

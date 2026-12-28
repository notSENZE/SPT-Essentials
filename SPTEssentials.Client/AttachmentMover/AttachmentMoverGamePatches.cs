using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using ChatShared;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Builds;
using HarmonyLib;
using SPTushonka.Common.Http;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using SPTushonka.Reflection.Utils;
using UnityEngine;

namespace SPTEssentials.Client.AttachmentMover;

internal sealed partial class AttachmentMoverModule
{
    private readonly Dictionary<IntPtr, AttachmentPreset> _drafts = new Dictionary<IntPtr, AttachmentPreset>();
    private readonly Dictionary<IntPtr, AttachmentPreset> _presetLayouts = new Dictionary<IntPtr, AttachmentPreset>();
    private readonly Dictionary<IntPtr, Weapon> _presetOwners = new Dictionary<IntPtr, Weapon>();
    private readonly Dictionary<IntPtr, int> _presetHashes = new Dictionary<IntPtr, int>();
    private readonly Dictionary<IntPtr, int> _draftHashes = new Dictionary<IntPtr, int>();
    private float _persistAfter = float.PositiveInfinity;
    private float _checkBuildAfter = float.PositiveInfinity;
    private float _iconRefreshAfter = float.PositiveInfinity;
    private string _queuedUpload;
    private Task _upload;
    private WeaponBuild _pendingGamePreset;
    private bool _draftScreenWasActive;
    private readonly Dictionary<IntPtr, Weapon> _draftOwners = new Dictionary<IntPtr, Weapon>();

    private void EnableGamePresets()
    {
        Patch(new BuildScreenPatch());
        Patch(new BuildSelectionPatch());
        Patch(new AssembleLayoutPatch());
        Patch(new CompareLayoutsPatch());
        Patch(new SaveGameBuildPatch());
        Patch(new DeleteGameBuildPatch());
        Patch(new FindGameBuildPatch());
        Patch(new LoadGameBuildsPatch());
        Patch(new InsuranceLayoutPatch());
    }

    private AttachmentPreset GetLayout(Weapon weapon)
    {
        if (weapon == null) return null;
        if (_drafts.TryGetValue(weapon.Pointer, out var draft)) return draft;
        if (_presetLayouts.TryGetValue(weapon.Pointer, out var preset)) return preset;
        _settings.Weapons.TryGetValue(weapon.Id, out var layout);
        return layout;
    }

    private void CacheGamePresetModels()
    {
        _presetLayouts.Clear();
        _presetOwners.Clear();
        _presetHashes.Clear();
        foreach (var build in PatchConstants.BackEndSession.WeaponBuildsStorage.WeaponBuilds.Values)
        {
            if (!(build.Item is Weapon weapon)) continue;
            _settings.Builds.TryGetValue(build.Id.ToString(), out var saved);
            var layout = saved ?? new AttachmentPreset { WeaponTemplateId = weapon.StringTemplateId };
            _presetLayouts[weapon.Pointer] = layout;
            _presetOwners[weapon.Pointer] = weapon;
            _presetHashes[weapon.Pointer] = AttachmentSettings.LayoutHash(layout);
        }
        _bindingsDirty = true;
    }

    private static bool LayoutsMatch(AttachmentPreset first, AttachmentPreset second)
    {
        if (first == null) return second == null || second.SameAs(null);
        return first.SameAs(second);
    }

    private void SetDraft(Weapon weapon, AttachmentPreset layout)
    {
        _drafts[weapon.Pointer] = layout?.Copy() ?? new AttachmentPreset { WeaponTemplateId = weapon.StringTemplateId };
        _draftOwners[weapon.Pointer] = weapon;
        _bindingsDirty = true;
    }

    private void SchedulePersist()
    {
        _dirty = true;
        _persistAfter = Time.unscaledTime + 0.3f;
    }

    private void UpdatePersistence()
    {
        var editing = _editBuildScreen != null && _editBuildScreen.isActiveAndEnabled;
        if (_pendingGamePreset != null && editing)
        {
            var preset = _pendingGamePreset;
            _pendingGamePreset = null;
            _editBuildScreen.OpenBuild(preset);
        }
        if (_draftScreenWasActive && !editing)
        {
            _drafts.Clear();
            _draftOwners.Clear();
            _draftHashes.Clear();
            _bindingsDirty = true;
        }
        _draftScreenWasActive = editing;
        if (Time.unscaledTime >= _iconRefreshAfter)
        {
            _iconRefreshAfter = float.PositiveInfinity;
            RefreshWeaponIcons();
        }
        if (editing && Time.unscaledTime >= _checkBuildAfter)
        {
            _checkBuildAfter = float.PositiveInfinity;
            _editBuildScreen.CheckForVitalParts();
        }
        if (Time.unscaledTime >= _persistAfter)
        {
            _persistAfter = float.PositiveInfinity;
            Save();
        }
    }

    private void QueueUpload()
    {
        _settings.ProfileId = RequestHandler.SessionId ?? "";
        _queuedUpload = JsonSerializer.Serialize(new { Layouts = _settings });
        if (_upload == null || _upload.IsCompleted) _upload = UploadLayouts();
    }

    private async Task UploadLayouts()
    {
        while (_queuedUpload != null)
        {
            var json = _queuedUpload;
            _queuedUpload = null;
            try
            {
                var reply = await RequestHandler.PostJsonAsync("/senze/essentials/layouts/save", json);
                using var response = JsonDocument.Parse(reply);
                if (response.RootElement.ValueKind != JsonValueKind.Object
                    || !response.RootElement.TryGetProperty("saved", out var saved) || saved.ValueKind != JsonValueKind.True)
                    throw new InvalidDataException("The server did not acknowledge the attachment layout save.");
            }
            catch (Exception exception) when (exception is HttpRequestException || exception is IOException || exception is JsonException || exception is InvalidDataException)
            {
                _message = "Server save failed. Local backup is available. See log.";
                SPTEssentialsPlugin.Log.LogError("Attachment layouts could not be uploaded: " + exception.Message);
                return;
            }
        }
    }

    private async Task LoadServerLayouts()
    {
        try
        {
            var json = await RequestHandler.GetJsonAsync("/senze/essentials/layouts/load");
            MainThread.VerifyAccess();
            if (json.Trim() == "null")
            {
                if (_settings.ProfileId.Length > 0 && _settings.ProfileId != RequestHandler.SessionId)
                    _settings = new AttachmentSettings();
                _settings.ProfileId = RequestHandler.SessionId ?? "";
                _settings.Write(_settingsPath);
                QueueUpload();
                CacheGamePresetModels();
                return;
            }
            var saved = AttachmentSettings.FromJson(json);
            _settings.Weapons = saved.Weapons;
            _settings.Builds = saved.Builds;
            _settings.Presets = saved.Presets;
            _settings.ProfileId = RequestHandler.SessionId ?? "";
            _settings.Write(_settingsPath);
            _bindingsDirty = true;
            CacheLayoutHashes();
            CacheGamePresetModels();
        }
        catch (Exception exception) when (exception is HttpRequestException || exception is IOException || exception is JsonException || exception is InvalidDataException)
        {
            SPTEssentialsPlugin.Log.LogError("Attachment layouts could not be loaded from the server; retaining the local backup: " + exception.Message);
        }
    }

    private static async Task<T> CompleteNative<T>(Il2CppSystem.Threading.Tasks.Task<T> original, Action<T> completed)
    {
        var result = await original.AsManaged();
        MainThread.VerifyAccess();
        completed(result);
        return result;
    }

    private async Task<GameObject> CompleteModel(Weapon weapon, Il2CppSystem.Threading.Tasks.Task<GameObject> original)
    {
        var model = await original.AsManaged();
        MainThread.VerifyAccess();
        if (model != null) TrackPrefab(model.GetComponent<WeaponPrefab>(), weapon, false);
        return model;
    }

    private async Task<IResult> CompleteBuildList(Il2CppSystem.Threading.Tasks.Task<IResult> original)
    {
        var result = await original.AsManaged();
        if (result.Succeed) await LoadServerLayouts();
        return result;
    }

    private AttachmentPreset LayoutForSavedBuild(WeaponBuild build)
    {
        if (!(build.Item is Weapon weapon)) return null;
        if (_editBuildScreen != null && _editBuildScreen.isActiveAndEnabled
            && _editBuildScreen.Item is Weapon editing && editing.Id == weapon.Id)
            return GetLayout(editing)?.Copy();
        return GetLayout(weapon)?.Copy();
    }

    private void SaveNativePreset(Weapon weapon)
    {
        var session = PatchConstants.BackEndSession;
        var name = _presetName.Trim();
        var storage = session.WeaponBuildsStorage;
        var existing = storage.FindByName(name);
        void WritePreset()
        {
            var id = existing != null ? existing.Id : new MongoID(session.Profile);
            var item = weapon.CloneItemWithSameId();
            var build = new WeaponBuild(id, name, name, item, false);
            var layout = GetLayout(weapon);
            if (item is Weapon copied && layout != null) SetDraft(copied, layout);
            storage.SaveBuild(build);
            _message = "Saving the EFT weapon preset…";
        }
        if (existing != null)
            ItemUiContext.Instance.ShowMessageWindow("Replace EFT preset '" + name + "'?", new Action(WritePreset));
        else WritePreset();
    }

    private void LoadNativePreset(Weapon weapon, WeaponBuild build)
    {
        if (_editBuildScreen != null && _editBuildScreen.isActiveAndEnabled)
        {
            _editBuildScreen.OpenBuild(build);
            return;
        }
        _pendingGamePreset = build;
        ItemUiContext.Instance.EditWeaponBuild(weapon);
    }

    private void SaveRequested()
    {
        if (_editBuildScreen != null && _editBuildScreen.isActiveAndEnabled) _editBuildScreen.SaveAsBuild(false);
        else Save();
    }

    private void DiscardMoverEdits()
    {
        _persistAfter = float.PositiveInfinity;
        if (_editBuildScreen != null && _editBuildScreen.isActiveAndEnabled && _editBuildScreen.Item is Weapon weapon)
        {
            AttachmentPreset original = null;
            if (_editBuildScreen._selectedBuild != null)
                _settings.Builds.TryGetValue(_editBuildScreen._selectedBuild.Id.ToString(), out original);
            else if (_editBuildScreen._itemBody is Weapon body)
                _settings.Weapons.TryGetValue(body.Id, out original);
            SetDraft(weapon, original);
            _dirty = false;
        }
        else ReadSettings();
    }

    private void DrawGamePresets(Weapon weapon)
    {
        var storage = PatchConstants.BackEndSession.WeaponBuildsStorage;
        foreach (var build in storage.WeaponBuilds.Values.ToArray())
        {
            if (build.Item?.StringTemplateId != weapon.StringTemplateId) continue;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Load: " + build.HandbookName)) LoadNativePreset(weapon, build);
            if (GUILayout.Button("x", GUILayout.Width(25f)))
                ItemUiContext.Instance.ShowMessageWindow("Delete EFT preset '" + build.HandbookName + "'?", new Action(() => storage.RemoveBuild(build.Id)));
            GUILayout.EndHorizontal();
        }
    }

    private sealed class BuildScreenPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(EditBuildScreen), nameof(EditBuildScreen.Show),
            new[] { typeof(Item), typeof(Item), typeof(InventoryController), typeof(IEftSession) });
        [PatchPrefix]
        private static void Prefix(EditBuildScreen __instance, Item itemBody, Item buildItem)
        {
            if (_instance == null || !(buildItem is Weapon draft)) return;
            _instance._editBuildScreen = __instance;
            _instance.SetDraft(draft, _instance.GetLayout(itemBody as Weapon));
        }
    }

    private sealed class BuildSelectionPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(EditBuildScreen), nameof(EditBuildScreen.UpdateItem));
        [PatchPrefix]
        private static void Prefix(EditBuildScreen __instance, Item newItem)
        {
            if (_instance == null || !(newItem is Weapon weapon)) return;
            if (__instance._selectedBuild != null)
            {
                _instance._settings.Builds.TryGetValue(__instance._selectedBuild.Id.ToString(), out var saved);
                _instance.SetDraft(weapon, saved);
            }
            else if (!_instance._drafts.ContainsKey(weapon.Pointer))
            {
                _instance.SetDraft(weapon, _instance.GetLayout(__instance.Item as Weapon) ?? _instance.GetLayout(__instance._itemBody as Weapon));
            }
        }
    }

    private sealed class AssembleLayoutPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(WeaponAssembler), nameof(WeaponAssembler.Assemble));
        [PatchPostfix]
        private static void Postfix(Weapon itemBody, Weapon buildWeapon, ref Il2CppSystem.Threading.Tasks.Task<bool> __result)
        {
            if (_instance == null) return;
            var layout = _instance.GetLayout(buildWeapon)?.Copy() ?? new AttachmentPreset { WeaponTemplateId = itemBody.StringTemplateId };
            var id = itemBody.Id;
            __result = CompleteNative(__result, success =>
            {
                if (!success || _instance == null) return;
                _instance._settings.Weapons[id] = layout;
                _instance._bindingsDirty = true;
                _instance.SchedulePersist();
            }).ToIl2Cpp();
        }
    }

    private sealed class CompareLayoutsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(WeaponAssembler), nameof(WeaponAssembler.IsSameBuild));
        [PatchPostfix]
        private static void Postfix(CompoundItem first, CompoundItem second, ref bool __result)
        {
            if (__result && _instance != null && first is Weapon a && second is Weapon b)
                __result = LayoutsMatch(_instance.GetLayout(a), _instance.GetLayout(b));
        }
    }

    private sealed class SaveGameBuildPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(WeaponBuildsStorage), nameof(WeaponBuildsStorage.SaveBuild));
        [PatchPostfix]
        private static void Postfix(WeaponBuild build, ref Il2CppSystem.Threading.Tasks.Task<IResult> __result)
        {
            if (_instance == null) return;
            var layout = _instance.LayoutForSavedBuild(build) ?? new AttachmentPreset { WeaponTemplateId = build.Item.StringTemplateId };
            var id = build.Id.ToString();
            __result = CompleteNative(__result, result =>
            {
                if (!result.Succeed || _instance == null) return;
                _instance._settings.Builds[id] = layout;
                _instance._settings.RemovedBuildIds.Remove(id);
                _instance.CacheGamePresetModels();
                _instance.SchedulePersist();
                _instance._message = "EFT weapon preset saved.";
            }).ToIl2Cpp();
        }
    }

    private sealed class DeleteGameBuildPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(WeaponBuildsStorage), nameof(WeaponBuildsStorage.RemoveBuild));
        [PatchPostfix]
        private static void Postfix(MongoID buildId, ref Il2CppSystem.Threading.Tasks.Task<IResult> __result)
        {
            if (_instance == null) return;
            var id = buildId.ToString();
            __result = CompleteNative(__result, result =>
            {
                if (!result.Succeed || _instance == null) return;
                _instance._settings.Builds.Remove(id);
                _instance._settings.RemovedBuildIds.Add(id);
                _instance.CacheGamePresetModels();
                _instance.SchedulePersist();
            }).ToIl2Cpp();
        }
    }

    private sealed class FindGameBuildPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(WeaponBuildsStorage), nameof(WeaponBuildsStorage.FindBuild));
        [PatchPostfix]
        private static void Postfix(Item item, ref WeaponBuild __result)
        {
            if (_instance == null || __result == null || !(item is Weapon weapon)) return;
            _instance._settings.Builds.TryGetValue(__result.Id.ToString(), out var layout);
            if (!LayoutsMatch(_instance.GetLayout(weapon), layout)) __result = null;
        }
    }

    private sealed class LoadGameBuildsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(EftClientBackendSession), nameof(EftClientBackendSession.RequestBuilds));
        [PatchPostfix]
        private static void Postfix(ref Il2CppSystem.Threading.Tasks.Task<IResult> __result)
        {
            if (_instance != null) __result = _instance.CompleteBuildList(__result).ToIl2Cpp();
        }
    }

    private sealed class InsuranceLayoutPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(SocialNetwork), nameof(SocialNetwork.DisplayMessage),
            new[] { typeof(DialogueChatMessage), typeof(string) });
        [PatchPostfix]
        private static void Postfix(DialogueChatMessage message)
        {
            if (_instance != null && message.HasRewards && message.Type == EMessageType.InsuranceReturn)
                _ = _instance.LoadServerLayouts();
        }
    }
}

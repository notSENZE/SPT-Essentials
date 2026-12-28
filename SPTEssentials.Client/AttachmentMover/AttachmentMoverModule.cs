using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using BepInEx;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.WeaponModding;
using EFT.CameraControl;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using SPTushonka.Reflection.Il2Cpp;
using UnityEngine;
using UnityEngine.UI;

namespace SPTEssentials.Client.AttachmentMover;

internal sealed partial class AttachmentMoverModule : ClientModule
{
    private static AttachmentMoverModule _instance;
    private readonly Dictionary<int, AttachmentView> _views = new Dictionary<int, AttachmentView>();
    private readonly HashSet<string> _expanded = new HashSet<string>();
    private readonly string _settingsPath = Path.Combine(BepInEx.Paths.ConfigPath, "SPTEssentials", "attachments.json");
    private AttachmentSettings _settings = new AttachmentSettings();
    private WeaponPreview _preview;
    private EditBuildScreen _editBuildScreen;
    private Rect _window = new Rect(30f, 90f, 440f, 660f);
    private Vector2 _scroll;
    private Vector2 _presetScroll;
    private string _filter = "";
    private string _presetName = "";
    private string _message = "";
    private bool _visible;
    private bool _collapsed;
    private bool _dirty;
    private bool _readFailed;
    private readonly List<AttachmentView> _activeViews = new List<AttachmentView>();
    private readonly List<int> _expiredViews = new List<int>();
    private readonly Dictionary<string, int> _layoutHashes = new Dictionary<string, int>();
    private bool _bindingsDirty;
    private bool _previewWasActive;
    private GameObject _pointerBlocker;
    private RectTransform _blockerRect;

    protected override string Name => "Attachment Mover";

    protected override void Enable()
    {
        _instance = this;
        ReadSettings();
        Patch(new InsertAttachmentPatch());
        Patch(new PreviewPatch());
        Patch(new RemoveAttachmentPatch());
        Patch(new WeaponReadyPatch());
        Patch(new CreateWeaponPatch());
        Patch(new WeaponIconHashPatch());
        Patch(new RenderWeaponIconPatch());
        EnableGamePresets();
    }

    internal void Update()
    {
        UpdatePersistence();
        if (!SPTEssentialsPlugin.Settings.EnableAttachmentMover.Value)
        {
            _visible = false;
        }
        else if (SPTEssentialsPlugin.Settings.AttachmentMoverShortcut.Value.IsDown() && CanShowMenu())
        {
            _visible = !_visible;
            if (_visible && Singleton<GameWorld>.Instantiated
                && Singleton<GameWorld>.Instance.MainPlayer?.HandsController is Player.FirearmController firearm)
                TrackPrefab(firearm._weaponPrefab, firearm.Item, true);
        }
        var previewActive = _preview != null && _preview.isActiveAndEnabled;
        if (_previewWasActive && !previewActive) _iconRefreshAfter = Time.unscaledTime + 0.1f;
        _previewWasActive = previewActive;
        if (!CanShowMenu()) _visible = false;
        if (_pointerBlocker != null) _pointerBlocker.SetActive(_visible);
    }

    internal void LateUpdate()
    {
        if (_bindingsDirty) RebuildBindings();
        for (var index = _activeViews.Count - 1; index >= 0; index--)
        {
            var view = _activeViews[index];
            if (!view.IsCurrent())
            {
                _activeViews.RemoveAt(index);
                continue;
            }
            view.Apply(SPTEssentialsPlugin.Settings.EnableAttachmentMover.Value ? view.Offset : null);
        }
    }

    private void RebuildBindings()
    {
        _bindingsDirty = false;
        _expiredViews.Clear();
        _activeViews.Clear();
        foreach (var pair in _views)
        {
            var view = pair.Value;
            if (!view.IsCurrent()) { _expiredViews.Add(pair.Key); continue; }
            view.Offset = FindOffset(view.Weapon(), view);
            if (view.Offset == null || view.Offset.IsZero) { view.Apply(null); continue; }
            if (!view.Offset.HasLocalPose && view.CapturePose(view.Offset)) _dirty = true;
            if (view.Offset.HasLocalPose && !view.Offset.HasMountPose) { view.EnsureMountPose(view.Offset); SchedulePersist(); }
            _activeViews.Add(view);
        }
        foreach (var key in _expiredViews) _views.Remove(key);
        CacheLayoutHashes();
    }

    private void CacheLayoutHashes()
    {
        _layoutHashes.Clear();
        foreach (var key in _settings.Weapons.Keys) _layoutHashes[key] = _settings.LayoutHash(key);
        _draftHashes.Clear();
        foreach (var pair in _drafts) _draftHashes[pair.Key] = AttachmentSettings.LayoutHash(pair.Value);
    }

    private void RefreshWeaponIcons()
    {
        foreach (var view in UnityEngine.Object.FindObjectsOfType<ItemView>())
        {
            if (view.Item is Weapon weapon && _layoutHashes.ContainsKey(WeaponKey(weapon))) view.RefreshIcon();
        }
    }

    internal void Draw()
    {
        if (!_visible) return;
        _window.width = Mathf.Min(440f, Screen.width - 16f);
        _window.height = _collapsed ? 36f : Mathf.Min(660f, Screen.height - 32f);
        _window.x = Mathf.Clamp(_window.x, 0f, Mathf.Max(0f, Screen.width - _window.width));
        _window.y = Mathf.Clamp(_window.y, 0f, Mathf.Max(0f, Screen.height - _window.height));
        _window = GUI.Window(0x53454E, _window, (GUI.WindowFunction)DrawWindow, "SPT Essentials - Attachment Mover");
        UpdatePointerBlocker();
    }

    private void DrawWindow(int windowId)
    {
        if (GUI.Button(new Rect(_window.width - 58f, 3f, 24f, 22f), _collapsed ? "+" : "-")) _collapsed = !_collapsed;
        if (GUI.Button(new Rect(_window.width - 30f, 3f, 24f, 22f), "x")) _visible = false;
        if (!_collapsed)
        {
            GUILayout.BeginArea(new Rect(12f, 32f, _window.width - 24f, _window.height - 44f));
            var weapon = SelectedWeapon();
            GUILayout.Label(weapon == null ? "Open a weapon preview or hold a weapon." : DisplayName(weapon));
            GUILayout.Label("Position: mm. Rotation: degrees. Changes apply immediately.");
            GUILayout.Label(_editBuildScreen != null && _editBuildScreen.isActiveAndEnabled
                ? "Draft: use EFT Save / Assemble to keep or apply edits." : "Changes to this weapon are saved automatically.");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Search", GUILayout.Width(55f));
            _filter = GUILayout.TextField(_filter, 80);
            GUILayout.EndHorizontal();

            _scroll = GUILayout.BeginScrollView(_scroll);
            var parts = weapon == null ? new List<AttachmentView>() : WeaponParts(weapon);
            if (weapon != null && parts.Count == 0) GUILayout.Label("No attachment models loaded yet.");
            foreach (var part in parts)
            {
                if (_filter.Length > 0 && (DisplayName(part.Item) + part.SlotPath()).IndexOf(_filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                DrawPart(part, weapon);
            }
            GUILayout.EndScrollView();

            GUI.enabled = !_readFailed;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_dirty ? "Save changes *" : "Save changes")) SaveRequested();
            if (GUILayout.Button("Discard changes")) DiscardMoverEdits();
            GUI.enabled = !_readFailed && weapon != null;
            if (GUILayout.Button("Reset weapon"))
            {
                foreach (var part in parts) SetOffset(weapon, part, new AttachmentOffset { TemplateId = part.Item.StringTemplateId });
                _dirty = true;
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            _presetName = GUILayout.TextField(_presetName, 48);
            GUI.enabled = !_readFailed && weapon != null && !string.IsNullOrWhiteSpace(_presetName);
            if (GUILayout.Button("Save preset", GUILayout.Width(115f))) SavePreset(weapon, parts);
            GUILayout.EndHorizontal();
            GUI.enabled = !_readFailed && weapon != null;
            if (weapon != null)
            {
                _presetScroll = GUILayout.BeginScrollView(_presetScroll, GUILayout.Height(75f));
                DrawGamePresets(weapon);
                foreach (var preset in _settings.Presets.Where(pair => pair.Value.WeaponTemplateId == weapon.StringTemplateId).ToArray())
                {
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("Load legacy: " + preset.Key)) LoadPreset(weapon, preset.Value, parts);
                    if (GUILayout.Button("x", GUILayout.Width(25f))) { _settings.Presets.Remove(preset.Key); _dirty = true; }
                    GUILayout.EndHorizontal();
                }
                GUILayout.EndScrollView();
            }
            GUI.enabled = true;
            if (_message.Length > 0) GUILayout.Label(_message);
            GUILayout.EndArea();
        }
        GUI.DragWindow(new Rect(0f, 0f, _window.width - 65f, 28f));
    }

    private void DrawPart(AttachmentView part, Weapon weapon)
    {
        var id = part.Item.Id;
        var expanded = _expanded.Contains(id);
        if (GUILayout.Button((expanded ? "▼ " : "▶ ") + DisplayName(part.Item)))
        {
            if (expanded) _expanded.Remove(id); else _expanded.Add(id);
        }
        if (!expanded) return;
        GUILayout.Label(part.SlotPath());
        if (part.Frame() == null) { GUILayout.Label("Weapon axis not available yet."); return; }
        var saved = FindOffset(weapon, part);
        var offset = saved?.Copy() ?? new AttachmentOffset { TemplateId = part.Item.StringTemplateId };
        GUI.enabled = !_readFailed;
        var changed = false;
        offset.Forward = Slider("Forward / back", offset.Forward, 250f, ref changed);
        offset.Right = Slider("Right / left", offset.Right, 250f, ref changed);
        offset.Up = Slider("Up / down", offset.Up, 250f, ref changed);
        offset.Pitch = Slider("Pitch", offset.Pitch, 180f, ref changed);
        offset.Yaw = Slider("Yaw", offset.Yaw, 180f, ref changed);
        offset.Roll = Slider("Roll", offset.Roll, 180f, ref changed);
        if (changed) SetOffset(weapon, part, offset);
        if (GUILayout.Button("Reset attachment")) SetOffset(weapon, part, new AttachmentOffset { TemplateId = part.Item.StringTemplateId });
        GUI.enabled = true;
    }

    private static float Slider(string label, float value, float limit, ref bool changed)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(94f));
        if (GUILayout.Button("-", GUILayout.Width(24f))) { value = Mathf.Max(-limit, value - 1f); changed = true; }
        var next = Mathf.Round(GUILayout.HorizontalSlider(value, -limit, limit));
        if (!Mathf.Approximately(value, next)) { value = next; changed = true; }
        if (GUILayout.Button("+", GUILayout.Width(24f))) { value = Mathf.Min(limit, value + 1f); changed = true; }
        GUILayout.Label(value.ToString("0"), GUILayout.Width(34f));
        GUILayout.EndHorizontal();
        return value;
    }

    private static string DisplayName(Item item) => item.ShortName.Localized();

    private List<AttachmentView> WeaponParts(Weapon weapon)
    {
        return _views.Values.Where(view => view.Weapon()?.Id == weapon.Id)
            .GroupBy(view => view.Item.Id).Select(group => group.First())
            .OrderBy(view => view.SlotPath(), StringComparer.Ordinal).ToList();
    }

    private Weapon SelectedWeapon()
    {
        if (_preview != null && _preview.isActiveAndEnabled && _preview._currentItem is Weapon previewWeapon) return previewWeapon;
        if (!Singleton<GameWorld>.Instantiated) return null;
        return (Singleton<GameWorld>.Instance.MainPlayer?.HandsController as Player.FirearmController)?.Item;
    }

    private bool CanShowMenu()
    {
        return (_preview != null && _preview.isActiveAndEnabled)
            || (Singleton<GameWorld>.Instantiated && Singleton<GameWorld>.Instance.MainPlayer?.IsInventoryOpened == true);
    }

    private string WeaponKey(Weapon weapon) => weapon?.Id;

    private AttachmentOffset FindOffset(Weapon weapon, AttachmentView part)
    {
        if (weapon != null && (_drafts.TryGetValue(weapon.Pointer, out var draft) || _presetLayouts.TryGetValue(weapon.Pointer, out draft)))
        {
            return draft.Parts.TryGetValue(part.SlotPath(), out var saved) && (saved.HasMountPose || saved.TemplateId == part.Item.StringTemplateId) ? saved : null;
        }
        return _settings.FindOffset(WeaponKey(weapon), weapon?.StringTemplateId, part.SlotPath(), part.Item.Id, part.Item.StringTemplateId);
    }

    private void SetOffset(Weapon weapon, AttachmentView part, AttachmentOffset offset, bool keepPose = false)
    {
        if ((!keepPose || !offset.HasLocalPose) && !part.CapturePose(offset))
        {
            _message = "The attachment mount is not ready yet.";
            return;
        }
        if (weapon != null && _drafts.TryGetValue(weapon.Pointer, out var draft))
        {
            draft.Parts[part.SlotPath()] = offset.Copy();
            if (_editBuildScreen != null) _editBuildScreen._itemChanged.Value = true;
            _checkBuildAfter = Time.unscaledTime + 0.15f;
        }
        else
        {
            _settings.SetOffset(WeaponKey(weapon), weapon?.StringTemplateId, part.SlotPath(), part.Item.Id, offset);
            SchedulePersist();
        }
        _dirty = true;
        _bindingsDirty = true;
    }

    private void Track(ContainerCollectionView.SlotView slot, Item item, GameObject model, WeaponPrefab prefab = null, Weapon weapon = null, bool force = false)
    {
        if (!(item is Mod) && !(item is Magazine) && !(item is Weapon)) return;
        if (model == null || slot.Bone == null || string.IsNullOrEmpty(item.Id)) return;
        weapon ??= item.GetAllParentItems().OfType<Weapon>().LastOrDefault();
        if (!force && !_settings.Items.ContainsKey(item.Id) && (weapon == null || GetLayout(weapon) == null)) return;
        var key = model.GetInstanceID();
        if (_views.TryGetValue(key, out var existing) && existing.IsCurrent())
        {
            existing.SetPrefab(prefab);
            existing.BindWeapon(weapon);
            _bindingsDirty = true;
            return;
        }
        _views[key] = new AttachmentView(slot, item, model.transform, prefab, weapon);
        _bindingsDirty = true;
    }

    private void TrackPrefab(WeaponPrefab prefab, Weapon weapon, bool force)
    {
        if (!SPTEssentialsPlugin.Settings.EnableAttachmentMover.Value || prefab == null || weapon == null || prefab.ContainerCollectionView == null) return;
        if (!force && GetLayout(weapon) == null) return;
        foreach (var pair in prefab.ContainerCollectionView.ContainerBones)
        {
            var slot = pair.Value;
            if (slot?.Item == null || slot.ItemView == null) continue;
            Track(slot, slot.Item, slot.ItemView.gameObject, prefab, weapon, force);
        }
        RebuildBindings();
        foreach (var view in _activeViews)
            if (view.Weapon()?.Id == weapon.Id) view.Apply(view.Offset);
    }

    private void Forget(ContainerCollectionView.SlotView slot)
    {
        if (slot.ItemView == null) return;
        var key = slot.ItemView.gameObject.GetInstanceID();
        if (!_views.TryGetValue(key, out var view)) return;
        if (view.IsCurrent()) view.Apply(null);
        _views.Remove(key);
        _activeViews.Remove(view);
    }

    private void SavePreset(Weapon weapon, List<AttachmentView> parts) => SaveNativePreset(weapon);

    private void LoadPreset(Weapon weapon, AttachmentPreset preset, List<AttachmentView> parts)
    {
        var count = 0;
        foreach (var part in parts)
        {
            if (preset.Parts.TryGetValue(part.SlotPath(), out var offset) && offset.TemplateId == part.Item.StringTemplateId)
            {
                SetOffset(weapon, part, offset, true);
                count++;
            }
        }
        _dirty = true;
        _message = count + " matching attachments loaded. Use Save changes to keep them.";
    }

    private void ReadSettings()
    {
        try
        {
            _settings = AttachmentSettings.Read(_settingsPath);
            _readFailed = false;
            _dirty = false;
            _message = "";
            _bindingsDirty = true;
            CacheLayoutHashes();
        }
        catch (Exception exception) when (exception is IOException || exception is InvalidDataException || exception is UnauthorizedAccessException || exception is JsonException)
        {
            _readFailed = true;
            _message = "Settings file could not be read. Saving is disabled. See log.";
            SPTEssentialsPlugin.Log.LogError("Attachment Mover settings could not be read: " + exception.Message);
        }
    }

    private void Save()
    {
        if (_readFailed) return;
        try
        {
            if (_bindingsDirty) RebuildBindings();
            _settings.ProfileId = SPTushonka.Common.Http.RequestHandler.SessionId ?? "";
            _settings.Write(_settingsPath);
            _dirty = false;
            _message = "Changes saved.";
            RefreshWeaponIcons();
            QueueUpload();
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            _message = "Could not save changes. See log.";
            SPTEssentialsPlugin.Log.LogError("Attachment Mover settings could not be saved: " + exception.Message);
        }
    }

    private void UpdatePointerBlocker()
    {
        if (_pointerBlocker == null)
        {
            _pointerBlocker = new GameObject("SPTEssentials Attachment Mover input");
            UnityEngine.Object.DontDestroyOnLoad(_pointerBlocker);
            var canvas = _pointerBlocker.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            _pointerBlocker.AddComponent<GraphicRaycaster>();
            var panel = new GameObject("Input panel");
            _blockerRect = panel.AddComponent<RectTransform>();
            _blockerRect.SetParent(_pointerBlocker.transform, false);
            _blockerRect.anchorMin = new Vector2(0f, 1f);
            _blockerRect.anchorMax = new Vector2(0f, 1f);
            _blockerRect.pivot = new Vector2(0f, 1f);
            var image = panel.AddComponent<Image>();
            image.color = Color.clear;
            image.raycastTarget = true;
        }
        _blockerRect.anchoredPosition = new Vector2(_window.x, -_window.y);
        _blockerRect.sizeDelta = new Vector2(_window.width, _window.height);
        _pointerBlocker.SetActive(_visible);
    }

    internal void Shutdown()
    {
        foreach (var view in _views.Values.Where(view => view.IsCurrent())) view.Apply(null);
        _views.Clear();
        _activeViews.Clear();
        if (_pointerBlocker != null) UnityEngine.Object.Destroy(_pointerBlocker);
        _instance = null;
    }

    private sealed class InsertAttachmentPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(ContainerCollectionView.SlotView), nameof(ContainerCollectionView.SlotView.InsertItem));
        [PatchPostfix]
        private static void Postfix(ContainerCollectionView.SlotView __instance, Item item, GameObject itemView) => _instance?.Track(__instance, item, itemView);
    }

    private sealed class PreviewPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(WeaponPreview), nameof(WeaponPreview.PositionGameObject));
        [PatchPostfix]
        private static void Postfix(WeaponPreview __instance, GameObject itemGameObject)
        {
            if (_instance == null) return;
            _instance._preview = __instance;
            _instance._editBuildScreen = UnityEngine.Object.FindObjectOfType<EditBuildScreen>();
            if (__instance._currentItem is Weapon weapon && itemGameObject != null)
                _instance.TrackPrefab(itemGameObject.GetComponent<WeaponPrefab>(), weapon, true);
        }
    }

    private sealed class RemoveAttachmentPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(ContainerCollectionView.SlotView), nameof(ContainerCollectionView.SlotView.RemoveItem));
        [PatchPrefix]
        private static void Prefix(ContainerCollectionView.SlotView __instance) => _instance?.Forget(__instance);
    }

    private sealed class WeaponReadyPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(WeaponPrefab), nameof(WeaponPrefab.InitHotObjects));
        [PatchPostfix]
        private static void Postfix(WeaponPrefab __instance, Weapon weapon) => _instance?.TrackPrefab(__instance, weapon, false);
    }

    private sealed class CreateWeaponPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(ObjectsFactory), nameof(ObjectsFactory.CreateItemAsync));
        [PatchPostfix]
        private static void Postfix(Item item, ref Il2CppSystem.Threading.Tasks.Task<GameObject> __result)
        {
            if (_instance != null && item is Weapon weapon && _instance.GetLayout(weapon) != null)
                __result = _instance.CompleteModel(weapon, __result).ToIl2Cpp();
        }
    }

    private sealed class WeaponIconHashPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(IconsHash), nameof(IconsHash.GetItemHash));
        [PatchPostfix]
        private static void Postfix(Item item, ref int __result)
        {
            if (_instance == null || !SPTEssentialsPlugin.Settings.EnableAttachmentMover.Value || !(item is Weapon weapon)) return;
            if (_instance._draftHashes.TryGetValue(weapon.Pointer, out var draftHash)) __result = AttachmentSettings.ImageHash(__result, draftHash, WeaponImageRevision);
            else if (_instance._presetHashes.TryGetValue(weapon.Pointer, out var presetHash)) __result = AttachmentSettings.ImageHash(__result, presetHash, WeaponImageRevision);
            else if (_instance._layoutHashes.TryGetValue(weapon.Id, out var hash)) __result = AttachmentSettings.ImageHash(__result, hash, WeaponImageRevision);
        }
    }

    private sealed class AttachmentView
    {
        internal readonly Item Item;
        internal AttachmentOffset Offset;
        private readonly ContainerCollectionView.SlotView _slot;
        private readonly Transform _model;
        private readonly Transform _mount;
        private readonly Quaternion _modelRotation;
        private Weapon _weapon;
        private string _slotPath;
        private Vector3 _basePosition;
        private Quaternion _baseRotation;
        private Transform _frame;
        private WeaponPrefab _prefab;

        internal AttachmentView(ContainerCollectionView.SlotView slot, Item item, Transform model, WeaponPrefab prefab, Weapon weapon)
        {
            _slot = slot;
            Item = item;
            _model = model;
            _mount = slot.Bone;
            _modelRotation = model.localRotation;
            _prefab = prefab;
            _weapon = weapon;
            _slotPath = GetSlotPath(item);
            _basePosition = _mount.localPosition;
            _baseRotation = _mount.localRotation;
        }

        internal bool IsCurrent() => _model != null && _mount != null && _slot.Bone == _mount && _slot.ItemView == _model && _slot.Item != null && _slot.Item.Id == Item.Id;
        internal void BindWeapon(Weapon weapon)
        {
            if (weapon == null) return;
            _weapon = weapon;
            _slotPath = GetSlotPath(Item);
        }

        internal Weapon Weapon() => _weapon;
        internal string SlotPath() => _slotPath;

        internal static string GetSlotPath(Item item)
        {
            var names = new List<string>();
            for (var depth = 0; depth < 32 && item != null && !(item is Weapon); depth++)
            {
                var container = item.CurrentAddress?.Container;
                if (container == null) break;
                names.Add(container.ID);
                item = container.ParentItem;
            }
            names.Reverse();
            return string.Join(" / ", names);
        }

        internal void SetPrefab(WeaponPrefab prefab)
        {
            if (prefab == null || _prefab == prefab) return;
            _prefab = prefab;
            _frame = null;
        }

        internal Transform Frame()
        {
            if (_frame != null) return _frame;
            var prefab = _prefab != null ? _prefab : _model.GetComponentsInParent<WeaponPrefab>(true).LastOrDefault();
            if (prefab == null) return null;
            var root = prefab._localWeaponRoot != null ? prefab._localWeaponRoot : prefab.transform;
            _frame = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(transform => transform.name == WeaponPrefab.BONE_FIREPORT);
            return _frame;
        }

        internal bool CapturePose(AttachmentOffset offset)
        {
            var frame = Frame();
            if (frame == null || _mount.parent == null) return false;
            // Store the result in the part's own coordinates, independent of the current weapon pose.
            var axes = Quaternion.LookRotation(-frame.up, frame.forward);
            var restRotation = _mount.parent.rotation * _baseRotation;
            var localAxes = Quaternion.Inverse(restRotation) * axes;
            var parentShift = _mount.parent.InverseTransformVector(axes * new Vector3(offset.Right, offset.Up, offset.Forward) / 1000f);
            var shift = Quaternion.Inverse(_baseRotation) * parentShift;
            var scale = _mount.localScale;
            if (Mathf.Abs(scale.x) < 0.000001f || Mathf.Abs(scale.y) < 0.000001f || Mathf.Abs(scale.z) < 0.000001f) return false;
            shift = new Vector3(shift.x / scale.x, shift.y / scale.y, shift.z / scale.z);
            var delta = Quaternion.Inverse(_modelRotation) * shift;
            var rotation = Quaternion.Inverse(_modelRotation) * localAxes * Quaternion.Euler(offset.Pitch, offset.Yaw, offset.Roll)
                * Quaternion.Inverse(localAxes) * _modelRotation;
            offset.LocalX = delta.x;
            offset.LocalY = delta.y;
            offset.LocalZ = delta.z;
            offset.RotationX = rotation.x;
            offset.RotationY = rotation.y;
            offset.RotationZ = rotation.z;
            offset.RotationW = rotation.w;
            offset.HasLocalPose = true;
            offset.HasMountPose = false;
            EnsureMountPose(offset);
            return true;
        }

        internal void EnsureMountPose(AttachmentOffset offset)
        {
            if (offset.HasMountPose || !offset.HasLocalPose) return;
            var original = new System.Numerics.Quaternion(_baseRotation.x, _baseRotation.y, _baseRotation.z, _baseRotation.w);
            var modelRotation = new System.Numerics.Quaternion(_modelRotation.x, _modelRotation.y, _modelRotation.z, _modelRotation.w);
            var localShift = offset.PositionDelta(modelRotation);
            var scale = _mount.localScale;
            var shift = System.Numerics.Vector3.Transform(new System.Numerics.Vector3(localShift.X * scale.x, localShift.Y * scale.y, localShift.Z * scale.z), original);
            var rotation = original * offset.ApplyRotation(modelRotation) * System.Numerics.Quaternion.Inverse(modelRotation);
            offset.MountX = _basePosition.x + shift.X;
            offset.MountY = _basePosition.y + shift.Y;
            offset.MountZ = _basePosition.z + shift.Z;
            offset.MountRotationX = rotation.X;
            offset.MountRotationY = rotation.Y;
            offset.MountRotationZ = rotation.Z;
            offset.MountRotationW = rotation.W;
            offset.HasMountPose = true;
        }

        internal void Apply(AttachmentOffset offset)
        {
            if (_mount == null) return;
            if (offset?.HasMountPose == true)
            {
                _mount.localPosition = new Vector3(offset.MountX, offset.MountY, offset.MountZ);
                _mount.localRotation = new Quaternion(offset.MountRotationX, offset.MountRotationY, offset.MountRotationZ, offset.MountRotationW);
            }
            else
            {
                _mount.localPosition = _basePosition;
                _mount.localRotation = _baseRotation;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using EFT.InventoryLogic;
using EFT.AssetsManager;
using HarmonyLib;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using UnityEngine;
using IconSpriteFactory = IconCreatorBase<EFT.InventoryLogic.Item, ItemIcon>.SpriteFactory;

namespace SPTEssentials.Client.AttachmentMover;

internal sealed partial class AttachmentMoverModule
{
    private const int WeaponImageRevision = 6;

    private async Task<Sprite> CaptureWeaponIcon(AttachmentPreset snapshot, IconSpriteFactory original, GameObject model, PreviewPivot pivot)
    {
        var mounts = new List<(Transform Mount, string Path)>();
        var collection = model != null ? model.GetComponent<AssetPoolObject>()?.ContainerCollectionView : null;
        if (collection != null)
        {
            var prefab = model.GetComponent<WeaponPrefab>();
            foreach (var pair in collection.ContainerBones)
            {
                var slot = pair.Value;
                if (slot?.Bone == null || slot.Item == null) continue;
                var path = AttachmentView.GetSlotPath(slot.Item);
                if (snapshot.Parts.TryGetValue(path, out var offset) && !offset.IsZero && !offset.HasMountPose && slot.ItemView != null)
                {
                    var view = new AttachmentView(slot, slot.Item, slot.ItemView, prefab, null);
                    if (!offset.HasLocalPose) view.CapturePose(offset);
                    else view.EnsureMountPose(offset);
                }
                mounts.Add((slot.Bone, path));
            }
        }
        return await AttachmentIconSnapshot.Capture(snapshot, mounts, () => original.Invoke(model, pivot).AsManaged());
    }

    private sealed class RenderWeaponIconPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(ItemIconCreator), nameof(ItemIconCreator.RenderModel),
            new[] { typeof(Item), typeof(IconSpriteFactory) });

        [PatchPrefix]
        private static void Prefix(Item item, ref IconSpriteFactory spriteFactory)
        {
            if (_instance == null || !SPTEssentialsPlugin.Settings.EnableAttachmentMover.Value || !(item is Weapon weapon)) return;
            var layout = _instance.GetLayout(weapon);
            if (layout == null || spriteFactory == null) return;
            var snapshot = layout.Copy();
            var original = spriteFactory;
            var module = _instance;
            spriteFactory = new Func<GameObject, PreviewPivot, Il2CppSystem.Threading.Tasks.Task<Sprite>>(
                (model, pivot) => module.CaptureWeaponIcon(snapshot, original, model, pivot).ToIl2Cpp());
        }
    }
}

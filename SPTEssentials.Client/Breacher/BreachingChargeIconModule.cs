using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using EFT;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace SPTEssentials.Client.Breacher;

internal sealed class BreachingChargeIconModule : ClientModule
{
    private static Texture2D _texture;
    private static readonly Dictionary<long, ItemIcon> Icons = new Dictionary<long, ItemIcon>();
    private static readonly List<Sprite> Sprites = new List<Sprite>();

    protected override string Name => "Breaching Charge Icon";

    protected override void Enable()
    {
        using var resource = typeof(BreachingChargeIconModule).Assembly.GetManifestResourceStream("SPTEssentials.BreachingChargeIcon.png");
        using var bytes = new MemoryStream();
        resource.CopyTo(bytes);
        _texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!ImageConversion.LoadImage(_texture, bytes.ToArray(), true))
        {
            UnityEngine.Object.Destroy(_texture);
            _texture = null;
            SPTEssentialsPlugin.Log.LogError("The embedded Breaching Charge icon could not be decoded.");
            return;
        }
        _texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
        Patch(new ChargeIconPatch());
        Patch(new ChargeIconViewPatch());
    }

    private static ItemIcon GetIcon(Item item, IntVec2 size)
    {
        if (_texture == null || size.X <= 0 || size.Y <= 0) return null;
        var key = ((long)size.X << 32) | (uint)size.Y;
        if (Icons.TryGetValue(key, out var icon)) return icon;
        var pixelsPerUnit = 100f * Math.Max((float)_texture.width / size.X, (float)_texture.height / size.Y);
        var sprite = Sprite.Create(_texture, new Rect(0f, 0f, _texture.width, _texture.height), Vector2.zero,
            pixelsPerUnit, 0, SpriteMeshType.FullRect);
        sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
        Sprites.Add(sprite);
        icon = new ItemIcon(IconsHash.GetItemHash(item), InGameStatus.InRaid) { Sprite = sprite };
        Icons[key] = icon;
        return icon;
    }

    internal static void ReleaseAssets()
    {
        Icons.Clear();
        foreach (var sprite in Sprites) if (sprite != null) UnityEngine.Object.Destroy(sprite);
        Sprites.Clear();
        if (_texture != null) UnityEngine.Object.Destroy(_texture);
        _texture = null;
    }

    private sealed class ChargeIconPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(ItemIconCreator), nameof(ItemIconCreator.GetItemIcon),
            new[] { typeof(Item), typeof(IntVec2).MakeByRefType(), typeof(bool) });

        [PatchPrefix]
        private static bool Prefix(Item item, ref IntVec2 size, ref ItemIcon __result)
        {
            if (item?.StringTemplateId != BreachingChargeModule.ItemTemplateId) return true;
            var icon = GetIcon(item, size);
            if (icon == null) return true;
            __result = icon;
            return false;
        }
    }

    private sealed class ChargeIconViewPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(ItemView), nameof(ItemView.RefreshIcon));

        [PatchPostfix]
        private static void Postfix(ItemView __instance)
        {
            var item = __instance.Item;
            if (item?.StringTemplateId != BreachingChargeModule.ItemTemplateId) return;
            var icon = GetIcon(item, ItemViewFactory.GetCellPixelSize(item.CalculateCellSize()));
            if (icon == null || __instance.MainImage == null) return;
            __instance._itemIcon = icon;
            __instance.MainImage.raycastTarget = false;
            __instance.IconChangedHandler();
        }
    }
}

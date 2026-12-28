using SPTushonka.Reflection.Patching;
using System.Reflection;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace SPTEssentials.Client.SpecialSlots;

internal sealed class ExtraSpecialSlotsLayoutModule : ClientModule
{
    private const int ColumnCount = 3;
    private const string CameraSpaceName = "SPTEssentials.CameraSpace";
    private static readonly HashSet<int> PendingPanels = new HashSet<int>();


    protected override string Name => "Expanded Special Slots";

    protected override void Enable()
    {
        Patch(new CreateSlotsPatch());
    }

    private sealed class CreateSlotsPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.Method(typeof(SearchableSlotView), "CreateSlots", new[] { typeof(Item) });

        [PatchPostfix]
        private static void Postfix(SearchableSlotView __instance, Item item)
        {
            if (!SPTEssentialsPlugin.Settings.EnableExpandedSpecialSlots.Value
                || !(item is CompoundItem pockets)
                || pockets.Slots.Count(slot =>
                    slot?.Name?.StartsWith("SpecialSlot", StringComparison.OrdinalIgnoreCase) == true) < 6)
            {
                return;
            }

            var panel = __instance._specSlotsPanel?.TryCast<RectTransform>();
            if (panel != null)
            {
                QueueGridLayout(panel);
            }
        }
    }

    private static void QueueGridLayout(RectTransform panel)
    {
        var grid = panel.GetComponent<GridLayoutGroup>();
        if (grid != null)
        {
            ConfigureGrid(panel, grid);
            return;
        }

        var plugin = SPTEssentialsPlugin.Instance?.Behaviour;
        if (plugin == null)
        {
            return;
        }

        var panelId = panel.GetInstanceID();
        if (PendingPanels.Add(panelId))
        {
            plugin.StartCoroutine(ReplaceLayout(panel, panelId));
        }
    }

    private static IEnumerator ReplaceLayout(RectTransform panel, int panelId)
    {
        try
        {
            if (panel == null)
            {
                yield break;
            }

            var oldLayout = panel.GetComponent<HorizontalLayoutGroup>();
            var oldPadding = CopyPadding(oldLayout?.padding);
            var oldSpacing = oldLayout?.spacing ?? 0f;

            if (oldLayout != null)
            {
                UnityEngine.Object.Destroy(oldLayout);
                yield return null;
            }

            if (panel == null)
            {
                yield break;
            }

            var grid = panel.GetComponent<GridLayoutGroup>()
                ?? panel.gameObject.AddComponent<GridLayoutGroup>();
            grid.padding = oldPadding;
            grid.spacing = new Vector2(oldSpacing, oldSpacing);
            ConfigureGrid(panel, grid);
        }
        finally
        {
            PendingPanels.Remove(panelId);
        }
    }

    private static RectOffset CopyPadding(RectOffset padding)
    {
        return padding == null
            ? new RectOffset()
            : new RectOffset(padding.left, padding.right, padding.top, padding.bottom);
    }

    private static void ConfigureGrid(RectTransform panel, GridLayoutGroup grid)
    {
        var cameraSpace = panel.Find(CameraSpaceName);
        if (cameraSpace == null)
        {
            cameraSpace = new GameObject(CameraSpaceName).AddComponent<RectTransform>();
            cameraSpace.SetParent(panel, false);
        }
        cameraSpace.SetAsLastSibling();
        foreach (var slotView in panel.GetComponentsInChildren<SlotView>(true))
        {
            if (slotView.Slot?.ID != "SpecialSlot3") continue;
            var thirdSlot = slotView.transform;
            while (thirdSlot.parent != null && thirdSlot.parent != panel)
            {
                thirdSlot = thirdSlot.parent;
            }
            if (thirdSlot.parent == panel)
            {
                cameraSpace.SetSiblingIndex(thirdSlot.GetSiblingIndex() + 1);
            }
            break;
        }

        var cell = ItemViewFactory.GetCellPixelSize(new IntVec2(1, 1));
        grid.cellSize = new Vector2(cell.X, cell.Y);
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = ColumnCount;

        var rowCount = Math.Max(1, (panel.childCount + ColumnCount - 1) / ColumnCount);
        var height = grid.padding.vertical
            + rowCount * grid.cellSize.y
            + Math.Max(0, rowCount - 1) * grid.spacing.y;

        panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
        if (panel.parent is RectTransform parent)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(parent);
        }

        RescaleSlotItems(panel);
    }

    private static void RescaleSlotItems(RectTransform panel)
    {
        foreach (var slotView in panel.GetComponentsInChildren<SlotView>())
        {
            var slotPlace = slotView._slotPlace;
            if (slotPlace != null)
            {
                slotView.ScaleItem(slotPlace.rect.size);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace SPTEssentials.Client.AttachmentMover;

internal static class AttachmentIconSnapshot
{
    internal static async Task<Sprite> Capture(AttachmentPreset layout,
        IReadOnlyList<(Transform Mount, string Path)> mounts, Func<Task<Sprite>> capture)
    {
        var originals = new List<(Transform Mount, Vector3 Position, Quaternion Rotation)>();
        var seen = new HashSet<int>();
        try
        {
            foreach (var entry in mounts)
            {
                var mount = entry.Mount;
                if (mount == null || !layout.Parts.TryGetValue(entry.Path, out var offset)
                    || offset.IsZero || !offset.HasMountPose || !seen.Add(mount.GetInstanceID())) continue;
                originals.Add((mount, mount.localPosition, mount.localRotation));
                mount.localPosition = new Vector3(offset.MountX, offset.MountY, offset.MountZ);
                mount.localRotation = new Quaternion(offset.MountRotationX, offset.MountRotationY, offset.MountRotationZ, offset.MountRotationW);
            }
            return await capture();
        }
        finally
        {
            foreach (var original in originals)
            {
                if (original.Mount == null) continue;
                original.Mount.localPosition = original.Position;
                original.Mount.localRotation = original.Rotation;
            }
        }
    }
}

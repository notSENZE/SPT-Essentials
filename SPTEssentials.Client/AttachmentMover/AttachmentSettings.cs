#nullable disable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace SPTEssentials.Client.AttachmentMover;

public sealed class AttachmentOffset
{
    public string TemplateId { get; set; } = "";
    public float Right { get; set; }
    public float Up { get; set; }
    public float Forward { get; set; }
    public float Pitch { get; set; }
    public float Yaw { get; set; }
    public float Roll { get; set; }

    public bool HasMountPose { get; set; }
    public float MountX { get; set; }
    public float MountY { get; set; }
    public float MountZ { get; set; }
    public float MountRotationX { get; set; }
    public float MountRotationY { get; set; }
    public float MountRotationZ { get; set; }
    public float MountRotationW { get; set; } = 1f;
    public bool HasLocalPose { get; set; }
    public float LocalX { get; set; }
    public float LocalY { get; set; }
    public float LocalZ { get; set; }
    public float RotationX { get; set; }
    public float RotationY { get; set; }
    public float RotationZ { get; set; }
    public float RotationW { get; set; } = 1f;

    internal System.Numerics.Vector3 PositionDelta(System.Numerics.Quaternion originalRotation)
    {
        return System.Numerics.Vector3.Transform(new System.Numerics.Vector3(LocalX, LocalY, LocalZ), originalRotation);
    }

    internal System.Numerics.Quaternion ApplyRotation(System.Numerics.Quaternion originalRotation)
    {
        return originalRotation * new System.Numerics.Quaternion(RotationX, RotationY, RotationZ, RotationW);
    }

    internal bool IsZero => Right == 0f && Up == 0f && Forward == 0f && Pitch == 0f && Yaw == 0f && Roll == 0f;

    internal bool SameAs(AttachmentOffset other)
    {
        if (other == null || TemplateId != other.TemplateId || Right != other.Right || Up != other.Up || Forward != other.Forward
            || Pitch != other.Pitch || Yaw != other.Yaw || Roll != other.Roll) return false;
        if (!HasLocalPose || !other.HasLocalPose) return true;
        return Math.Abs(LocalX - other.LocalX) < 0.00001f && Math.Abs(LocalY - other.LocalY) < 0.00001f
            && Math.Abs(LocalZ - other.LocalZ) < 0.00001f
            && Math.Abs(Math.Abs(RotationX * other.RotationX + RotationY * other.RotationY + RotationZ * other.RotationZ + RotationW * other.RotationW) - 1f) < 0.0001f;
    }

    internal bool IsValid()
    {
        return !string.IsNullOrWhiteSpace(TemplateId)
            && InRange(Right, 250f) && InRange(Up, 250f) && InRange(Forward, 250f)
            && InRange(Pitch, 180f) && InRange(Yaw, 180f) && InRange(Roll, 180f)
            && (!HasLocalPose || (float.IsFinite(LocalX) && float.IsFinite(LocalY) && float.IsFinite(LocalZ)
                && ValidRotation(RotationX, RotationY, RotationZ, RotationW)))
            && (!HasMountPose || (float.IsFinite(MountX) && float.IsFinite(MountY) && float.IsFinite(MountZ)
                && ValidRotation(MountRotationX, MountRotationY, MountRotationZ, MountRotationW)));
    }

    private static bool ValidRotation(float x, float y, float z, float w)
    {
        return float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(z) && float.IsFinite(w)
            && Math.Abs(x * x + y * y + z * z + w * w - 1f) < 0.01f;
    }

    private static bool InRange(float value, float limit) => float.IsFinite(value) && Math.Abs(value) <= limit;

    internal AttachmentOffset Copy() => new AttachmentOffset
    {
        TemplateId = TemplateId, Right = Right, Up = Up, Forward = Forward, Pitch = Pitch, Yaw = Yaw, Roll = Roll,
        HasMountPose = HasMountPose, MountX = MountX, MountY = MountY, MountZ = MountZ,
        MountRotationX = MountRotationX, MountRotationY = MountRotationY, MountRotationZ = MountRotationZ, MountRotationW = MountRotationW,
        HasLocalPose = HasLocalPose, LocalX = LocalX, LocalY = LocalY, LocalZ = LocalZ,
        RotationX = RotationX, RotationY = RotationY, RotationZ = RotationZ, RotationW = RotationW
    };
}

public sealed class AttachmentPreset
{
    public string WeaponTemplateId { get; set; } = "";
    public Dictionary<string, AttachmentOffset> Parts { get; set; } = new Dictionary<string, AttachmentOffset>();

    internal AttachmentPreset Copy()
    {
        var copy = new AttachmentPreset { WeaponTemplateId = WeaponTemplateId };
        foreach (var pair in Parts) copy.Parts[pair.Key] = pair.Value.Copy();
        return copy;
    }

    internal bool SameAs(AttachmentPreset other)
    {
        if (other == null) return System.Linq.Enumerable.All(Parts.Values, part => part.IsZero);
        if (WeaponTemplateId != other.WeaponTemplateId) return false;
        foreach (var pair in Parts)
        {
            if (pair.Value.IsZero) continue;
            if (!other.Parts.TryGetValue(pair.Key, out var part) || !pair.Value.SameAs(part)) return false;
        }
        foreach (var pair in other.Parts)
        {
            if (pair.Value.IsZero) continue;
            if (!Parts.TryGetValue(pair.Key, out var part) || !pair.Value.SameAs(part)) return false;
        }
        return true;
    }
}

public sealed class AttachmentSettings
{
    public int Version { get; set; } = 1;
    public string ProfileId { get; set; } = "";
    public Dictionary<string, AttachmentPreset> Builds { get; set; } = new Dictionary<string, AttachmentPreset>();
    public List<string> RemovedBuildIds { get; set; } = new List<string>();
    public Dictionary<string, AttachmentOffset> Items { get; set; } = new Dictionary<string, AttachmentOffset>();
    public Dictionary<string, AttachmentPreset> Presets { get; set; } = new Dictionary<string, AttachmentPreset>();

    public Dictionary<string, AttachmentPreset> Weapons { get; set; } = new Dictionary<string, AttachmentPreset>();

    internal AttachmentOffset FindOffset(string weaponId, string weaponTemplate, string slotPath, string itemId, string itemTemplate)
    {
        if (weaponId != null && Weapons.TryGetValue(weaponId, out var layout)
            && layout.WeaponTemplateId == weaponTemplate && layout.Parts.TryGetValue(slotPath, out var part)
            && (part.HasMountPose || part.TemplateId == itemTemplate))
        {
            return part;
        }
        return weaponId == null && Items.TryGetValue(itemId, out var offset) && offset.TemplateId == itemTemplate ? offset : null;
    }

    internal void SetOffset(string weaponId, string weaponTemplate, string slotPath, string itemId, AttachmentOffset offset)
    {
        Items[itemId] = offset.Copy();
        if (string.IsNullOrEmpty(weaponId)) return;
        if (!Weapons.TryGetValue(weaponId, out var layout) || layout.WeaponTemplateId != weaponTemplate)
        {
            layout = new AttachmentPreset { WeaponTemplateId = weaponTemplate };
            Weapons[weaponId] = layout;
        }
        layout.Parts[slotPath] = offset.Copy();
    }

    internal static int ImageHash(int original, int layout, int revision)
    {
        return unchecked(original * 397 ^ layout ^ revision * 104729);
    }

    internal int LayoutHash(string weaponId)
    {
        return Weapons.TryGetValue(weaponId, out var layout) ? LayoutHash(layout) : 0;
    }

    internal static int LayoutHash(AttachmentPreset layout)
    {
        unchecked
        {
            var hash = 17;
            foreach (var pair in System.Linq.Enumerable.OrderBy(layout.Parts, pair => pair.Key, StringComparer.Ordinal))
            {
                foreach (var character in pair.Key + pair.Value.TemplateId) hash = hash * 31 + character;
                var part = pair.Value;
                foreach (var value in new[] { part.Right, part.Up, part.Forward, part.Pitch, part.Yaw, part.Roll,
                    part.LocalX, part.LocalY, part.LocalZ, part.RotationX, part.RotationY, part.RotationZ, part.RotationW,
                    part.MountX, part.MountY, part.MountZ, part.MountRotationX, part.MountRotationY, part.MountRotationZ, part.MountRotationW })
                    hash = hash * 31 + value.GetHashCode();
                hash = hash * 31 + (part.HasLocalPose ? 1 : 0);
                hash = hash * 31 + (part.HasMountPose ? 1 : 0);
            }
            return hash;
        }
    }

    internal static AttachmentSettings Read(string path)
    {
        if (!File.Exists(path)) return new AttachmentSettings();
        return FromJson(File.ReadAllText(path));
    }

    internal static AttachmentSettings FromJson(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object
            || !document.RootElement.TryGetProperty("Version", out var version)
            || version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var number) || number != 1)
            throw new InvalidDataException("Missing or unsupported Attachment Mover settings version.");
        var settings = JsonSerializer.Deserialize<AttachmentSettings>(json);
        if (settings == null || settings.Version != 1 || settings.Items == null || settings.Presets == null || settings.Weapons == null || settings.Builds == null || settings.RemovedBuildIds == null || settings.ProfileId == null)
        {
            throw new InvalidDataException("Unsupported Attachment Mover settings format.");
        }
        foreach (var offset in settings.Items.Values)
        {
            if (offset == null || !offset.IsValid()) throw new InvalidDataException("Invalid attachment offset.");
        }
        foreach (var preset in System.Linq.Enumerable.Concat(System.Linq.Enumerable.Concat(settings.Presets.Values, settings.Weapons.Values), settings.Builds.Values))
        {
            if (preset == null || string.IsNullOrWhiteSpace(preset.WeaponTemplateId) || preset.Parts == null)
                throw new InvalidDataException("Invalid attachment preset.");
            foreach (var offset in preset.Parts.Values)
            {
                if (offset == null || !offset.IsValid()) throw new InvalidDataException("Invalid preset offset.");
            }
        }
        return settings;
    }

    internal void Write(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        if (File.Exists(path)) File.Copy(path, path + ".bak", true);
        File.Move(temporary, path, true);
    }
}

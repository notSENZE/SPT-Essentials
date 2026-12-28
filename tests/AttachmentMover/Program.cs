using System.Text.Json;
using SPTEssentials.Client.AttachmentMover;

var folder = Path.Combine(AppContext.BaseDirectory, "settings-test-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(folder);
var path = Path.Combine(folder, "attachments.json");
var passed = 0;
void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
    passed++;
}

var settings = AttachmentSettings.Read(path);
Check(settings.Items.Count == 0, "A missing file must start with no offsets.");
settings.Items["item1"] = new AttachmentOffset { TemplateId = "scope", Forward = 25f, Roll = -15f };
settings.Presets["AK"] = new AttachmentPreset
{
    WeaponTemplateId = "weapon",
    Parts = new Dictionary<string, AttachmentOffset> { ["mod_scope"] = settings.Items["item1"].Copy() }
};
settings.Write(path);
var restored = AttachmentSettings.Read(path);
Check(restored.Items["item1"].Forward == 25f && restored.Items["item1"].Roll == -15f, "Offsets must survive a restart.");
Check(restored.Presets["AK"].Parts["mod_scope"].TemplateId == "scope", "Presets must keep slot and template identities.");
restored.Items["item1"].Forward = 70f;
Check(restored.Presets["AK"].Parts["mod_scope"].Forward == 25f, "Editing an item must not mutate a saved preset.");
restored.Write(path);
Check(AttachmentSettings.Read(path + ".bak").Items["item1"].Forward == 25f, "Saving must preserve the previous file as backup.");
Check(!File.Exists(path + ".tmp"), "A successful save must leave no temporary file.");

foreach (var invalid in new[]
{
    "{", "{\"Version\":2}", "{\"Items\":null}",
    "{\"Items\":{\"x\":{\"TemplateId\":\"scope\",\"Forward\":251}}}",
    "{\"Presets\":{\"bad\":{\"WeaponTemplateId\":\"weapon\",\"Parts\":null}}}"
})
{
    File.WriteAllText(path, invalid);
    var rejected = false;
    try { AttachmentSettings.Read(path); }
    catch (Exception exception) when (exception is JsonException || exception is InvalidDataException) { rejected = true; }
    Check(rejected && File.ReadAllText(path) == invalid, "Invalid settings must be rejected without overwriting the file.");
}
Check(!new AttachmentOffset { TemplateId = "scope", Pitch = float.NaN }.IsValid(), "Nonfinite numbers must be rejected.");
Check(!new AttachmentOffset { TemplateId = "scope", Up = float.PositiveInfinity }.IsValid(), "Infinite shifts must be rejected.");
Check(new AttachmentOffset { TemplateId = "scope", Up = -250f, Roll = 180f }.IsValid(), "Valid slider boundaries must be accepted.");
settings = new AttachmentSettings();
settings.SetOffset("real-weapon", "HK416", "mod_handguard / mod_tactical", "preview-copy-part",
    new AttachmentOffset { TemplateId = "laser", Forward = 98f });
Check(settings.FindOffset("real-weapon", "HK416", "mod_handguard / mod_tactical", "actual-part", "laser")?.Forward == 98f,
    "Offsets edited on a preview copy must apply to the real weapon's slot despite different attachment IDs.");
Check(settings.FindOffset("another-weapon", "HK416", "mod_handguard / mod_tactical", "another-part", "laser") == null,
    "Another weapon of the same type must not inherit this weapon's layout.");
Check(settings.FindOffset("real-weapon", "HK416", "mod_handguard / mod_tactical", "actual-part", "different-laser") == null,
    "A different attachment template in the same slot must not inherit the old offset.");
Check(settings.FindOffset("real-weapon", "SCAR", "mod_handguard / mod_tactical", "actual-part", "laser") == null,
    "The weapon template must match the saved layout.");
settings.Write(path);
settings = AttachmentSettings.Read(path);
Check(settings.FindOffset("real-weapon", "HK416", "mod_handguard / mod_tactical", "new-preview-copy", "laser")?.Forward == 98f,
    "The real-weapon layout must survive saving and a fresh preview copy.");
settings.SetOffset("real-weapon", "HK416", "mod_handguard / mod_tactical", "actual-part", new AttachmentOffset { TemplateId = "laser" });
Check(settings.FindOffset("real-weapon", "HK416", "mod_handguard / mod_tactical", "preview-copy-part", "laser")?.Forward == 0f,
    "Resetting a weapon slot must override offsets retained on old preview IDs.");
File.WriteAllText(path, "{\"Weapons\":{\"weapon\":{\"WeaponTemplateId\":\"HK416\",\"Parts\":null}}}");
var rejectedLayout = false;
try { AttachmentSettings.Read(path); }
catch (InvalidDataException) { rejectedLayout = true; }
Check(rejectedLayout, "Malformed weapon layouts must not be loaded.");
var pose = new AttachmentOffset
{
    TemplateId = "suppressor", Forward = -80f, HasLocalPose = true,
    LocalX = 0.08f, RotationW = 1f
};
var originalRotation = System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.UnitY, 0.7f);
var localShift = pose.PositionDelta(originalRotation);
var previewPose = System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.UnitX, 0.2f);
var raidPose = System.Numerics.Quaternion.CreateFromYawPitchRoll(1.7f, -0.8f, 0.4f);
var previewWorldShift = System.Numerics.Vector3.Transform(localShift, previewPose);
var raidWorldShift = System.Numerics.Vector3.Transform(localShift, raidPose);
Check(System.Numerics.Vector3.Distance(System.Numerics.Vector3.Transform(previewWorldShift, System.Numerics.Quaternion.Inverse(previewPose)),
    System.Numerics.Vector3.Transform(raidWorldShift, System.Numerics.Quaternion.Inverse(raidPose))) < 0.000001f,
    "Changing the whole weapon pose must not change the local attachment displacement.");
Check(Math.Abs(localShift.Length() - 0.08f) < 0.000001f, "Rotating a mount must preserve the displacement length.");
Check(Math.Abs(System.Numerics.Quaternion.Dot(pose.ApplyRotation(originalRotation), originalRotation) - 1f) < 0.000001f,
    "A pure translation must preserve the attachment's original rotation.");
var savedPose = pose.Copy();
pose.LocalX = 0.25f;
Check(savedPose.LocalX == 0.08f && savedPose.HasLocalPose, "Presets must copy local poses without sharing mutable offsets.");
settings = new AttachmentSettings();
settings.SetOffset("weapon", "HK416", "mod_muzzle", "item", savedPose);
var hash = settings.LayoutHash("weapon");
settings.Write(path);
settings = AttachmentSettings.Read(path);
Check(settings.LayoutHash("weapon") == hash, "Weapon icon identity must survive a restart.");
Check(settings.FindOffset("weapon", "HK416", "mod_muzzle", "copy", "suppressor").LocalX == 0.08f,
    "The stored local pose must survive saving and loading on another model of the same weapon.");
settings.Weapons["weapon"].Parts["mod_muzzle"].Forward = -90f;
Check(settings.LayoutHash("weapon") != hash, "Changing an offset must invalidate the old weapon icon.");
Check(new AttachmentOffset { TemplateId = "stock" }.IsZero && !savedPose.IsZero,
    "Unchanged parts must be distinguishable so they need no per-frame processing.");
Check(!new AttachmentOffset { TemplateId = "bad", HasLocalPose = true, LocalX = float.NaN }.IsValid(),
    "Invalid local positions must be rejected.");
Check(!new AttachmentOffset { TemplateId = "bad", HasLocalPose = true, RotationW = 0f }.IsValid(),
    "Invalid local rotations must be rejected.");
var committed = new AttachmentPreset
{
    WeaponTemplateId = "HK416",
    Parts = new Dictionary<string, AttachmentOffset>
    {
        ["mod_stock"] = new AttachmentOffset { TemplateId = "stock", Forward = -19f, HasLocalPose = true,
            HasMountPose = true, MountY = -0.02f, RotationW = 1f, MountRotationW = 1f }
    }
};
var draft = committed.Copy();
draft.Parts["mod_stock"].Forward = -25f;
Check(committed.Parts["mod_stock"].Forward == -19f && !draft.SameAs(committed), "Editing a preset draft must not change the real weapon.");
var assembled = draft.Copy();
Check(assembled.SameAs(draft), "A successfully assembled weapon must receive the complete draft layout.");
draft.Parts["mod_stock"].MountY = -0.05f;
Check(assembled.Parts["mod_stock"].MountY == -0.02f, "Assembly must copy mount poses instead of sharing the draft's mutable data.");
settings = new AttachmentSettings();
settings.Builds["native-preset-id"] = draft.Copy();
settings.Weapons["real-weapon"] = committed.Copy();
settings.Write(path);
settings = AttachmentSettings.Read(path);
Check(settings.Builds["native-preset-id"].Parts["mod_stock"].Forward == -25f, "Native preset IDs and their independent layouts must survive a restart.");
Check(settings.Weapons["real-weapon"].Parts["mod_stock"].Forward == -19f, "Saving a draft must leave the real weapon unchanged until assembly.");
Check(settings.FindOffset("real-weapon", "HK416", "mod_stock", "replacement-stock", "new-stock")?.MountY == -0.02f,
    "A customized mounting point must retain its position when its attachment is replaced.");
var reset = new AttachmentPreset { WeaponTemplateId = "HK416" };
reset.Parts["mod_stock"] = new AttachmentOffset { TemplateId = "stock" };
Check(reset.SameAs(null), "Zero offsets must compare equal to an unmodified weapon.");
Check(!new AttachmentOffset { TemplateId = "bad", HasMountPose = true, MountX = float.NaN }.IsValid(),
    "Mount poses must be validated independently of legacy local poses.");
settings.Items["old-part"] = new AttachmentOffset { TemplateId = "stock", Forward = 50f };
settings.Weapons["reset-weapon"] = new AttachmentPreset { WeaponTemplateId = "HK416" };
Check(settings.FindOffset("reset-weapon", "HK416", "mod_stock", "old-part", "stock") == null,
    "Resetting a weapon layout must not reactivate old item-ID offsets.");
var rejectedResponse = false;
try { AttachmentSettings.FromJson("{\"err\":404,\"data\":null}"); }
catch (InvalidDataException) { rejectedResponse = true; }
Check(rejectedResponse, "An unrelated or error server response must not be accepted as an empty layout database.");
Console.WriteLine($"Attachment Mover: {passed} checks passed.");
foreach (var file in Directory.GetFiles(folder)) File.Delete(file);
Directory.Delete(folder);

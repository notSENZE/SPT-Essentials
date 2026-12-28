using System.Text.Json;
using SPTEssentials.Client.AttachmentMover;
using SPTEssentials.Server.AttachmentMover;
using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Utils.Json;

var folder = System.IO.Path.Combine(AppContext.BaseDirectory, "layout-test-" + Guid.NewGuid().ToString("N"));
var store = new AttachmentLayoutStore(folder, true);
var json = new JsonUtil(Array.Empty<IJsonConverterRegistrator>());
var router = new AttachmentLayoutRouter(json, store);
var profile = new MongoId("000000000000000000000001");
var other = new MongoId("000000000000000000000002");
var passed = 0;
void Check(bool condition, string message) { if (!condition) throw new Exception(message); passed++; }
var empty = await router.HandleStaticAsync("/senze/essentials/layouts/load", null, profile, "");
Check((string)empty == "null", "A new profile must explicitly report that no server layout exists.");
var settings = new AttachmentSettings();
settings.SetOffset("000000000000000000000010", "HK416", "mod_stock", "part", new AttachmentOffset { TemplateId = "stock", Forward = -19f });
settings.Builds["preset"] = settings.Weapons["000000000000000000000010"].Copy();
var payload = JsonSerializer.Serialize(new AttachmentLayoutRequest { Layouts = settings });
var saved = await router.HandleStaticAsync("/senze/essentials/layouts/save", payload, profile, "");
Check((string)saved == "{\"saved\":true}", "The actual SPT router must deserialize the client payload and acknowledge saving.");
var loaded = AttachmentSettings.FromJson((string)await router.HandleStaticAsync("/senze/essentials/layouts/load", null, profile, ""));
Check(loaded.Weapons["000000000000000000000010"].Parts["mod_stock"].Forward == -19f, "Weapon layouts must survive a server roundtrip.");
Check(loaded.Builds["preset"].Parts["mod_stock"].Forward == -19f, "Native presets must survive a server roundtrip.");
Check(store.Load(other) == "null", "A different profile must not receive the first profile's layouts.");
var reloaded = new AttachmentLayoutStore(folder, false);
Check(AttachmentSettings.FromJson(reloaded.Load(profile)).Builds.ContainsKey("preset"), "The server store must survive a restart.");

var item = new Item { Id = new MongoId("000000000000000000000010") };
var child = new Item { Id = new MongoId("000000000000000000000011"), ParentId = item.Id.ToString() };
var items = new List<Item> { item, child };
items.ReplaceIDs();
var remapped = AttachmentSettings.FromJson(reloaded.Load(profile));
Check(item.Id.ToString() != "000000000000000000000010" && remapped.Weapons.ContainsKey(item.Id.ToString()),
    "The real SPT ReplaceIDs method and server Harmony patch must carry the layout to the new weapon ID.");
Check(remapped.Weapons[item.Id.ToString()].Parts["mod_stock"].Forward == -19f, "ID changes must preserve position values.");
Check(child.ParentId == item.Id.ToString(), "Layout handling must not interfere with SPT's parent-ID remapping.");

var update = new AttachmentSettings();
update.RemovedBuildIds.Add("preset");
reloaded.Save(profile, update);
var removed = AttachmentSettings.FromJson(reloaded.Load(profile));
Check(!removed.Builds.ContainsKey("preset") && removed.Weapons.ContainsKey(item.Id.ToString()),
    "Removing a native preset must preserve weapon layouts and server-created remapped IDs.");
var rejected = false;
try { await router.HandleStaticAsync("/senze/essentials/layouts/save", "{\"Layouts\":{\"Version\":999}}", profile, ""); }
catch (InvalidDataException) { rejected = true; }
Check(rejected && AttachmentSettings.FromJson(store.Load(profile)).Weapons.Count > 0,
    "Invalid client data must be rejected without replacing the stored layouts.");
Console.WriteLine($"Attachment Server: {passed} checks passed against the installed SPT router, serializer and ID replacement code.");
foreach (var file in Directory.EnumerateFiles(folder)) File.Delete(file);
Directory.Delete(folder);

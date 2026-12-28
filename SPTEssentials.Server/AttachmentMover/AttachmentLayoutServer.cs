using System.Reflection;
using Path = System.IO.Path;
using System.Text.Json;
using System.Text.Json.Serialization;
using HarmonyLib;
using SPTEssentials.Client.AttachmentMover;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Extensions;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Utils;
using SPTarkov.Server.Core.Models.Utils;

namespace SPTEssentials.Server.AttachmentMover;

public sealed record AttachmentLayoutRequest : IRequestData
{
    [JsonPropertyName("Layouts")]
    public AttachmentSettings Layouts { get; set; } = new();
}

[Injectable(InjectionType.Singleton)]
public sealed class AttachmentLayoutStore
{
    private readonly string _folder;
    private readonly Dictionary<string, AttachmentSettings> _profiles = new();
    private readonly object _gate = new();

    public AttachmentLayoutStore() : this(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!, "attachment-layouts"), true) { }

    internal AttachmentLayoutStore(string folder, bool registerIds)
    {
        _folder = folder;
        if (Directory.Exists(_folder))
        {
            foreach (var path in Directory.EnumerateFiles(_folder, "*.json"))
                _profiles[Path.GetFileNameWithoutExtension(path)] = AttachmentSettings.Read(path);
        }
        IdReplacementPatch.Store = this;
        if (registerIds) new Harmony(ModInfo.Guid + ".attachment-ids").CreateClassProcessor(typeof(IdReplacementPatch)).Patch();
    }

    internal string Load(MongoId profile)
    {
        lock (_gate)
        {
            return _profiles.TryGetValue(profile.ToString(), out var settings) ? JsonSerializer.Serialize(settings) : "null";
        }
    }

    internal string Save(MongoId profile, AttachmentSettings incoming)
    {
        // Validate the same fields that the client accepts before storing remote input.
        incoming = AttachmentSettings.FromJson(JsonSerializer.Serialize(incoming));
        lock (_gate)
        {
            var id = profile.ToString();
            if (!_profiles.TryGetValue(id, out var saved)) saved = new AttachmentSettings { ProfileId = id };
            foreach (var pair in incoming.Weapons) saved.Weapons[pair.Key] = pair.Value.Copy();
            foreach (var pair in incoming.Builds) saved.Builds[pair.Key] = pair.Value.Copy();
            foreach (var pair in incoming.Presets) saved.Presets[pair.Key] = pair.Value.Copy();
            foreach (var removed in incoming.RemovedBuildIds) saved.Builds.Remove(removed);
            _profiles[id] = saved;
            saved.Write(Path.Combine(_folder, id + ".json"));
            return "{\"saved\":true}";
        }
    }

    internal void TransferIds(IEnumerable<(Item Item, string PreviousId)> changed)
    {
        lock (_gate)
        {
            var replacements = changed.Where(pair => pair.PreviousId != pair.Item.Id.ToString()).ToArray();
            foreach (var profile in _profiles)
            {
                var dirty = false;
                foreach (var pair in replacements)
                {
                    if (!profile.Value.Weapons.TryGetValue(pair.PreviousId, out var layout)) continue;
                    profile.Value.Weapons[pair.Item.Id.ToString()] = layout.Copy();
                    dirty = true;
                }
                if (dirty) profile.Value.Write(Path.Combine(_folder, profile.Key + ".json"));
            }
        }
    }

    [HarmonyPatch(typeof(ItemExtensions), nameof(ItemExtensions.ReplaceIDs))]
    private static class IdReplacementPatch
    {
        internal static AttachmentLayoutStore? Store;

        [HarmonyPrefix]
        private static void Prefix(IEnumerable<Item> items, out (Item Item, string PreviousId)[] __state)
        {
            __state = items.Select(item => (item, item.Id.ToString())).ToArray();
        }

        [HarmonyPostfix]
        private static void Postfix((Item Item, string PreviousId)[] __state) => Store?.TransferIds(__state);
    }
}

[Injectable]
public sealed class AttachmentLayoutRouter(JsonUtil json, AttachmentLayoutStore store) : StaticRouter(json,
[
    new RouteAction<EmptyRequestData>("/senze/essentials/layouts/load",
        (url, request, profile, output, token) => new ValueTask<string>(store.Load(profile))),
    new RouteAction<AttachmentLayoutRequest>("/senze/essentials/layouts/save",
        (url, request, profile, output, token) => new ValueTask<string>(store.Save(profile, request.Layouts)))
])
{ }

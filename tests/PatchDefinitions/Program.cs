using System.Reflection;
using System.Runtime.Loader;

if (args.Length != 2) throw new ArgumentException("Expected the SPT directory and client DLL path.");
var game = Path.GetFullPath(args[0]);
var clientPath = Path.GetFullPath(args[1]);
var folders = new[]
{
    Path.GetDirectoryName(clientPath),
    Path.Combine(game, "BepInEx", "core"),
    Path.Combine(game, "BepInEx", "interop"),
    Path.Combine(game, "BepInEx", "plugins", "sptushonka"),
    Path.Combine(game, "BepInEx", "plugins", "WTT-ClientCommonLib")
};
AssemblyLoadContext.Default.Resolving += (context, name) =>
{
    foreach (var folder in folders)
    {
        var path = Path.Combine(folder, name.Name + ".dll");
        if (File.Exists(path)) return context.LoadFromAssemblyPath(path);
    }
    return null;
};
var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(clientPath);
var patches = assembly.GetTypes().Where(type => type.BaseType?.FullName == "SPTushonka.Reflection.Patching.ModulePatch").ToArray();
if (patches.Length == 0) throw new Exception("No client patches found.");
foreach (var type in patches)
{
    Activator.CreateInstance(type, nonPublic: true);
}
Console.WriteLine($"PatchDefinitions: {patches.Length} patch constructors accepted by the installed SPT ModulePatch. No game methods were patched.");

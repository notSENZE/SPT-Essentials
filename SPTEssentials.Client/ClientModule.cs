using System.Collections.Generic;
using SPTushonka.Reflection.Patching;

namespace SPTEssentials.Client;

internal abstract class ClientModule
{
    private static readonly List<ModulePatch> Patches = new List<ModulePatch>();
    protected abstract string Name { get; }
    internal void EnableSafely() => Enable();
    protected abstract void Enable();

    internal static void Patch(ModulePatch patch)
    {
        patch.Enable();
        Patches.Add(patch);
    }

    internal static void DisablePatches()
    {
        for (var index = Patches.Count - 1; index >= 0; index--)
        {
            Patches[index].Disable();
        }
        Patches.Clear();
    }
}

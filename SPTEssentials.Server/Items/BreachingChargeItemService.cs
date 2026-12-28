using System.Reflection;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using WTTServerCommonLib;

namespace SPTEssentials.Server.Items;

[Injectable(InjectionType.Singleton, TypePriority = OnLoadOrder.Preload + 2)]
public sealed class BreachingChargeItemService(
    WTTServerCommonLib.WTTServerCommonLib wttCommon,
    EssentialsServerConfig config) : IOnLoad
{
    public async Task OnLoadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!config.EnableBreacher)
        {
            return;
        }

        await wttCommon.CustomItemServiceExtended.CreateCustomItems(
            Assembly.GetExecutingAssembly(),
            Path.Join("db", "CustomItems"));

    }
}

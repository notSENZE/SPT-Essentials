using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace SPTEssentials.Server.Items;

[Injectable(InjectionType.Singleton, TypePriority = OnLoadOrder.PostLoad + 1_001)]
public sealed class RaidToolTransferService(TemplateTable templates) : IOnLoad
{
    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var templateId in new[] { "666b11055a706400b717cfa5", "6ac93f365b9b86dcfded477e" })
        {
            if (templates.Items.TryGetValue(new MongoId(templateId), out var item))
            {
                item.Properties.DiscardLimit = -1;
            }
        }

        return Task.CompletedTask;
    }
}

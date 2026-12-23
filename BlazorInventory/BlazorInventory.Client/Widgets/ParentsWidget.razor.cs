using Bit.BlazorUI;
using BlazorInventory.Abstractions.ViewModels;
using Microsoft.AspNetCore.Components;

namespace BlazorInventory.Client.Widgets;

public sealed partial class ParentsWidget
{
    /// <summary>
    /// Item to show parents for
    /// </summary>
    [Parameter]
    [EditorRequired]
    public Guid ItemId { get; set; }

    /// <inheritdoc />
    protected override Task<ICollection<ItemView>> ComputeState(CancellationToken cancellationToken) =>
        ItemService.GetAncestors(ItemId, cancellationToken);

    private List<BitBreadcrumbItem> BreadcrumbItems =>
    [
        .. State.ValueOrDefault?
            .Select(static i => new BitBreadcrumbItem
            {
                Text = i.Name,
                Href = $"/Item/{i.Id}",
            }) ?? []
    ];
}

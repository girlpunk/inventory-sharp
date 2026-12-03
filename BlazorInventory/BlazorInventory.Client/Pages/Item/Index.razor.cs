using BlazorInventory.Abstractions.ViewModels;
using Microsoft.AspNetCore.Components;

namespace BlazorInventory.Client.Pages.Item;

public partial class Index
{
    [SupplyParameterFromQuery(Name = "q")]
    public string? SearchText { get; set; }

    /// <inheritdoc />
    protected override async Task<IList<ItemView>> ComputeState(CancellationToken cancellationToken) =>
        string.IsNullOrWhiteSpace(SearchText)
            ? (await ItemService.List(cancellationToken)).ToList()
            : (await ItemService.Search(SearchText, cancellationToken)).ToList();
}

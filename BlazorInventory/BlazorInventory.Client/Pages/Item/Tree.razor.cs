namespace BlazorInventory.Client.Pages.Item;

using Bit.BlazorUI;
using Abstractions.ViewModels;

public partial class Tree
{
    private List<ItemView> LazyTreeRoots { get; set; } = [];

    protected override async Task OnParametersSetAsync()
    {
        LazyTreeRoots = (await ItemService.ListRoots()).ToList();
        await base.OnParametersSetAsync();
    }

    private async Task<IEnumerable<ItemView>?> LoadChildrenAsync(BitDataGridChildrenRequest<ItemView> request)
    {
        var parent = request.Parent;
        return await ItemService.ListChildren(parent.Id!.Value, request.CancellationToken);
    }
}

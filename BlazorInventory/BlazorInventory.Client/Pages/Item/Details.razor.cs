namespace BlazorInventory.Client.Pages.Item;

using Abstractions.Command;
using Abstractions.ViewModels;
using ActualLab.CommandR;
using Bit.BlazorUI;
using Microsoft.AspNetCore.Components;

public sealed partial class Details
{
    /// <summary>
    /// ID of the item to show the details for
    /// </summary>
    [Parameter]
    public Guid Id { get; set; }

    [Inject] private ILogger<Details> Logger { get; set; } = null!;

    private bool _moveDialogOpen;
    private Guid? _moveTarget;

    /// <inheritdoc />
    protected override async Task<ItemView> ComputeState(CancellationToken cancellationToken)
    {
        Logger.LogDebug("Item Details Compute Called");
        var item = await ItemService.Get(Id, cancellationToken);

        Logger.LogDebug("Item Details Compute Completed: {ItemView}", item);
        return item;
    }

    private async Task Delete()
    {
        await Commander.Run(new DeleteCommand<ItemView>
        {
            Obj = State.Value
        }).ConfigureAwait(false);

        NavigationManager.NavigateTo("/Item/");
    }

    protected override void OnAfterRender(bool firstRender)
    {
        Logger.LogDebug("Item After Render Called");
        base.OnAfterRender(firstRender);
    }

    private async Task MoveItem()
    {
        var command = new SetItemParentCommand()
        {
            ItemId = Id,
            ParentId = _moveTarget
        };

        await Commander.Call(command);

        _moveDialogOpen = false;
    }

    private async ValueTask<BitDropdownItemsProviderResult<BitDropdownItem<Guid>>> GetNewParents(BitDropdownItemsProviderRequest<BitDropdownItem<Guid>> request)
    {
        var items = string.IsNullOrWhiteSpace(request.Search)
            ? await ItemService.List(request.CancellationToken)
            : await ItemService.Search(request.Search, request.CancellationToken);

        var options = items.Where(i => i.Id != Id)
            .Select(static i => new BitDropdownItem<Guid>
            {
                Text = i.Name,
                Value = i.Id!.Value,
                Data = i,
                AriaLabel = i.Name,
                ItemType = BitDropdownItemType.Normal
            }).ToList();

        return BitDropdownItemsProviderResult.From(options, items.Count());
    }
}

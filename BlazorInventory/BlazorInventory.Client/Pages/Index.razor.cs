namespace BlazorInventory.Client.Pages;

using Abstractions.Command;
using ActualLab.CommandR;
using Bit.BlazorUI;

public partial class Index
{
    /// <inheritdoc />
    protected override async Task<Counts> ComputeState(CancellationToken cancellationToken) =>
        new()
        {
            Items = await ItemService.Count(cancellationToken),
            Labels = await LabelService.Count(cancellationToken),
            Scans = await ScanService.Count(cancellationToken),
            //var momentsAgo = await Time.GetMomentsAgo(changeTime);
            // return count; // $"{count}, changed {momentsAgo}";
        };

    /// <summary>
    /// Counts for each type of item
    /// </summary>
    public sealed class Counts
    {
        /// <summary>
        /// Number of Items
        /// </summary>
        internal int Items { get; init; }

        /// <summary>
        /// Number of Labels
        /// </summary>
        internal int Labels { get; init; }

        /// <summary>
        /// Number of Scans
        /// </summary>
        internal int Scans { get; init; }
    }

    private bool _moveDialogOpen;
    private Guid? _moveTarget;
    private Guid? _moveParent;

    private async ValueTask<BitDropdownItemsProviderResult<BitDropdownItem<Guid>>> GetNewParents(BitDropdownItemsProviderRequest<BitDropdownItem<Guid>> request)
    {
        var items = string.IsNullOrWhiteSpace(request.Search)
            ? await ItemService.List(request.CancellationToken)
            : await ItemService.Search(request.Search, request.CancellationToken);

        var options = items
            .Select(static i => new BitDropdownItem<Guid>
            {
                Text = i.Name,
                Value = i.Id!.Value,
                Data = i,
                AriaLabel = i.Name,
                ItemType = BitDropdownItemType.Normal,
            }).ToList();

        return BitDropdownItemsProviderResult.From(options, items.Count());
    }

    private async Task MoveItem()
    {
        var command = new SetItemParentCommand()
        {
            ItemId = _moveTarget!.Value,
            ParentId = _moveParent,
        };

        await Commander.Call(command);

        _moveDialogOpen = false;
    }
}

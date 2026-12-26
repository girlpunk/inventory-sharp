namespace BlazorInventory.Client.Pages.Item;

using System.ComponentModel.DataAnnotations;
using Abstractions.Command;
using Abstractions.Models;
using Abstractions.ViewModels;
using ActualLab.CommandR;
using Bit.BlazorUI;
using Microsoft.AspNetCore.Components;

public sealed partial class Create
{
    /// <summary>
    /// Scanner being used at the time of creating the item
    /// </summary>
    [SupplyParameterFromQuery(Name = "scanner")]
    public Guid? ScannerId { get; set; }

    /// <summary>
    /// Label type that was scanned, in URL compatible format
    /// </summary>
    [SupplyParameterFromQuery(Name = "type")]
    public int? LabelTypeRaw
    {
        get => (int?) LabelType;
        set => LabelType = (LabelType?) value;
    }

    /// <summary>
    /// Label type that was scanned
    /// </summary>
    private LabelType? LabelType { get; set; }

    /// <summary>
    /// Identifier from the label that was scanned
    /// </summary>
    [SupplyParameterFromQuery(Name = "identifier")]
    public string? Identifier { get; set; }

    /// <summary>
    /// Latitude from scan
    /// </summary>
    [SupplyParameterFromQuery(Name = "latitude")]
    public double? Latitude { get; set; }

    /// <summary>
    /// Longitude from scan
    /// </summary>
    [SupplyParameterFromQuery(Name = "longitude")]
    public double? Longitude { get; set; }

    private CreateModel Model { get; } = new();

    /// <summary>
    /// DTO for the item being created
    /// </summary>
    private sealed class CreateModel
    {
        // Item stuff
        /// <summary>
        /// Name of the item
        /// </summary>
        [MaxLength(120)]
        public string? Name { get; set; }

        /// <summary>
        /// Description of the item
        /// </summary>
        [MaxLength(1024)]
        public string Description { get; set; } = "";

        /// <summary>
        /// ID of the item's parent, or null for no parent
        /// </summary>
        public Guid? ParentId { get; set; }

        /// <summary>
        /// Identifier shown on the label
        /// </summary>
        [MaxLength(256)]
        public string Identifier { get; set; } = "";

        /// <summary>
        /// What type of label this is
        /// </summary>
        public LabelType? LabelType { get; set; }

        /// <summary>
        /// ID of the foreign server the item belongs to, or null for no foreign server
        /// </summary>
        public Guid? ForeignServerId { get; set; }
    }

    private async Task Submit()
    {
        //Create Item
        var item = await Commander.Call(new UpdateCommand<ItemView>
        {
            Obj = new ItemView
            {
                Created = DateTimeOffset.Now,
                Description = Model.Description,
                Name = Model.Name,
                ParentId = Model.ParentId,
            }
        });

        //Create Label
        //TODO: Generate Identifier
        if (Model.LabelType != null && !string.IsNullOrWhiteSpace(Model.Identifier))
        {
            var label = await Commander.Call(new UpdateCommand<ItemLabelView>
            {
                Obj = new ItemLabelView
                {
                    Identifier = Model.Identifier,
                    LabelType = Model.LabelType.Value,
                    ItemId = item.Id!.Value,
                    ForeignServerId = Model.ForeignServerId,
                    Created = DateTimeOffset.Now,
                }
            });

            //Create Scan
            var scan = await Commander.Call(new ScanLabelCommand
            {
                LabelId = label.Id,
                ScannerId = ScannerId,
                LabelType = Model.LabelType.Value,
                //TODO: Make optional
                CreateScanRecord = true,
                ScannerLatitude = Latitude,
                ScannerLongitude = Longitude
            });

            //Go to scan page
            NavigationManager.NavigateTo($"/Scan/{scan.Scan!.Id}");
        }

        //Go to item page
        NavigationManager.NavigateTo($"/Item/{item.Id}");
    }

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        await base.OnParametersSetAsync();

        if (LabelType != null)
            Model.LabelType = LabelType.Value;

        if (Identifier != null)
        {
            if (Identifier.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                Identifier.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            {
                //https://r.lu.gl/a/A808AZ
                var url = new Uri(Identifier, UriKind.Absolute);

                Model.Identifier = Identifier;

                var foreignServer = await ForeignServerService.Find(url.Host);
                if (foreignServer != null)
                {
                    Model.ForeignServerId = foreignServer;
                    Model.Identifier = url.AbsolutePath;
                }
            }
            else
            {
                Model.Identifier = Identifier;
            }
        }
    }

    private async Task ConvertNamespace()
    {
        var url = new Uri(Model.Identifier, UriKind.Absolute);

        var foreignServer = await Commander.Call(new UpdateCommand<ForeignServerView>
        {
            Obj = new ForeignServerView
            {
                Namespace = url.Host
            }
        });

        Model.ForeignServerId = foreignServer.Id;
        Model.Identifier = url.AbsolutePath;
    }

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
                ItemType = BitDropdownItemType.Normal
            }).ToList();

        return BitDropdownItemsProviderResult.From(options, items.Count());
    }
}

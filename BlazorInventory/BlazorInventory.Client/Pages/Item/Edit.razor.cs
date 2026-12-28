using ActualLab.CommandR;
using Bit.Borm;
using BlazorInventory.Abstractions.Command;
using BlazorInventory.Abstractions.ViewModels;
using Microsoft.AspNetCore.Components;

namespace BlazorInventory.Client.Pages.Item;

public partial class Edit
{
    protected override async Task OnParametersSetAsync()
    {
        await base.OnParametersSetAsync();

        Model = await ItemService.Get(Id);
    }

    [Parameter] public Guid Id { get; set; }

    private ItemView Model { get; set; } = null!;

    private readonly BormDefinition _definition = BormBuilder.For<ItemView>()
        .Title("Edit Item")
        .Field(static x => x.Name, static f => f.Required().Placeholder("Item Name").MaxLength(128))
        .Field(static x => x.Description, static f => f.AsMarkdown().MaxLength(1024))
        .Build();

    private async Task Save(BormState state)
    {
        var command = new UpdateCommand<ItemView>()
        {
            Obj = Model,
        };

        await Commander.Call(command);
        NavigationManager.NavigateTo($"/Item/{Id}");
    }
}
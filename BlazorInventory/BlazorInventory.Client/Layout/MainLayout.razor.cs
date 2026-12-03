using Microsoft.AspNetCore.Components;

namespace BlazorInventory.Client.Layout;

public sealed partial class MainLayout
{
    private string SearchText
    {
        get;
        set
        {
            field = value;
            UpdateSearch();
        }
    } = "";

    [Inject]
    public NavigationManager NavigationManager { get; set; } = null!;

    private void UpdateSearch()
    {
        NavigationManager.NavigateTo($"Item/?q={SearchText}");
    }
}

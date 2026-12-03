namespace BlazorInventory.Abstractions.ViewModels;

public abstract record BaseViewModel
{
    /// <summary>
    /// Unique Identifier
    /// </summary>
    public Guid? Id { get; set; }

    /// <summary>
    /// When the object was last updated
    /// </summary>
    public DateTimeOffset Updated { get; set; }
}

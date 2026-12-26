namespace BlazorInventory.Abstractions.ViewModels;

/// <summary>
/// Tag applied to an item
/// </summary>
public record ItemTagView
{
    /// <summary>
    /// Item the tag is applied to
    /// </summary>
    public required Guid ItemId { get; init; }

    /// <summary>
    /// Tag value
    /// </summary>
    public required string Tag { get; set; }

    /// <summary>
    /// Tag value
    /// </summary>
    public required string Value { get; set; }

    /// <summary>
    /// When the object was last updated
    /// </summary>
    public DateTimeOffset Updated { get; set; }
}

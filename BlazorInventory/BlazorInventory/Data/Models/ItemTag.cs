using System.ComponentModel.DataAnnotations;

namespace BlazorInventory.Data.Models;

/// <summary>
/// Tag applied to an item
/// </summary>
public class ItemTag
{
    /// <summary>
    /// Item the tag is applied to
    /// </summary>
    public required Guid ItemId { get; set; }

    /// <summary>
    /// Tag value
    /// </summary>
    [MaxLength(128)]
    public required string Tag { get; set; }

    /// <summary>
    /// Tag value
    /// </summary>
    [MaxLength(1024)]
    public required string Value { get; set; }

    /// <summary>
    /// Item the tag is applied to
    /// </summary>
    public virtual Item Item { get; init; } = null!;

    /// <summary>
    /// When the tag was last updated
    /// </summary>
    public DateTimeOffset Updated { get; set; }
}

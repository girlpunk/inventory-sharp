namespace BlazorInventory.Abstractions.Command;

using System.Reactive;
using ActualLab.CommandR;

/// <summary>
/// Set the parent of an item
/// </summary>
public sealed partial record SetItemParentCommand : ICommand<Unit>
{
    /// <summary>
    /// Item to be updated
    /// </summary>
    public Guid ItemId { get; set; }

    /// <summary>
    /// Item to set as parent
    /// </summary>
    public Guid? ParentId { get; set; }
}

namespace BlazorInventory.Abstractions.Service;

using ActualLab.CommandR.Configuration;
using ActualLab.Fusion;
using Command;
using ViewModels;

/// <inheritdoc />
public interface IItemService : ICRUDService<ItemView>
{
    /// <summary>
    /// List the direct children of a given item
    /// </summary>
    /// <param name="id">Parent item</param>
    /// <param name="cancellationToken">Cancellation token</param>
    [ComputeMethod]
    public Task<ICollection<ItemView>> ListChildren(Guid id, CancellationToken cancellationToken = default);

    [ComputeMethod]
    public Task<ICollection<ItemView>> Search(string searchTerm, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get parents, grandparents, etc., of a given item
    /// </summary>
    [ComputeMethod]
    public Task<ICollection<ItemView>> GetAncestors(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// items where `ParentId is null`
    /// </summary>
    [ComputeMethod]
    public Task<ICollection<ItemView>> ListRoots(CancellationToken cancellationToken = default);

    [CommandHandler]
    public Task SetItemParent(SetItemParentCommand command, CancellationToken cancellationToken = default);
}

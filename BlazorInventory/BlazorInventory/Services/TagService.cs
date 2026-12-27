using ActualLab;
using ActualLab.CommandR;
using ActualLab.Fusion;
using ActualLab.Fusion.EntityFramework;
using ActualLab.Fusion.EntityFramework.Operations;
using ActualLab.Reflection;
using BlazorInventory.Abstractions.Command;
using BlazorInventory.Abstractions.Service;
using BlazorInventory.Abstractions.ViewModels;
using BlazorInventory.Data;
using BlazorInventory.Data.Models;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace BlazorInventory.Services;

/// <inheritdoc />
[DeferredInvalidationMode(DeferredInvalidationMode.Local)]
public class TagService(IServiceProvider serviceProvider) : DbServiceBase<ApplicationDbContext>(serviceProvider), ITagService
{
    /// <inheritdoc />
    [ComputeMethod]
    public virtual async Task<ICollection<ItemTagView>> List(Guid itemId, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await DbHub.CreateDbContext(cancellationToken);
        return await dbContext.ItemTags.Where(l => l.ItemId == itemId).ProjectToType<ItemTagView>().ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    [ComputeMethod]
    public virtual async Task<int> Count(CancellationToken cancellationToken = default)
    {
        await using var dbContext = await DbHub.CreateDbContext(cancellationToken);
        return await dbContext.ItemTags.CountAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    [ComputeMethod]
    public virtual async Task<ICollection<ItemTagView>> List(CancellationToken cancellationToken = default)
    {
        await using var dbContext = await DbHub.CreateDbContext(cancellationToken);
        return await dbContext.ItemTags.ProjectToType<ItemTagView>().ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    [ComputeMethod]
    public virtual async Task<ItemTagView> Get(Guid id, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await DbHub.CreateDbContext(cancellationToken);
        return await dbContext.ItemTags.Where(i => i.ItemId == id).ProjectToType<ItemTagView>().SingleAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public virtual async Task<ItemTagView> Update(UpdateCommand<ItemTagView> command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(command.Obj);

        var context = CommandContext.GetCurrent();
        DbOperationScope<ApplicationDbContext>.GetOrCreate(context).Require();

        await using var dbContext = await DbHub.CreateOperationDbContext(cancellationToken);

        var item = await dbContext.ItemTags.FindAsync(DbKey.Compose(command.Obj.ItemId, command.Obj.Tag), cancellationToken).ConfigureAwait(false);

        if (item == null)
        {
            item = (ItemTag) typeof(ItemTag).CreateInstance();
            dbContext.ItemTags.Add(item);
        }

        item.ItemId = command.Obj.ItemId;
        item.Tag = command.Obj.Tag;
        item.Value = command.Obj.Value;
        item.Updated = DateTimeOffset.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Invalidation.Defer(() =>
        {
            _ = Get(command.Obj.ItemId, CancellationToken.None);
            _ = List(CancellationToken.None);
            _ = Count(CancellationToken.None);
        });

        return item.Adapt<ItemTagView>();
    }

    /// <inheritdoc />
    public virtual async Task Delete(DeleteCommand<ItemTagView> command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var context = CommandContext.GetCurrent();
        DbOperationScope<ApplicationDbContext>.GetOrCreate(context).Require();

        await using var dbContext = await DbHub.CreateOperationDbContext(cancellationToken);

        var item = await dbContext.ItemTags.FindAsync(DbKey.Compose(command.Obj.ItemId, command.Obj.Tag), cancellationToken).ConfigureAwait(false);

        if (item == null)
            throw new InvalidOperationException("Could not find object to delete");

        dbContext.ItemTags.Remove(item);

        Invalidation.Defer(() =>
        {
            _ = Get(command.Obj.ItemId, CancellationToken.None);
            _ = List(CancellationToken.None);
            _ = Count(CancellationToken.None);
        });

        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}

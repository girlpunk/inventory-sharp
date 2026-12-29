namespace BlazorInventory.Services;

using Abstractions.Command;
using Abstractions.Service;
using Abstractions.ViewModels;
using ActualLab;
using ActualLab.CommandR;
using ActualLab.Fusion;
using ActualLab.Fusion.EntityFramework;
using ActualLab.Fusion.EntityFramework.Operations;
using Data;
using Data.Models;
using Mapster;
using Microsoft.EntityFrameworkCore;

/// <inheritdoc />
[DeferredInvalidationMode(DeferredInvalidationMode.Local)]
public class PhotoService(IServiceProvider serviceProvider) : DbServiceBase<ApplicationDbContext>(serviceProvider), IPhotoService
{
    [ComputeMethod]
    public virtual async Task<ICollection<ItemPhotoView>> List(Guid itemId, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await DbHub.CreateDbContext(cancellationToken);
        return await dbContext.ItemPhotos
            .Where(p => p.ItemId == itemId)
            .ProjectToType<ItemPhotoView>()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <inheritdoc />
    [ComputeMethod]
    public virtual async Task<int> Count(CancellationToken cancellationToken = default)
    {
        await using var dbContext = await DbHub.CreateDbContext(cancellationToken).ConfigureAwait(false);
        return await dbContext.ItemPhotos.CountAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    [ComputeMethod]
    public virtual async Task<ICollection<ItemPhotoView>> List(CancellationToken cancellationToken = default)
    {
        await using var dbContext = await DbHub.CreateDbContext(cancellationToken).ConfigureAwait(false);

        return await dbContext.ItemPhotos.ProjectToType<ItemPhotoView>().ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    [ComputeMethod]
    public virtual async Task<ItemPhotoView> Get(Guid id, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await DbHub.CreateDbContext(cancellationToken).ConfigureAwait(false);
        return await dbContext.ItemPhotos.Where(i => i.Id == id).ProjectToType<ItemPhotoView>().SingleAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public virtual async Task<ItemPhotoView> Update(UpdateCommand<ItemPhotoView> command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(command.Obj);

        var context = CommandContext.GetCurrent();
        DbOperationScope<ApplicationDbContext>.GetOrCreate(context).Require();

        await using var dbContext = await DbHub.CreateOperationDbContext(cancellationToken).ConfigureAwait(false);

        ItemPhoto? item;
        if (command.Obj.Id == null)
        {
            item = new ItemPhoto()
            {
                Data = command.Obj.Data,
                ItemId = command.Obj.ItemId,
                Title = command.Obj.Title,
                Uploaded = DateTimeOffset.UtcNow,
            };

            dbContext.ItemPhotos.Add(item);
        }
        else
        {
            item = await dbContext.ItemPhotos.FindAsync(DbKey.Compose(command.Obj.Id), cancellationToken).ConfigureAwait(false);

            if (item != null)
                item.Title = command.Obj.Title;
            else
                throw new InvalidOperationException("Could not find object to update");
        }

        item.Updated = DateTimeOffset.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Invalidation.Defer(() =>
        {
            _ = Get(item.Id, CancellationToken.None);
            _ = List(CancellationToken.None);
            _ = List(command.Obj.ItemId, CancellationToken.None);

            if (command.Obj.Id == null)
                _ = Count(CancellationToken.None);
            else
                _ = Get(command.Obj.Id.Value, CancellationToken.None);
        });

        return item.Adapt<ItemPhotoView>();
    }

    /// <inheritdoc />
    public virtual async Task Delete(DeleteCommand<ItemPhotoView> command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(command.Obj.Id);

        var context = CommandContext.GetCurrent();
        DbOperationScope<ApplicationDbContext>.GetOrCreate(context).Require();

        await using var dbContext = await DbHub.CreateOperationDbContext(cancellationToken).ConfigureAwait(false);

        var item = await dbContext.ItemPhotos.FindAsync(DbKey.Compose(command.Obj.Id), cancellationToken).ConfigureAwait(false);

        if (item == null)
            throw new InvalidOperationException("Could not find object to delete");

        dbContext.ItemPhotos.Remove(item);
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Invalidation.Defer(() =>
        {
            _ = Get(command.Obj.Id.Value, CancellationToken.None);
            _ = List(item.ItemId, CancellationToken.None);
            _ = List(CancellationToken.None);
            _ = Count(CancellationToken.None);
        });
    }
}

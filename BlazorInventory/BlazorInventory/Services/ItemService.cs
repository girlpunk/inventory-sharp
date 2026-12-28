namespace BlazorInventory.Services;

using Abstractions.Command;
using Abstractions.Service;
using Abstractions.ViewModels;
using ActualLab;
using ActualLab.CommandR;
using ActualLab.CommandR.Configuration;
using ActualLab.Fusion;
using ActualLab.Fusion.EntityFramework;
using ActualLab.Fusion.EntityFramework.Operations;
using Data;
using Data.Models;
using Mapster;
using Microsoft.EntityFrameworkCore;

/// <inheritdoc cref="IItemService"  />
[DeferredInvalidationMode(DeferredInvalidationMode.Local)]
public class ItemService(IServiceProvider serviceProvider) : CRUDService<Item, ItemView>(serviceProvider), IItemService
{
    /// <inheritdoc />
    public override Func<ApplicationDbContext, DbSet<Item>> DbSet => static context => context.Items;

    /// <inheritdoc />
    public override void DoUpdate(ItemView input, Item output)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(input);

        output.Created = input.Created;
        output.Description = input.Description;
        output.Name = input.Name;
        output.ParentId = input.ParentId;

        if (input.Id != null)
            output.Id = input.Id.Value;
    }

    /// <inheritdoc />
    [ComputeMethod]
    public virtual async Task<ICollection<ItemView>> ListChildren(Guid id, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await DbHub.CreateDbContext(cancellationToken);
        return await dbContext.Items.Where(i => i.ParentId == id).ProjectToType<ItemView>().ToListAsync(cancellationToken).ConfigureAwait(false);
    }

    [ComputeMethod]
    public virtual async Task<ICollection<ItemView>> Search(string searchTerm, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await DbHub.CreateDbContext(cancellationToken);
        return await dbContext.Items
            .Where(i =>
                (i.Name != null && i.Name.ToLower().Contains(searchTerm.ToLower()))
                || (i.Description != null && i.Description.ToLower().Contains(searchTerm.ToLower()))
                || i.Labels.Any(l => l.Identifier.ToLower().Contains(searchTerm.ToLower()))
                || i.Tags.Any(t =>
                    t.Tag.ToLower().Contains(searchTerm.ToLower())
                    || t.Value.ToLower().Contains(searchTerm.ToLower())
                )
            )
            .ProjectToType<ItemView>()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    [ComputeMethod]
    public virtual async Task<ICollection<ItemView>> GetAncestors(Guid id, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await DbHub.CreateDbContext(cancellationToken);

        var item = await dbContext.Items
            .Include(static i => i.Parent)
            .SingleAsync(i => i.Id == id, cancellationToken)
            .ConfigureAwait(false);

        if (item.Parent == null)
            return [item.Adapt<ItemView>()];

        var parents = new List<Item> { item };
        var iterations = 25;
        while (iterations > 0)
        {
            var last = parents[^1];
            await dbContext.Entry(last)
                .Reference(static b => b.Parent)
                .LoadAsync(cancellationToken)
                .ConfigureAwait(false);
            if (last.Parent == null || parents.Contains(last.Parent))
                break;

            parents.Add(last.Parent);
            iterations--;
        }

        return
        [
            .. parents
                .Select(static i => i.Adapt<ItemView>())
                .Reverse()
        ];
    }

    [ComputeMethod]
    public virtual async Task<ICollection<ItemView>> ListRoots(CancellationToken cancellationToken = default)
    {
        await using var dbContext = await DbHub.CreateDbContext(cancellationToken);
        return await dbContext.Items
            .Where(static i => i.ParentId == null)
            .ProjectToType<ItemView>()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    [CommandHandler]
    public virtual async Task SetItemParent(SetItemParentCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(command.ItemId);

        var context = CommandContext.GetCurrent();
        DbOperationScope<ApplicationDbContext>.GetOrCreate(context).Require();

        await using var dbContext = await DbHub.CreateOperationDbContext(cancellationToken).ConfigureAwait(false);

        var item = await DbSet(dbContext).FindAsync(DbKey.Compose(command.ItemId), cancellationToken).ConfigureAwait(false);

        if (item == null)
            throw new InvalidOperationException("Could not find object to update");

        var oldParentId = item.ParentId;

        if (command.ParentId != null)
        {
            var parent = await DbSet(dbContext).FindAsync(DbKey.Compose(command.ParentId.Value), cancellationToken)
                .ConfigureAwait(false);

            if (command.ParentId != null && parent == null)
                throw new InvalidOperationException("Could not find parent to update");

            if (command.ParentId == command.ItemId)
                throw new InvalidOperationException("Cannot make item its own parent");

            var parentTree = await GetAncestors(command.ParentId!.Value, cancellationToken).ConfigureAwait(false);
            if (parentTree.Select(static p => p.Id).Contains(command.ItemId))
                throw new InvalidOperationException("Cannot create parent loop");

            item.ParentId = command.ParentId;
            item.Updated = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            Invalidation.Defer(() =>
            {
                _ = Get(command.ParentId.Value, CancellationToken.None);
                _ = ListChildren(command.ParentId.Value, CancellationToken.None);
            });
        }
        else
        {
            item.ParentId = null;
            item.Updated = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        Invalidation.Defer(() =>
        {
            _ = Get(item.Id, CancellationToken.None);
            _ = GetAncestors(command.ItemId, CancellationToken.None);
            _ = List(CancellationToken.None);

            if (oldParentId == null || command.ParentId == null)
                _ = ListRoots(CancellationToken.None);

            if (oldParentId != null)
                _ = ListChildren(oldParentId.Value, CancellationToken.None);
        });
    }
}

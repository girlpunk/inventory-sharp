using BlazorInventory.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace BlazorInventory.Data;

internal static class SeedRootItems
{
    internal static readonly Guid BaseId = new Guid("fd34c7f4-aa8a-4b2c-9376-2459ef4e5f7d");
    internal static readonly Guid WorldId = new Guid("769b0159-5792-5fbd-a73c-232ff9ac2bee");
    internal static readonly Guid EarthId = new Guid("5f73a4ac-306a-5242-8b3d-10c52bd9cb94");
    internal static readonly Guid PeopleId = new Guid("241ba27f-c0d1-566f-a2f5-6cfbc3d647be");

    internal static async Task SeedAsync(DbContext context, bool _, CancellationToken cancellationToken)
    {
        // World
        var world = await context
            .Set<Item>()
            .FirstOrDefaultAsync(static b => b.Id == WorldId, cancellationToken)
            .ConfigureAwait(false);
        if (world == null)
        {
            await context.Set<Item>()
                .AddAsync(
                    new Item
                    {
                        Id = WorldId,
                        Name = "World",
                        Description = "Default container for the entire world",
                        ParentId = null,
                        Created = DateTimeOffset.MinValue,
                    },
                    cancellationToken)
                .ConfigureAwait(false);
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        // Earth
        var earth = await context
            .Set<Item>()
            .FirstOrDefaultAsync(static b => b.Id == EarthId, cancellationToken)
            .ConfigureAwait(false);
        if (earth == null)
        {
            await context
                .Set<Item>()
                .AddAsync(
                    new Item
                    {
                        Id = EarthId,
                        Name = "Earth",
                        Description = "Default container for the planet earth",
                        ParentId = WorldId,
                        Created = DateTimeOffset.MinValue,
                    }, cancellationToken)
                .ConfigureAwait(false);
            await context
                .SaveChangesAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        // People
        var people = await context
            .Set<Item>()
            .FirstOrDefaultAsync(static b => b.Id == PeopleId, cancellationToken)
            .ConfigureAwait(false);
        if (people == null)
        {
            await context
                .Set<Item>()
                .AddAsync(
                    new Item
                    {
                        Id = PeopleId,
                        Name = "People",
                        Description = "Default container for people",
                        ParentId = WorldId,
                        Created = DateTimeOffset.MinValue,
                    },
                    cancellationToken)
                .ConfigureAwait(false);
            await context
                .SaveChangesAsync(cancellationToken)
                .ConfigureAwait(false);
        }
    }
}

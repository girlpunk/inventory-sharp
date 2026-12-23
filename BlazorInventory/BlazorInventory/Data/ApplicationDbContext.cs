namespace BlazorInventory.Data;

using ActualLab.Fusion.EntityFramework.Operations;
using Models;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

/// <inheritdoc />
public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : IdentityDbContext<ApplicationUser>(options), IDataProtectionKeyContext
{
    /// <summary>
    /// Other inventory servers we know about
    /// </summary>
    public DbSet<ForeignServer> ForeignServers { get; protected set; } = null!;

    /// <summary>
    /// Things that are inventoried
    /// </summary>
    public DbSet<Item> Items { get; protected set; } = null!;

    /// <summary>
    /// Labels for Items
    /// </summary>
    public DbSet<ItemLabel> ItemLabels { get; protected set; } = null!;

    /// <summary>
    /// Photos of Items
    /// </summary>
    public DbSet<ItemPhoto> ItemPhotos { get; protected set; } = null!;

    /// <summary>
    /// Scans of Labels
    /// </summary>
    public DbSet<LabelScan> LabelScans { get; protected set; } = null!;

    /// <summary>
    /// Tags for Items
    /// </summary>
    public DbSet<ItemTag> ItemTags { get; protected set; } = null!;

    /// <summary>
    /// Label Scanners
    /// </summary>
    public DbSet<Scanner> Scanners { get; protected set; } = null!;

    // ActualLab.Fusion.EntityFramework.Operations tables
    public DbSet<DbOperation> Operations { get; protected set; } = null!;
    public DbSet<DbEvent> Events { get; protected set; } = null!;

    // ActualLab.Fusion.EntityFramework tables
    // public DbSet<DbAuthUser> AuthUsers { get; protected set; } = null!;
    // public DbSet<DbUserIdentity<long>> AuthUserIdentities { get; protected set; } = null!;
    // public DbSet<DbAuthSessionInfo> AuthSessions { get; protected set; } = null!;
    // public DbSet<DbKeyValue> KeyValues { get; protected set; } = null!;

    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; } = null!;

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        base.OnModelCreating(builder);

        builder.Entity<ItemTag>()
            .HasKey(static e => new { e.ItemId, e.Tag });

        builder.Entity<ForeignServer>()
            .HasIndex(static f => f.Namespace)
            .IsUnique();

        builder.Entity<ForeignServer>()
            .Property(static p => p.Id)
            .ValueGeneratedOnAdd();

        builder.Entity<Item>()
            .Property(static p => p.Id)
            .ValueGeneratedOnAdd();

        builder.Entity<ItemLabel>()
            .Property(static p => p.Id)
            .ValueGeneratedOnAdd();

        builder.Entity<ItemPhoto>()
            .Property(static p => p.Id)
            .ValueGeneratedOnAdd();

        builder.Entity<LabelScan>()
            .Property(static p => p.Id)
            .ValueGeneratedOnAdd();

        builder.Entity<Scanner>()
            .Property(static p => p.Id)
            .ValueGeneratedOnAdd();

        builder.Entity<ItemLabel>()
            .HasIndex(static l => new { l.ForeignServerId, l.Identifier })
            .IsUnique();
    }
}

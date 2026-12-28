namespace BlazorInventory.Data;

using ActualLab.Fusion.EntityFramework.Operations;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Models;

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

        builder.Entity<ItemTag>(static b =>
        {
            b.HasKey(static e => new { e.ItemId, e.Tag });

            b.HasOne(static t => t.Item)
                .WithMany(static i => i.Tags)
                .HasForeignKey(static t => t.ItemId)
                .HasPrincipalKey(static i => i.Id);
        });

        builder.Entity<ForeignServer>(static b =>
        {
            b.HasIndex(static f => f.Namespace)
                .IsUnique();

            b.Property(static p => p.Id)
                .ValueGeneratedOnAdd();
        });

        builder.Entity<Item>(static b =>
        {
            b.Property(static p => p.Id)
                .ValueGeneratedOnAdd();

            b.HasOne(static i => i.Parent)
                .WithMany()
                .HasForeignKey(static i => i.ParentId)
                .HasPrincipalKey(static i => i.Id);
        });

        builder.Entity<ItemLabel>(static b =>
        {
            b.Property(static p => p.Id)
                .ValueGeneratedOnAdd();

            b.HasIndex(static l => new { l.ForeignServerId, l.Identifier })
                .IsUnique();

            b.HasOne(static l => l.Item)
                .WithMany(static i => i.Labels)
                .HasForeignKey(static l => l.ItemId)
                .HasPrincipalKey(static i => i.Id);

            b.HasOne(static l => l.ForeignServer)
                .WithMany()
                .HasForeignKey(static l => l.ForeignServerId)
                .HasPrincipalKey(static f => f.Id);
        });

        builder.Entity<ItemPhoto>(static b =>
        {
            b.Property(static p => p.Id)
                .ValueGeneratedOnAdd();

            b.HasOne(static p => p.Item)
                .WithMany(static i => i.Photos)
                .HasForeignKey(static p => p.ItemId)
                .HasPrincipalKey(static i => i.Id);
        });

        builder.Entity<LabelScan>(static b =>
        {
            b.Property(static p => p.Id)
                .ValueGeneratedOnAdd();

            b.HasOne(static s => s.Label)
                .WithMany(static l => l.Scans)
                .HasForeignKey(static s => s.LabelId)
                .HasPrincipalKey(static l => l.Id);

            b.HasOne(static s => s.Scanner)
                .WithMany(static s => s.Scans)
                .HasForeignKey(static s => s.ScannerId)
                .HasPrincipalKey(static s => s.Id);
        });

        builder.Entity<Scanner>(static b =>
        {
            b.Property(static p => p.Id)
                .ValueGeneratedOnAdd();

            b.HasOne(static s => s.ParentItem)
                .WithMany()
                .HasForeignKey(static s => s.ParentItemId)
                .HasPrincipalKey(static i => i.Id);
        });
    }
}

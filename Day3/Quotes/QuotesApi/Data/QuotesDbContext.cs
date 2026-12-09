using Microsoft.EntityFrameworkCore;
using QuotesApi.Domain;
using QuotesApi.Models;

namespace QuotesApi.Data;

public class QuotesDbContext : DbContext
{
    public QuotesDbContext(DbContextOptions<QuotesDbContext> options)
        : base(options)
    {
    }

    // Lets SqlServerQuotesDbContext pass its own options type.
    protected QuotesDbContext(DbContextOptions options)
        : base(options)
    {
    }

    public DbSet<Quote> Quotes => Set<Quote>();

    public DbSet<Collection> Collections => Set<Collection>();

    public DbSet<User> Users => Set<User>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Quote>(entity =>
        {
            entity.HasKey(q => q.Id);

            entity.Property(q => q.Author)
                .IsRequired()
                .HasMaxLength(Quote.AuthorMaxLength);

            entity.Property(q => q.Text)
                .IsRequired()
                .HasMaxLength(Quote.TextMaxLength);

            entity.Property(q => q.CreatedAt)
                .IsRequired();

            entity.Property(q => q.IsDeleted)
                .IsRequired();

            entity.Property(q => q.CreatedBy)
                .HasMaxLength(200);

            // Soft-deleted quotes are invisible to every query.
            entity.HasQueryFilter(q => !q.IsDeleted);
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(u => u.Id);

            entity.Property(u => u.Email)
                .IsRequired()
                .HasMaxLength(User.EmailMaxLength);

            entity.HasIndex(u => u.Email)
                .IsUnique();

            // A BCrypt hash is 60 characters.
            entity.Property(u => u.PasswordHash)
                .IsRequired()
                .HasMaxLength(100);
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(t => t.Id);

            // SHA-256 as hex is 64 characters.
            entity.Property(t => t.TokenHash)
                .IsRequired()
                .HasMaxLength(64);

            entity.HasIndex(t => t.TokenHash)
                .IsUnique();

            entity.Property(t => t.CreatedAt).IsRequired();
            entity.Property(t => t.ExpiresAt).IsRequired();

            entity.Property(t => t.FamilyId).IsRequired();
            entity.HasIndex(t => t.FamilyId);

            entity.Property(t => t.ReplacedByTokenHash)
                .HasMaxLength(64);

            // Two requests refreshing the same token at once: the second save fails
            // because RevokedAt changed under it, so a token is never rotated twice.
            entity.Property(t => t.RevokedAt)
                .IsConcurrencyToken();

            entity.HasOne<User>()
                .WithMany()
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Collection>(entity =>
        {
            entity.HasKey(c => c.Id);

            entity.Property(c => c.Name)
                .IsRequired()
                .HasMaxLength(Collection.NameMaxLength);

            entity.Property(c => c.OwnerId)
                .IsRequired()
                .HasMaxLength(100);

            // CollectionItem is an owned type: it has no DbSet and is saved
            // and loaded only through its Collection.
            entity.OwnsMany(c => c.Items, items =>
            {
                items.ToTable("CollectionItems");
                items.WithOwner().HasForeignKey("CollectionId");
                items.Property<int>("Id");
                items.HasKey("Id");
                items.Property(i => i.QuoteId).IsRequired();
                items.Property(i => i.AddedAt).IsRequired();

                // Database backup for the "no duplicate QuoteIds" invariant.
                items.HasIndex("CollectionId", nameof(CollectionItem.QuoteId))
                    .IsUnique();
            });

            // EF writes to the private _items list, not the read-only Items property.
            entity.Navigation(c => c.Items)
                .UsePropertyAccessMode(PropertyAccessMode.Field);
        });
    }
}
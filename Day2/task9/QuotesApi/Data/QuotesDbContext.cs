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

    public DbSet<Quote> Quotes => Set<Quote>();

    public DbSet<Collection> Collections => Set<Collection>();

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

            // Soft-deleted quotes are invisible to every query.
            entity.HasQueryFilter(q => !q.IsDeleted);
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
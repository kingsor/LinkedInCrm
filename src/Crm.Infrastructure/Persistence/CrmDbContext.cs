using System.Text.RegularExpressions;
using Crm.Domain;
using Microsoft.EntityFrameworkCore;

namespace Crm.Infrastructure.Persistence;

public class CrmDbContext(DbContextOptions<CrmDbContext> options) : DbContext(options)
{
    public DbSet<Contact> Contacts => Set<Contact>();
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<Interaction> Interactions => Set<Interaction>();
    public DbSet<Tag> Tags => Set<Tag>();
    public DbSet<ImportRun> ImportRuns => Set<ImportRun>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Contact>(e =>
        {
            e.Property(x => x.FirstName).HasMaxLength(200).IsRequired();
            e.Property(x => x.LastName).HasMaxLength(200).IsRequired();
            e.Property(x => x.Email).HasMaxLength(320);
            e.Property(x => x.Position).HasMaxLength(500);
            e.Property(x => x.LinkedInUrl).HasMaxLength(500);
            e.Property(x => x.LinkedInKey).HasMaxLength(500);
            e.HasIndex(x => x.LinkedInKey).IsUnique();
            e.HasIndex(x => new { x.LastName, x.FirstName });

            e.HasOne(x => x.Company)
                .WithMany(x => x.Contacts)
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.SetNull);

            e.HasMany(x => x.Tags)
                .WithMany(x => x.Contacts)
                .UsingEntity(j => j.ToTable("contact_tags"));
        });

        b.Entity<Company>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(300).IsRequired();
            e.Property(x => x.NormalizedName).HasMaxLength(300).IsRequired();
            e.HasIndex(x => x.NormalizedName).IsUnique();
        });

        b.Entity<Interaction>(e =>
        {
            e.Property(x => x.Kind).HasConversion<string>().HasMaxLength(40);
            e.Property(x => x.Direction).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Subject).HasMaxLength(500);
            e.Property(x => x.ConversationId).HasMaxLength(200);
            e.Property(x => x.ExternalId).HasMaxLength(64);

            e.HasOne(x => x.Contact)
                .WithMany(x => x.Interactions)
                .HasForeignKey(x => x.ContactId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasIndex(x => new { x.ContactId, x.ExternalId }).IsUnique();
            e.HasIndex(x => new { x.ContactId, x.OccurredAt });
            e.HasIndex(x => new { x.Kind, x.OccurredAt });
        });

        b.Entity<Tag>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Color).HasMaxLength(20);
            e.HasIndex(x => x.Name).IsUnique();
        });

        b.Entity<ImportRun>(e => e.Property(x => x.Source).HasMaxLength(300));

        ApplySnakeCaseNames(b);
    }

    /// <summary>Tabelle e colonne in snake_case: più comode da interrogare con psql.</summary>
    private static void ApplySnakeCaseNames(ModelBuilder b)
    {
        foreach (var entity in b.Model.GetEntityTypes())
        {
            if (entity.GetTableName() is { } table)
                entity.SetTableName(ToSnake(table));

            foreach (var p in entity.GetProperties())
                p.SetColumnName(ToSnake(p.GetColumnName()));

            foreach (var k in entity.GetKeys())
                if (k.GetName() is { } kn) k.SetName(ToSnake(kn));

            foreach (var fk in entity.GetForeignKeys())
                if (fk.GetConstraintName() is { } fkn) fk.SetConstraintName(ToSnake(fkn));

            foreach (var ix in entity.GetIndexes())
                if (ix.GetDatabaseName() is { } ixn) ix.SetDatabaseName(ToSnake(ixn));
        }
    }

    private static string ToSnake(string name) =>
        Regex.Replace(name, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant();
}

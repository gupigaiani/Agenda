using Agenda.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Agenda.Infrastructure;

public sealed class ApplicationUser : IdentityUser;
public sealed class AgendaDbContext(DbContextOptions<AgendaDbContext> options) : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Contact> Contacts => Set<Contact>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();
    public DbSet<AuditEntry> Audit => Set<AuditEntry>();
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<Contact>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.OwnerId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.Name).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(254).IsRequired();
            entity.Property(x => x.Phone).HasMaxLength(11).IsRequired();
            entity.HasIndex(x => new { x.OwnerId, x.Email }).IsUnique().HasDatabaseName("IX_Contacts_OwnerId_Email");
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<OutboxMessage>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Payload).HasColumnType("jsonb").IsRequired();
            entity.HasIndex(x => x.OccurredAt).HasFilter("\"PublishedAt\" IS NULL");
        });
        builder.Entity<AuditEntry>(entity =>
        {
            entity.HasKey(x => x.EventId);
            entity.Property(x => x.OwnerId).HasMaxLength(450).IsRequired();
            entity.Property(x => x.Action).HasMaxLength(20).IsRequired();
            entity.HasIndex(x => new { x.OwnerId, x.ContactId, x.OccurredAt });
        });
    }
}

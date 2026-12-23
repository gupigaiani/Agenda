using System.Text.Json;
using Agenda.Application;
using Agenda.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Agenda.Infrastructure;

public sealed class ContactRepository(AgendaDbContext db) : IContactRepository
{
    public Task<Contact?> Find(Guid id, string ownerId, CancellationToken ct) =>
        db.Contacts.SingleOrDefaultAsync(x => x.Id == id && x.OwnerId == ownerId, ct);
    public Task<bool> EmailExists(string email, string ownerId, Guid? exceptId, CancellationToken ct) =>
        db.Contacts.AnyAsync(x => x.OwnerId == ownerId && x.Email == email && (!exceptId.HasValue || x.Id != exceptId), ct);
    public async Task<Page<ContactDto>> Search(string ownerId, SearchContacts request, CancellationToken ct)
    {
        var query = db.Contacts.AsNoTracking().Where(x => x.OwnerId == ownerId);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim().ToLowerInvariant();
            var phone = Contact.NormalizePhone(search);
            query = query.Where(x => x.Name.ToLower().Contains(search) || x.Email.Contains(search) || (phone.Length > 0 && x.Phone.Contains(phone)));
        }
        var total = await query.CountAsync(ct);
        var ordered = (request.Sort, request.Descending) switch
        {
            ("email", false) => query.OrderBy(x => x.Email),
            ("email", true) => query.OrderByDescending(x => x.Email),
            ("createdAt", false) => query.OrderBy(x => x.CreatedAt),
            ("createdAt", true) => query.OrderByDescending(x => x.CreatedAt),
            (_, true) => query.OrderByDescending(x => x.Name),
            _ => query.OrderBy(x => x.Name)
        };
        var items = await ordered.ThenBy(x => x.Id).Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .Select(x => new ContactDto(x.Id, x.Name, x.Email, x.Phone, x.CreatedAt, x.UpdatedAt)).ToListAsync(ct);
        return new(items, total, request.Page, request.PageSize);
    }
    public async Task<IReadOnlyList<AuditDto>> History(Guid id, string ownerId, CancellationToken ct) =>
        await db.Audit.AsNoTracking().Where(x => x.ContactId == id && x.OwnerId == ownerId).OrderByDescending(x => x.OccurredAt)
            .Select(x => new AuditDto(x.EventId, x.ContactId, x.Action, x.OccurredAt)).ToListAsync(ct);
    public void Add(Contact contact) => db.Contacts.Add(contact);
    public void Remove(Contact contact) => db.Contacts.Remove(contact);
    public void Enqueue(ContactChanged message) => db.Outbox.Add(new()
    {
        Id = message.EventId, Payload = JsonSerializer.Serialize(message), OccurredAt = message.OccurredAt
    });
    public async Task Save(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_Contacts_OwnerId_Email" })
        { throw new ConflictException(); }
    }
}

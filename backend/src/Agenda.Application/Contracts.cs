using Agenda.Domain;

namespace Agenda.Application;

public sealed record ContactInput(string Name, string Email, string Phone);
public sealed record ContactDto(Guid Id, string Name, string Email, string Phone, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt)
{
    public static ContactDto From(Contact contact) => new(contact.Id, contact.Name, contact.Email, contact.Phone, contact.CreatedAt, contact.UpdatedAt);
}
public sealed record Page<T>(IReadOnlyList<T> Items, int Total, int PageNumber, int PageSize);
public sealed record AuditDto(Guid EventId, Guid ContactId, string Action, DateTimeOffset OccurredAt);
public sealed record SearchContacts(string? Search = null, int Page = 1, int PageSize = 10, string Sort = "name", bool Descending = false);
public sealed record GetContactById(Guid Id);
public sealed record GetContactHistory(Guid Id);
public sealed record CreateContact(ContactInput Input);
public sealed record UpdateContact(Guid Id, ContactInput Input);
public sealed record DeleteContact(Guid Id);

public interface ICommandHandler<in TCommand, TResult>
{
    Task<TResult> Handle(TCommand command, CancellationToken cancellationToken);
}
public interface IQueryHandler<in TQuery, TResult>
{
    Task<TResult> Handle(TQuery query, CancellationToken cancellationToken);
}
public interface ICurrentUser { string Id { get; } }
public interface IContactRepository
{
    Task<Contact?> Find(Guid id, string ownerId, CancellationToken ct);
    Task<bool> EmailExists(string email, string ownerId, Guid? exceptId, CancellationToken ct);
    Task<Page<ContactDto>> Search(string ownerId, SearchContacts query, CancellationToken ct);
    Task<IReadOnlyList<AuditDto>> History(Guid id, string ownerId, CancellationToken ct);
    void Add(Contact contact);
    void Remove(Contact contact);
    void Enqueue(ContactChanged message);
    Task Save(CancellationToken ct);
}
public sealed class NotFoundException() : Exception("Contato não encontrado.");
public sealed class ConflictException() : Exception("Já existe um contato com este e-mail.");

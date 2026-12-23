using Agenda.Domain;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Agenda.Application;

public sealed class CreateContactHandler(IContactRepository repository, ICurrentUser user, IValidator<ContactInput> validator, TimeProvider clock)
    : ICommandHandler<CreateContact, ContactDto>
{
    public async Task<ContactDto> Handle(CreateContact command, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(command.Input, ct);
        var input = command.Input;
        if (await repository.EmailExists(input.Email.Trim().ToLowerInvariant(), user.Id, null, ct)) throw new ConflictException();
        var contact = Contact.Create(user.Id, input.Name, input.Email, input.Phone, clock.GetUtcNow());
        repository.Add(contact);
        repository.Enqueue(new(Guid.NewGuid(), contact.Id, user.Id, "created", contact.UpdatedAt));
        await repository.Save(ct);
        return ContactDto.From(contact);
    }
}

public sealed class UpdateContactHandler(IContactRepository repository, ICurrentUser user, IValidator<ContactInput> validator, TimeProvider clock)
    : ICommandHandler<UpdateContact, ContactDto>
{
    public async Task<ContactDto> Handle(UpdateContact command, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(command.Input, ct);
        var contact = await repository.Find(command.Id, user.Id, ct) ?? throw new NotFoundException();
        var input = command.Input;
        if (await repository.EmailExists(input.Email.Trim().ToLowerInvariant(), user.Id, command.Id, ct)) throw new ConflictException();
        contact.Update(input.Name, input.Email, input.Phone, clock.GetUtcNow());
        repository.Enqueue(new(Guid.NewGuid(), contact.Id, user.Id, "updated", contact.UpdatedAt));
        await repository.Save(ct);
        return ContactDto.From(contact);
    }
}

public sealed class DeleteContactHandler(IContactRepository repository, ICurrentUser user, TimeProvider clock) : ICommandHandler<DeleteContact, bool>
{
    public async Task<bool> Handle(DeleteContact command, CancellationToken ct)
    {
        var contact = await repository.Find(command.Id, user.Id, ct) ?? throw new NotFoundException();
        repository.Remove(contact);
        repository.Enqueue(new(Guid.NewGuid(), contact.Id, user.Id, "deleted", clock.GetUtcNow()));
        await repository.Save(ct);
        return true;
    }
}

public sealed class SearchContactsHandler(IContactRepository repository, ICurrentUser user, IValidator<SearchContacts> validator)
    : IQueryHandler<SearchContacts, Page<ContactDto>>
{
    public async Task<Page<ContactDto>> Handle(SearchContacts query, CancellationToken ct)
    {
        await validator.ValidateAndThrowAsync(query, ct);
        return await repository.Search(user.Id, query, ct);
    }
}
public sealed class GetContactByIdHandler(IContactRepository repository, ICurrentUser user) : IQueryHandler<GetContactById, ContactDto>
{
    public async Task<ContactDto> Handle(GetContactById query, CancellationToken ct) =>
        ContactDto.From(await repository.Find(query.Id, user.Id, ct) ?? throw new NotFoundException());
}
public sealed class GetContactHistoryHandler(IContactRepository repository, ICurrentUser user) : IQueryHandler<GetContactHistory, IReadOnlyList<AuditDto>>
{
    // History remains available after deletion, but only to its owner.
    public Task<IReadOnlyList<AuditDto>> Handle(GetContactHistory query, CancellationToken ct) => repository.History(query.Id, user.Id, ct);
}

public static class ApplicationRegistration
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<ContactInputValidator>();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<ICommandHandler<CreateContact, ContactDto>, CreateContactHandler>();
        services.AddScoped<ICommandHandler<UpdateContact, ContactDto>, UpdateContactHandler>();
        services.AddScoped<ICommandHandler<DeleteContact, bool>, DeleteContactHandler>();
        services.AddScoped<IQueryHandler<SearchContacts, Page<ContactDto>>, SearchContactsHandler>();
        services.AddScoped<IQueryHandler<GetContactById, ContactDto>, GetContactByIdHandler>();
        services.AddScoped<IQueryHandler<GetContactHistory, IReadOnlyList<AuditDto>>, GetContactHistoryHandler>();
        return services;
    }
}

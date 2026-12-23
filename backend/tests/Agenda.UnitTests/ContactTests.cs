using Agenda.Application;
using Agenda.Domain;
using FluentValidation;
using NSubstitute;

namespace Agenda.UnitTests;

public sealed class ContactTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);
    private readonly IContactRepository repository = Substitute.For<IContactRepository>();
    private readonly ICurrentUser user = Substitute.For<ICurrentUser>();
    private readonly TimeProvider clock = Substitute.For<TimeProvider>();
    private readonly ContactInput valid = new(" Ana Silva ", " ANA@EXEMPLO.COM ", "(11) 99999-1234");

    public ContactTests() { user.Id.Returns("owner"); clock.GetUtcNow().Returns(Now); }

    [Fact]
    public void Create_normalizes_fields_and_sets_dates()
    {
        var contact = Contact.Create("owner", valid.Name, valid.Email, valid.Phone, Now);
        Assert.NotEqual(Guid.Empty, contact.Id);
        Assert.Equal("Ana Silva", contact.Name);
        Assert.Equal("ana@exemplo.com", contact.Email);
        Assert.Equal("11999991234", contact.Phone);
        Assert.Equal(Now, contact.CreatedAt);
        Assert.Equal(Now, contact.UpdatedAt);
    }

    [Fact]
    public void Update_preserves_identity_and_creation_date()
    {
        var contact = Contact.Create("owner", valid.Name, valid.Email, valid.Phone, Now);
        var id = contact.Id;
        contact.Update(" Beatriz ", " B@EXEMPLO.COM ", "(21) 3333-4444", Now.AddHours(1));
        Assert.Equal(id, contact.Id);
        Assert.Equal("owner", contact.OwnerId);
        Assert.Equal(Now, contact.CreatedAt);
        Assert.Equal(Now.AddHours(1), contact.UpdatedAt);
        Assert.Equal("Beatriz", contact.Name);
        Assert.Equal("2133334444", contact.Phone);
    }

    [Theory]
    [InlineData("A", "a@b.com", "11999991234", "Name")]
    [InlineData("  ", "a@b.com", "11999991234", "Name")]
    [InlineData("Ana", "invalido", "11999991234", "Email")]
    [InlineData("Ana", "", "11999991234", "Email")]
    [InlineData("Ana", "a@b.com", "10999991234", "Phone")]
    [InlineData("Ana", "a@b.com", "11888881234", "Phone")]
    [InlineData("Ana", "a@b.com", "1199999123", "Phone")]
    [InlineData("Ana", "a@b.com", "+55 (11) 99999-1234", "Phone")]
    [InlineData("Ana", "a@b.com", "abc11999991234", "Phone")]
    [InlineData("Ana", "a@b.com", "", "Phone")]
    public void Invalid_input_identifies_the_field(string name, string email, string phone, string field)
    {
        var result = new ContactInputValidator().Validate(new ContactInput(name, email, phone));
        Assert.Contains(result.Errors, x => x.PropertyName == field);
    }

    [Theory]
    [InlineData("(11) 99999-1234")]
    [InlineData("(21) 3333-4444")]
    [InlineData("47912345678")]
    public void Valid_phone_is_accepted(string phone) => Assert.True(new ContactInputValidator().Validate(valid with { Phone = phone }).IsValid);

    [Fact]
    public void Oversized_fields_are_rejected()
    {
        var result = new ContactInputValidator().Validate(valid with { Name = new string('a', 101), Email = new string('a', 250) + "@a.com" });
        Assert.Contains(result.Errors, e => e.PropertyName == "Name");
        Assert.Contains(result.Errors, e => e.PropertyName == "Email");
    }

    [Fact]
    public async Task Create_saves_contact_and_event_together()
    {
        var handler = new CreateContactHandler(repository, user, new ContactInputValidator(), clock);
        var result = await handler.Handle(new(valid), default);
        repository.Received(1).Add(Arg.Is<Contact>(x => x.Id == result.Id && x.OwnerId == "owner"));
        repository.Received(1).Enqueue(Arg.Is<ContactChanged>(x => x.ContactId == result.Id && x.Action == "created" && x.OccurredAt == Now));
        await repository.Received(1).Save(default);
    }

    [Fact]
    public async Task Duplicate_email_does_not_save_or_enqueue()
    {
        repository.EmailExists("ana@exemplo.com", "owner", null, default).Returns(true);
        var handler = new CreateContactHandler(repository, user, new ContactInputValidator(), clock);
        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(new(valid), default));
        repository.DidNotReceive().Add(Arg.Any<Contact>());
        repository.DidNotReceive().Enqueue(Arg.Any<ContactChanged>());
        await repository.DidNotReceive().Save(default);
    }

    [Fact]
    public async Task Invalid_input_never_reaches_repository()
    {
        var handler = new CreateContactHandler(repository, user, new ContactInputValidator(), clock);
        await Assert.ThrowsAsync<ValidationException>(() => handler.Handle(new(valid with { Name = "" }), default));
        await repository.DidNotReceive().Save(default);
    }

    [Fact]
    public async Task Update_checks_owner_and_excludes_current_id_from_duplicate_check()
    {
        var contact = Contact.Create("owner", "Antes", "old@a.com", "11999991234", Now.AddDays(-1));
        repository.Find(contact.Id, "owner", default).Returns(contact);
        var handler = new UpdateContactHandler(repository, user, new ContactInputValidator(), clock);
        var result = await handler.Handle(new(contact.Id, valid), default);
        Assert.Equal("Ana Silva", result.Name);
        await repository.Received().EmailExists("ana@exemplo.com", "owner", contact.Id, default);
        repository.Received().Enqueue(Arg.Is<ContactChanged>(x => x.Action == "updated"));
        await repository.Received().Save(default);
    }

    [Fact]
    public async Task Update_duplicate_does_not_change_contact()
    {
        var contact = Contact.Create("owner", "Antes", "old@a.com", "11999991234", Now);
        repository.Find(contact.Id, "owner", default).Returns(contact);
        repository.EmailExists(Arg.Any<string>(), "owner", contact.Id, default).Returns(true);
        var handler = new UpdateContactHandler(repository, user, new ContactInputValidator(), clock);
        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(new(contact.Id, valid), default));
        Assert.Equal("Antes", contact.Name);
        await repository.DidNotReceive().Save(default);
    }

    [Fact]
    public async Task Missing_contact_returns_not_found_for_update_delete_and_get()
    {
        var id = Guid.NewGuid();
        await Assert.ThrowsAsync<NotFoundException>(() => new UpdateContactHandler(repository, user, new ContactInputValidator(), clock).Handle(new(id, valid), default));
        await Assert.ThrowsAsync<NotFoundException>(() => new DeleteContactHandler(repository, user, clock).Handle(new(id), default));
        await Assert.ThrowsAsync<NotFoundException>(() => new GetContactByIdHandler(repository, user).Handle(new(id), default));
        await repository.DidNotReceive().Save(default);
    }

    [Fact]
    public async Task Delete_removes_contact_and_enqueues_event()
    {
        var contact = Contact.Create("owner", valid.Name, valid.Email, valid.Phone, Now);
        repository.Find(contact.Id, "owner", default).Returns(contact);
        Assert.True(await new DeleteContactHandler(repository, user, clock).Handle(new(contact.Id), default));
        repository.Received().Remove(contact);
        repository.Received().Enqueue(Arg.Is<ContactChanged>(x => x.Action == "deleted" && x.ContactId == contact.Id));
        await repository.Received().Save(default);
    }

    [Theory]
    [InlineData(0, 10, "name")]
    [InlineData(1, 101, "name")]
    [InlineData(1, 0, "name")]
    [InlineData(1, 10, "invalid")]
    public async Task Search_rejects_invalid_pagination_and_sort(int page, int size, string sort)
    {
        var handler = new SearchContactsHandler(repository, user, new SearchContactsValidator());
        await Assert.ThrowsAsync<ValidationException>(() => handler.Handle(new(null, page, size, sort), default));
    }

    [Fact]
    public async Task Queries_always_pass_current_owner()
    {
        var query = new SearchContacts("Ana");
        repository.Search("owner", query, default).Returns(new Page<ContactDto>([], 0, 1, 10));
        var result = await new SearchContactsHandler(repository, user, new SearchContactsValidator()).Handle(query, default);
        Assert.Empty(result.Items);
        await repository.Received().Search("owner", query, default);
        var id = Guid.NewGuid();
        repository.History(id, "owner", default).Returns(Array.Empty<AuditDto>());
        await new GetContactHistoryHandler(repository, user).Handle(new(id), default);
        await repository.Received().History(id, "owner", default);
    }
}

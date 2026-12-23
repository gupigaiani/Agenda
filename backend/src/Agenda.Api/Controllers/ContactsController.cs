using Agenda.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Agenda.Api.Controllers;

[ApiController, Route("api/contacts"), Authorize, Produces("application/json")]
[ProducesResponseType(401)]
public sealed class ContactsController : ControllerBase
{
    [HttpGet, ProducesResponseType<Page<ContactDto>>(200)]
    public Task<Page<ContactDto>> Search([FromQuery] SearchContacts query,
        [FromServices] IQueryHandler<SearchContacts, Page<ContactDto>> handler, CancellationToken ct) => handler.Handle(query, ct);

    [HttpGet("{id:guid}"), ProducesResponseType<ContactDto>(200), ProducesResponseType(404)]
    public Task<ContactDto> Get(Guid id, [FromServices] IQueryHandler<GetContactById, ContactDto> handler, CancellationToken ct) => handler.Handle(new(id), ct);

    [HttpPost, ProducesResponseType<ContactDto>(201), ProducesResponseType<ValidationProblemDetails>(400), ProducesResponseType(409)]
    public async Task<IActionResult> Create(ContactInput input, [FromServices] ICommandHandler<CreateContact, ContactDto> handler, CancellationToken ct)
    {
        var contact = await handler.Handle(new(input), ct);
        return CreatedAtAction(nameof(Get), new { id = contact.Id }, contact);
    }

    [HttpPut("{id:guid}"), ProducesResponseType<ContactDto>(200), ProducesResponseType<ValidationProblemDetails>(400), ProducesResponseType(404), ProducesResponseType(409)]
    public Task<ContactDto> Update(Guid id, ContactInput input, [FromServices] ICommandHandler<UpdateContact, ContactDto> handler, CancellationToken ct) => handler.Handle(new(id, input), ct);

    [HttpDelete("{id:guid}"), ProducesResponseType(204), ProducesResponseType(404)]
    public async Task<IActionResult> Delete(Guid id, [FromServices] ICommandHandler<DeleteContact, bool> handler, CancellationToken ct)
    {
        await handler.Handle(new(id), ct);
        return NoContent();
    }

    [HttpGet("{id:guid}/history"), ProducesResponseType<IReadOnlyList<AuditDto>>(200)]
    public Task<IReadOnlyList<AuditDto>> History(Guid id,
        [FromServices] IQueryHandler<GetContactHistory, IReadOnlyList<AuditDto>> handler, CancellationToken ct) => handler.Handle(new(id), ct);
}

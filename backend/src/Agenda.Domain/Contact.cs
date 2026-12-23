namespace Agenda.Domain;

public sealed class Contact
{
    public Guid Id { get; private set; }
    public string OwnerId { get; private set; } = "";
    public string Name { get; private set; } = "";
    public string Email { get; private set; } = "";
    public string Phone { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private Contact() { }

    public static Contact Create(string ownerId, string name, string email, string phone, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ownerId);
        now = ToDatabasePrecision(now);
        var contact = new Contact { Id = Guid.NewGuid(), OwnerId = ownerId, CreatedAt = now };
        contact.Update(name, email, phone, now);
        return contact;
    }

    public void Update(string name, string email, string phone, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(phone);
        Name = name.Trim();
        Email = email.Trim().ToLowerInvariant();
        Phone = NormalizePhone(phone);
        UpdatedAt = ToDatabasePrecision(now);
    }

    public static string NormalizePhone(string phone) => new(phone.Where(char.IsAsciiDigit).ToArray());

    // PostgreSQL timestamps retain microseconds; keep POST and subsequent GET consistent.
    private static DateTimeOffset ToDatabasePrecision(DateTimeOffset value) =>
        new(value.UtcTicks - value.UtcTicks % TimeSpan.TicksPerMicrosecond, TimeSpan.Zero);
}

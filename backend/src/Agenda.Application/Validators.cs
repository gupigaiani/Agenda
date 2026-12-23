using Agenda.Domain;
using FluentValidation;

namespace Agenda.Application;

public sealed class ContactInputValidator : AbstractValidator<ContactInput>
{
    private static readonly HashSet<string> ValidAreaCodes = [
        "11", "12", "13", "14", "15", "16", "17", "18", "19", "21", "22", "24", "27", "28",
        "31", "32", "33", "34", "35", "37", "38", "41", "42", "43", "44", "45", "46", "47", "48", "49",
        "51", "53", "54", "55", "61", "62", "63", "64", "65", "66", "67", "68", "69", "71", "73", "74", "75", "77", "79",
        "81", "82", "83", "84", "85", "86", "87", "88", "89", "91", "92", "93", "94", "95", "96", "97", "98", "99"];

    public ContactInputValidator()
    {
        RuleFor(x => x.Name).Must(x => x is not null && x.Trim().Length is >= 2 and <= 100)
            .WithMessage("Informe um nome com 2 a 100 caracteres.");
        RuleFor(x => x.Email).Cascade(CascadeMode.Stop).NotEmpty().WithMessage("Informe o e-mail.")
            .Must(x => x.Trim().Length <= 254).WithMessage("O e-mail deve ter até 254 caracteres.")
            .Must(x => !x.Trim().Any(char.IsWhiteSpace) && new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(x.Trim()))
            .WithMessage("Informe um e-mail válido.");
        RuleFor(x => x.Phone).Must(IsValidPhone).WithMessage("Informe um telefone brasileiro válido com DDD, sem o código +55.");
    }

    private static bool IsValidPhone(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Any(c => !char.IsAsciiDigit(c) && !" ()-.".Contains(c))) return false;
        var digits = Contact.NormalizePhone(value);
        return digits.Length is 10 or 11 && ValidAreaCodes.Contains(digits[..2]) &&
            (digits.Length == 11 ? digits[2] == '9' : digits[2] is >= '2' and <= '5');
    }
}

public sealed class SearchContactsValidator : AbstractValidator<SearchContacts>
{
    public SearchContactsValidator()
    {
        RuleFor(x => x.Page).GreaterThan(0);
        RuleFor(x => x.Page).Must((query, page) => ((long)page - 1) * query.PageSize <= int.MaxValue).WithMessage("Página fora do limite permitido.");
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.Search).MaximumLength(100);
        RuleFor(x => x.Sort).Must(x => x is "name" or "email" or "createdAt").WithMessage("Ordenação inválida.");
    }
}

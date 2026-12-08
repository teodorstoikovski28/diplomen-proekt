using System.ComponentModel.DataAnnotations;

namespace MaystorHub.Web.Models;

public sealed record OfferOpportunity(
    int Id,
    string Title,
    string Description,
    string City,
    string Category,
    bool HasOffer);

public sealed record CreateOfferPage(OfferOpportunity Request, CreateOfferInput Input);

public sealed class CreateOfferInput : IValidatableObject
{
    [Display(Name = "Предложена цена (лв.)")]
    [Required(ErrorMessage = "Въведи предложената цена.")]
    [Range(typeof(decimal), "0.01", "1000000", ParseLimitsInInvariantCulture = true,
        ErrorMessage = "Цената трябва да е между 0,01 и 1 000 000 лв.")]
    public decimal? ProposedPrice { get; set; }

    [Display(Name = "Срок за изпълнение (дни)")]
    [Required(ErrorMessage = "Въведи срок в дни.")]
    [Range(1, 365, ErrorMessage = "Срокът трябва да е между 1 и 365 дни.")]
    public int? EstimatedDays { get; set; }

    [Display(Name = "Съобщение до клиента")]
    [Required(ErrorMessage = "Опиши какво включва офертата.")]
    [StringLength(1000, MinimumLength = 10, ErrorMessage = "Съобщението трябва да е между 10 и 1000 знака.")]
    public string Message { get; set; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (ProposedPrice is decimal price && decimal.Round(price, 2) != price)
        {
            yield return new ValidationResult("Въведи цена с най-много два знака след десетичния разделител.",
                [nameof(ProposedPrice)]);
        }

        if (Message.Trim().Length < 10)
        {
            yield return new ValidationResult("Съобщението трябва да съдържа поне 10 знака след премахване на крайните интервали.",
                [nameof(Message)]);
        }
    }
}

using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace MaystorHub.Web.Models;

public class CreateServiceRequestInput : IValidatableObject
{
    [Display(Name = "Категория")]
    [Required(ErrorMessage = "Избери категория.")]
    public int? ServiceCategoryId { get; set; }

    [Display(Name = "Заглавие")]
    [Required(ErrorMessage = "Въведи заглавие.")]
    [StringLength(120, ErrorMessage = "Заглавието може да е до 120 знака.")]
    public string Title { get; set; } = string.Empty;

    [Display(Name = "Описание")]
    [Required(ErrorMessage = "Опиши каква работа е нужна.")]
    [StringLength(3000, MinimumLength = 20, ErrorMessage = "Описанието трябва да е между 20 и 3000 знака.")]
    public string Description { get; set; } = string.Empty;

    [Display(Name = "Град")]
    [Required(ErrorMessage = "Въведи град.")]
    [StringLength(80, ErrorMessage = "Името на града може да е до 80 знака.")]
    public string City { get; set; } = string.Empty;

    [BindNever]
    public IReadOnlyList<SelectListItem> Categories { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Description.Trim().Length < 20)
        {
            yield return new ValidationResult(
                "Описанието трябва да съдържа поне 20 знака без интервалите в началото и края.",
                [nameof(Description)]);
        }
    }
}

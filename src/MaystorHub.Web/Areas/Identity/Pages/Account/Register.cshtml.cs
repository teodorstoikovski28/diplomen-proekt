using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;

namespace MaystorHub.Web.Areas.Identity.Pages.Account;

[AllowAnonymous]
public sealed class RegisterModel(
    UserManager<IdentityUser> userManager,
    SignInManager<IdentityUser> signInManager,
    IEmailSender<IdentityUser> emailSender) : PageModel
{
    [BindProperty]
    public RegistrationInput Input { get; set; } = new();

    public string ReturnUrl { get; private set; } = "/";

    public void OnGet(string? returnUrl)
    {
        SetReturnUrl(returnUrl);
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl)
    {
        SetReturnUrl(returnUrl);
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var account = new IdentityUser { Email = Input.Email, UserName = Input.Email };
        var created = await userManager.CreateAsync(account, Input.Password);
        if (!created.Succeeded)
        {
            foreach (var error in created.Errors)
            {
                var (field, message) = DescribeRegistrationError(error);
                ModelState.AddModelError(field, message);
            }

            return Page();
        }

        await SendConfirmationLinkAsync(account);
        if (userManager.Options.SignIn.RequireConfirmedAccount)
        {
            return RedirectToPage("./RegisterConfirmation", new { email = account.Email, returnUrl = ReturnUrl });
        }

        await signInManager.SignInAsync(account, isPersistent: false);
        return LocalRedirect(ReturnUrl);
    }

    private void SetReturnUrl(string? returnUrl)
    {
        ReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl! : Url.Content("~/");
    }

    private async Task SendConfirmationLinkAsync(IdentityUser account)
    {
        var token = await userManager.GenerateEmailConfirmationTokenAsync(account);
        var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var confirmationUrl = Url.Page("/Account/ConfirmEmail", null,
            new { area = "Identity", userId = account.Id, code, returnUrl = ReturnUrl }, Request.Scheme);

        if (confirmationUrl is not null)
        {
            await emailSender.SendConfirmationLinkAsync(account, Input.Email,
                HtmlEncoder.Default.Encode(confirmationUrl));
        }
    }

    private (string Field, string Message) DescribeRegistrationError(IdentityError error) => error.Code switch
    {
        nameof(IdentityErrorDescriber.DuplicateUserName) or nameof(IdentityErrorDescriber.DuplicateEmail)
            => ("Input.Email", "Вече има профил с този имейл."),
        nameof(IdentityErrorDescriber.InvalidUserName) or nameof(IdentityErrorDescriber.InvalidEmail)
            => ("Input.Email", "Въведи валиден имейл адрес."),
        nameof(IdentityErrorDescriber.PasswordTooShort)
            => ("Input.Password", $"Паролата трябва да съдържа поне {userManager.Options.Password.RequiredLength} знака."),
        nameof(IdentityErrorDescriber.PasswordRequiresNonAlphanumeric)
            => ("Input.Password", "Добави поне един специален знак."),
        nameof(IdentityErrorDescriber.PasswordRequiresDigit)
            => ("Input.Password", "Добави поне една цифра."),
        nameof(IdentityErrorDescriber.PasswordRequiresLower)
            => ("Input.Password", "Добави поне една малка латинска буква."),
        nameof(IdentityErrorDescriber.PasswordRequiresUpper)
            => ("Input.Password", "Добави поне една главна латинска буква."),
        _ => (string.Empty, "Профилът не можа да бъде създаден. Опитай отново.")
    };

    public sealed class RegistrationInput
    {
        [Required(ErrorMessage = "Въведи имейл.")]
        [EmailAddress(ErrorMessage = "Въведи валиден имейл адрес.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Въведи парола.")]
        [StringLength(100, ErrorMessage = "Паролата може да е до 100 знака.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Повтори паролата.")]
        [Compare(nameof(Password), ErrorMessage = "Двете пароли не съвпадат.")]
        [DataType(DataType.Password)]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}

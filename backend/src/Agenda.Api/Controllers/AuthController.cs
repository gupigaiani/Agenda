using System.ComponentModel.DataAnnotations;
using Agenda.Infrastructure;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Agenda.Api.Controllers;

public sealed record Credentials([Required, EmailAddress, MaxLength(254)] string Email, [Required, MinLength(8), MaxLength(128)] string Password);
public sealed record UserDto(string Email);

[ApiController, Route("api/auth"), Produces("application/json")]
public sealed class AuthController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn) : ControllerBase
{
    [HttpGet("csrf")]
    public IActionResult Csrf([FromServices] IAntiforgery antiforgery)
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(new { token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken });
    }
    [HttpPost("register"), EnableRateLimiting("auth"), ProducesResponseType<UserDto>(201), ProducesResponseType<ValidationProblemDetails>(400)]
    public async Task<IActionResult> Register(Credentials input)
    {
        var email = input.Email.Trim().ToLowerInvariant();
        var user = new ApplicationUser { UserName = email, Email = email };
        var result = await users.CreateAsync(user, input.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError(error.Code.Contains("Password") ? "Password" : "Email", Translate(error));
            return ValidationProblem(ModelState);
        }
        await signIn.SignInAsync(user, isPersistent: false);
        return StatusCode(201, new UserDto(email));
    }
    [HttpPost("login"), EnableRateLimiting("auth"), ProducesResponseType<UserDto>(200), ProducesResponseType(401)]
    public async Task<IActionResult> Login(Credentials input)
    {
        var email = input.Email.Trim().ToLowerInvariant();
        var result = await signIn.PasswordSignInAsync(email, input.Password, false, lockoutOnFailure: true);
        if (!result.Succeeded) return Problem(statusCode: 401, title: "E-mail ou senha inválidos. Se necessário, aguarde alguns minutos e tente novamente.");
        return Ok(new UserDto(email));
    }
    [Authorize, HttpGet("me")]
    public async Task<ActionResult<UserDto>> Me()
    {
        Response.Headers.CacheControl = "no-store";
        var user = await users.GetUserAsync(User);
        return user is null ? Unauthorized() : Ok(new UserDto(user.Email!));
    }
    [Authorize, HttpPost("logout"), ProducesResponseType(204)]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return NoContent();
    }
    private static string Translate(IdentityError error) => error.Code switch
    {
        "DuplicateUserName" or "DuplicateEmail" => "Não foi possível cadastrar este e-mail.",
        "PasswordTooShort" => "A senha deve ter pelo menos 8 caracteres.",
        "PasswordRequiresDigit" => "A senha deve conter um número.",
        "PasswordRequiresLower" => "A senha deve conter uma letra minúscula.",
        "PasswordRequiresUpper" => "A senha deve conter uma letra maiúscula.",
        "PasswordRequiresNonAlphanumeric" => "A senha deve conter um símbolo.",
        _ => "Verifique os dados informados."
    };
}

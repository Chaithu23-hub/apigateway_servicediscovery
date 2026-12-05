using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using FluentValidation;
using FluentValidation.Results;
using UserService.Application;

namespace UserService.API.Controllers;

[ApiController]
[Route("api/auth")]
[AllowAnonymous]
public sealed class AuthController(
    AuthenticationService authenticationService,
    IValidator<AuthController.RegisterRequest> registerValidator,
    IValidator<AuthController.LoginRequest> loginValidator) : ControllerBase
{
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        var validation = await registerValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return BadRequest(ToValidationProblem(validation));

        try
        {
            await authenticationService.RegisterAsync(request.Email, request.Password, cancellationToken);
            return StatusCode(StatusCodes.Status201Created);
        }
        catch (ArgumentException exception)
        {
            return BadRequest(new ValidationProblemDetails(
                new Dictionary<string, string[]> { ["password"] = [exception.Message] }));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new ProblemDetails { Status = 409, Title = exception.Message });
        }
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var validation = await loginValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return BadRequest(ToValidationProblem(validation));

        var result = await authenticationService.LoginAsync(request.Email, request.Password, cancellationToken);
        return result is null ? Unauthorized() : Ok(result);
    }

    public sealed record RegisterRequest(string Email, string Password);
    public sealed record LoginRequest(string Email, string Password);

    private static ValidationProblemDetails ToValidationProblem(ValidationResult validation) =>
        new(validation.Errors
            .GroupBy(error => error.PropertyName)
            .ToDictionary(group => group.Key, group => group.Select(error => error.ErrorMessage).ToArray()));
}

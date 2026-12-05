using UserService.Domain;

namespace UserService.Application;

public interface IUserRepository
{
    Task<User?> FindByEmailAsync(string email, CancellationToken cancellationToken);
    Task AddAsync(User user, CancellationToken cancellationToken);
}

public interface IPasswordService
{
    string Hash(string password);
    bool Verify(string password, string passwordHash);
}

public interface ITokenService
{
    string CreateToken(User user);
}

public sealed record AuthResponse(string AccessToken, string TokenType, int ExpiresIn);

public sealed class AuthenticationService(
    IUserRepository users,
    IPasswordService passwords,
    ITokenService tokens)
{
    public async Task RegisterAsync(string email, string password, CancellationToken cancellationToken)
    {
        ValidatePassword(password);
        if (await users.FindByEmailAsync(email, cancellationToken) is not null)
            throw new InvalidOperationException("An account with this email already exists.");

        await users.AddAsync(new User(email, passwords.Hash(password)), cancellationToken);
    }

    public async Task<AuthResponse?> LoginAsync(string email, string password, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(email, cancellationToken);
        if (user is null || !passwords.Verify(password, user.PasswordHash))
            return null;

        return new AuthResponse(tokens.CreateToken(user), "Bearer", 3600);
    }

    private static void ValidatePassword(string password)
    {
        if (password.Length < 12)
            throw new ArgumentException("Password must contain at least 12 characters.", nameof(password));
    }
}

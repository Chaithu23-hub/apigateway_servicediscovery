namespace UserService.Domain;

public sealed class User
{
    private User() { }

    public User(string email, string passwordHash, string role = "Customer")
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > 256 || !email.Contains('@'))
            throw new ArgumentException("A valid email address is required.", nameof(email));
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException("Password hash is required.", nameof(passwordHash));

        Email = email.Trim().ToLowerInvariant();
        PasswordHash = passwordHash;
        Role = role;
    }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public string Role { get; private set; } = "Customer";
}

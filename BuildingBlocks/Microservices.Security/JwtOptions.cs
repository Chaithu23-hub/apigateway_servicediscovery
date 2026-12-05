namespace Microservices.Security;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string SigningKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = "MicroservicesDemo";
    public string Audience { get; set; } = "MicroservicesDemo";
}

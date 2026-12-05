namespace Microservices.ServiceDiscovery;

public sealed class ConsulOptions
{
    public string? Address { get; set; }
}

public sealed class ServiceRegistrationOptions
{
    public string? Name { get; set; }
    public string? Id { get; set; }
    public string? Address { get; set; }
    public int? Port { get; set; }
}

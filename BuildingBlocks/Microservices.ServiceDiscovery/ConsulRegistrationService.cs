using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Microservices.ServiceDiscovery;

public sealed class ConsulRegistrationService(
    IHttpClientFactory httpClientFactory,
    IOptions<ConsulOptions> consulOptions,
    IOptions<ServiceRegistrationOptions> serviceOptions,
    ILogger<ConsulRegistrationService> logger) : IHostedService
{
    private string? _consulAddress;
    private string? _serviceId;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _consulAddress = consulOptions.Value.Address;
        if (string.IsNullOrWhiteSpace(_consulAddress))
        {
            return;
        }

        var service = serviceOptions.Value;
        var serviceName = service.Name
            ?? throw new InvalidOperationException("Service:Name is required when Consul is enabled.");
        _serviceId = service.Id
            ?? $"{serviceName}-{Guid.NewGuid():N}";
        var address = service.Address
            ?? throw new InvalidOperationException("Service:Address is required when Consul is enabled.");
        var port = service.Port
            ?? throw new InvalidOperationException("Service:Port is required when Consul is enabled.");

        var registration = new
        {
            ID = _serviceId,
            Name = serviceName,
            Address = address,
            Port = port,
            Check = new
            {
                HTTP = $"http://{address}:{port}/health",
                Interval = "10s",
                Timeout = "3s",
                DeregisterCriticalServiceAfter = "1m"
            }
        };

        var client = httpClientFactory.CreateClient(nameof(ConsulRegistrationService));
        client.BaseAddress = new Uri(_consulAddress);
        using var response = await client.PutAsJsonAsync(
            "/v1/agent/service/register", registration, cancellationToken);
        response.EnsureSuccessStatusCode();
        logger.LogInformation("Registered {ServiceName} instance {ServiceId} with Consul", serviceName, _serviceId);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_consulAddress is null || _serviceId is null)
        {
            return;
        }

        var client = httpClientFactory.CreateClient(nameof(ConsulRegistrationService));
        client.BaseAddress = new Uri(_consulAddress);
        using var response = await client.PutAsync(
            $"/v1/agent/service/deregister/{Uri.EscapeDataString(_serviceId)}",
            content: null,
            cancellationToken);
        response.EnsureSuccessStatusCode();
        logger.LogInformation("Deregistered {ServiceId} from Consul", _serviceId);
    }
}

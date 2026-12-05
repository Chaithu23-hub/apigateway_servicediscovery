using Microsoft.EntityFrameworkCore;
using FluentValidation;
using Microservices.ServiceDiscovery;
using Microservices.Security;
using OrderService.Application;
using OrderService.Infrastructure;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((_, logger) => logger.WriteTo.Console());
builder.Services.AddControllers();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddJwtAuthentication(builder.Configuration);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default must be configured.");
builder.Services.AddDbContext<OrderDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<OrderService.Application.OrderService>();
var productServiceAddress = builder.Configuration["ProductService:BaseAddress"]
    ?? throw new InvalidOperationException("ProductService:BaseAddress must be configured.");
builder.Services.AddHttpClient<IProductCatalog, ProductCatalogClient>(client =>
{
    client.BaseAddress = new Uri(productServiceAddress);
    client.Timeout = TimeSpan.FromSeconds(3);
});
builder.Services.AddOptions<ConsulOptions>().BindConfiguration("Consul");
builder.Services.AddOptions<ServiceRegistrationOptions>().BindConfiguration("Service");
builder.Services.AddHttpClient(nameof(ConsulRegistrationService), client => client.Timeout = TimeSpan.FromSeconds(5));
builder.Services.AddHostedService<ConsulRegistrationService>();
builder.Services.AddAuthorization();
builder.Services.AddProblemDetails();

var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<OrderDbContext>();
    await dbContext.Database.EnsureCreatedAsync();
}

app.UseSerilogRequestLogging();
app.UseExceptionHandler();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/health", () => Results.Ok(new { status = "healthy" })).AllowAnonymous();
app.MapControllers();
app.Run();

public partial class Program { }

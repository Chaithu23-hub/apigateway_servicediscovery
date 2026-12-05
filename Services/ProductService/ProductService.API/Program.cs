using Microsoft.EntityFrameworkCore;
using FluentValidation;
using Microservices.ServiceDiscovery;
using Microservices.Security;
using ProductService.Application;
using ProductService.Infrastructure;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((_, logger) => logger.WriteTo.Console());

builder.Services.AddControllers();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header
    });
});
builder.Services.AddJwtAuthentication(builder.Configuration);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default must be configured.");
builder.Services.AddDbContext<ProductDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<ProductService.Application.ProductService>();
builder.Services.AddOptions<ConsulOptions>().BindConfiguration("Consul");
builder.Services.AddOptions<ServiceRegistrationOptions>().BindConfiguration("Service");
builder.Services.AddHttpClient(nameof(ConsulRegistrationService), client => client.Timeout = TimeSpan.FromSeconds(5));
builder.Services.AddHostedService<ConsulRegistrationService>();
builder.Services.AddAuthorization();
builder.Services.AddProblemDetails();

var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<ProductDbContext>();
    await dbContext.Database.EnsureCreatedAsync();
}

app.UseSerilogRequestLogging();
var instanceId = builder.Configuration["Service:Id"] ?? Environment.MachineName;
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Service-Instance"] = instanceId;
    await next();
});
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

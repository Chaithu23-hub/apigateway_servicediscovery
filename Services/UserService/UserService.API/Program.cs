using Microsoft.EntityFrameworkCore;
using FluentValidation;
using Microservices.ServiceDiscovery;
using Microservices.Security;
using Serilog;
using UserService.Application;
using UserService.API;
using UserService.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((_, logger) => logger.WriteTo.Console());
builder.Services.AddControllers();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddJwtAuthentication(builder.Configuration);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default must be configured.");
builder.Services.AddDbContext<UserDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IPasswordService, Pbkdf2PasswordService>();
builder.Services.AddScoped<ITokenService, JwtTokenService>();
builder.Services.AddScoped<AuthenticationService>();
builder.Services.AddOptions<ConsulOptions>().BindConfiguration("Consul");
builder.Services.AddOptions<ServiceRegistrationOptions>().BindConfiguration("Service");
builder.Services.AddHttpClient(nameof(ConsulRegistrationService), client => client.Timeout = TimeSpan.FromSeconds(5));
builder.Services.AddHostedService<ConsulRegistrationService>();
builder.Services.AddAuthorization();
builder.Services.AddProblemDetails();

var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<UserDbContext>();
    await dbContext.Database.EnsureCreatedAsync();

    var adminEmail = builder.Configuration["BootstrapAdmin:Email"];
    var adminPassword = builder.Configuration["BootstrapAdmin:Password"];
    if (string.IsNullOrWhiteSpace(adminEmail) != string.IsNullOrWhiteSpace(adminPassword))
        throw new InvalidOperationException("BootstrapAdmin email and password must be configured together.");
    if (!string.IsNullOrWhiteSpace(adminPassword) && adminPassword.Length < 12)
        throw new InvalidOperationException("BootstrapAdmin password must contain at least 12 characters.");
    if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword)
        && !await dbContext.Users.AnyAsync(user => user.Email == adminEmail.Trim().ToLowerInvariant()))
    {
        var passwordService = scope.ServiceProvider.GetRequiredService<IPasswordService>();
        dbContext.Users.Add(new UserService.Domain.User(
            adminEmail, passwordService.Hash(adminPassword), "Admin"));
        await dbContext.SaveChangesAsync();
    }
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

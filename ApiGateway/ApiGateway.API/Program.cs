using Microservices.Security;
using Ocelot.DependencyInjection;
using Ocelot.Middleware;
using Ocelot.Provider.Consul;
using Serilog;
using ApiGateway.API;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("ocelot.json", optional: false, reloadOnChange: true);
builder.Host.UseSerilog((_, logger) => logger.WriteTo.Console());

builder.Services.AddJwtAuthentication(builder.Configuration, "Bearer");
builder.Services.AddAuthorization();
builder.Services.AddOcelot(builder.Configuration).AddConsul<DockerConsulServiceBuilder>();

var app = builder.Build();
app.UseSerilogRequestLogging();
app.UseAuthentication();
app.UseAuthorization();
app.Use(async (context, next) =>
{
    if (context.Request.Path == "/health")
    {
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync("{\"status\":\"healthy\"}");
        return;
    }

    await next();
});
await app.UseOcelot();
await app.RunAsync();

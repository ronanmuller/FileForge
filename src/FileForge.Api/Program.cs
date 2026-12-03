using FileForge.Api.Endpoints;
using FileForge.Api.Security;
using FileForge.Application;
using FileForge.Application.Abstractions.Seguranca;
using FileForge.Infrastructure;
using FileForge.Infrastructure.Persistence;
using FileForge.Observability;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// 1. Observabilidade (Traces, Metrics, Logs via OTLP + Health Checks)
builder.AddFileForgeObservability("fileforge-api");

// 2. Contexto HTTP e identidade do usuário atual
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IUsuarioAtual, HttpContextUsuarioAtual>();

// 3. Camadas Application e Infrastructure
var connectionString = builder.Configuration.GetConnectionString("fileforge")
    ?? throw new InvalidOperationException("Connection string 'fileforge' não encontrada.");

builder.Services
    .AddApplication()
    .AddInfrastructure(connectionString);

builder.Services.AddOpenApi();

var app = builder.Build();

// 4. Aplica migrations automaticamente em desenvolvimento (subida via Aspire)
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<FileForgeDbContext>();
    await db.Database.MigrateAsync();
    await DatabaseSeeder.SeedAsync(db, scope.ServiceProvider.GetRequiredService<ILogger<Program>>(), quantidadeDeTransacoes: 200_000);

    app.MapOpenApi();
    app.MapScalarApiReference();
    app.MapGet("/", () => Results.Redirect("/scalar/v1")).ExcludeFromDescription();
}

// 5. Endpoints de saúde e negócio
app.MapHealthChecks("/health");
app.MapHealthChecks("/alive", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("live")
});

app.MapSolicitacoesEndpoints();

app.Run();

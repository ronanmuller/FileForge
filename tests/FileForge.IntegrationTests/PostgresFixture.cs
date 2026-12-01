using FileForge.Application;
using FileForge.Application.Abstractions.Seguranca;
using FileForge.Domain.ValueObjects;
using FileForge.Infrastructure;
using FileForge.Infrastructure.Persistence;
using FileForge.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Testcontainers.PostgreSql;

namespace FileForge.IntegrationTests;

/// <summary>
/// Base dos testes de integração contra PostgreSQL. Sobe um container <c>postgres:17</c> efêmero via Testcontainers,
/// independente do AppHost, para funcionar igual na máquina local e na pipeline. Cada classe usa um banco próprio,
/// informado pelo construtor, para que um <c>EnsureDeleted</c> nunca apague o banco de outra classe em paralelo.
/// </summary>
public abstract class PostgresFixture(string nomeDoBanco) : IAsyncLifetime
{
    private static readonly PostgreSqlContainer Container = new PostgreSqlBuilder("postgres:17")
        .WithDatabase("fileforge")
        .WithUsername("fileforge")
        .Build();

    private static readonly SemaphoreSlim Inicializacao = new(1, 1);
    private static bool _iniciado;

    protected ServiceProvider Provider { get; private set; } = null!;
    protected RelogioTeste Relogio { get; } = new();
    protected string ConexaoAtual => ConexaoDeTeste(nomeDoBanco);

    public async Task InitializeAsync()
    {
        await GarantirContainerAsync();
        var conexao = ConexaoAtual;
        Provider = new ServiceCollection()
            .AddInfrastructure(conexao)
            .AddApplication()
            .AddLogging()
            .AddSingleton<IDateTimeProvider>(Relogio)
            .AddSingleton<IUsuarioAtual>(new UsuarioDeTeste())
            .BuildServiceProvider();

        var db = Provider.GetRequiredService<FileForgeDbContext>();
        await db.Database.EnsureDeletedAsync();
        await db.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        var db = Provider.GetRequiredService<FileForgeDbContext>();
        await db.Database.EnsureDeletedAsync();
        await Provider.DisposeAsync();
    }

    protected AsyncServiceScope Escopo() => Provider.CreateAsyncScope();

    protected async Task Salvar(Action<FileForgeDbContext> adicionar)
    {
        await using var escopo = Escopo();
        var db = escopo.ServiceProvider.GetRequiredService<FileForgeDbContext>();
        adicionar(db);
        await db.SaveChangesAsync();
    }

    private static async Task GarantirContainerAsync()
    {
        await Inicializacao.WaitAsync();
        try
        {
            if (_iniciado)
                return;

            await Container.StartAsync();
            _iniciado = true;
        }
        finally
        {
            Inicializacao.Release();
        }
    }

    private static string ConexaoDeTeste(string nomeDoBanco)
    {
        var builder = new Npgsql.NpgsqlConnectionStringBuilder(Container.GetConnectionString())
        {
            Database = nomeDoBanco
        };
        return builder.ConnectionString;
    }
}

public sealed class RelogioTeste : IDateTimeProvider
{
    public DateTime UtcNow => new(2025, 1, 15, 12, 0, 0, DateTimeKind.Utc);
    public DateOnly Hoje => DateOnly.FromDateTime(UtcNow);
}

/// <summary>Usuário autenticado com todas as permissões, para o pipeline não bloquear os testes de fluxo.</summary>
public sealed class UsuarioDeTeste : IUsuarioAtual
{
    public bool Autenticado => true;
    public string Id => "teste";
    public ClienteId? ClienteId => null;
    public bool PossuiPermissao(string permissao) => true;
}

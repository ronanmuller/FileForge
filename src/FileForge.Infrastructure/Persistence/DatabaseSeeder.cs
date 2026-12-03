using FileForge.Domain.Models;
using FileForge.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FileForge.Infrastructure.Persistence;

public static class DatabaseSeeder
{
    private const int _tamanhoDoLote = 5_000;

    private static readonly Action<ILogger, Guid, Guid, int, Exception?> _massaCriada =
        LoggerMessage.Define<Guid, Guid, int>(
            LogLevel.Information,
            new EventId(1, nameof(SeedAsync)),
            "Massa de teste criada. ClienteId: {ClienteId}, ContaId: {ContaId}, Transacoes: {Quantidade}");

    public static async Task SeedAsync(FileForgeDbContext db, ILogger logger, int quantidadeDeTransacoes, CancellationToken ct = default)
    {
        if (await db.Clientes.AnyAsync(ct))
            return;

        var cliente = Cliente.Criar("Cliente de Teste", Documento.Criar("52998224725").Value).Value;
        var conta = cliente.AdicionarConta("0001", "123456").Value;
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync(ct);

        var contaId = conta.Id;
        var geradas = 0;
        var random = new Random(42);
        var dataInicial = new DateOnly(2025, 1, 1);

        db.ChangeTracker.AutoDetectChangesEnabled = false;
        try
        {
            while (geradas < quantidadeDeTransacoes)
            {
                var lote = Math.Min(_tamanhoDoLote, quantidadeDeTransacoes - geradas);
                var transacoes = new List<Transacao>(lote);

                for (var i = 0; i < lote; i++)
                {
                    var tipo = random.Next(2) == 0 ? TipoTransacao.Credito : TipoTransacao.Debito;
                    var valor = Dinheiro.Criar(random.Next(1, 100_000) / 100m).Value;
                    var data = dataInicial.AddDays(random.Next(0, 365));

                    transacoes.Add(Transacao.Registrar(contaId, data, valor, tipo, $"Transação gerada {geradas + i + 1}").Value);
                }

                db.Transacoes.AddRange(transacoes);
                await db.SaveChangesAsync(ct);
                db.ChangeTracker.Clear();
                geradas += lote;
            }
        }
        finally
        {
            db.ChangeTracker.AutoDetectChangesEnabled = true;
        }

        _massaCriada(logger, cliente.Id.Value, contaId.Value, quantidadeDeTransacoes, null);
    }
}

using System.Diagnostics.Metrics;
using FileForge.Mediator.Behaviors;
using Microsoft.Extensions.DependencyInjection;

namespace FileForge.Mediator.UnitTests;

public sealed class MetricsBehaviorTests : IDisposable
{
    private readonly List<Medicao<long>> _contadores = [];
    private readonly List<Medicao<double>> _duracoes = [];
    private readonly MeterListener _listener;

    public MetricsBehaviorTests()
    {
        _listener = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == MediatorTelemetry.MeterName)
                    listener.EnableMeasurementEvents(instrument);
            }
        };

        _listener.SetMeasurementEventCallback<long>((instrument, measurement, tags, _) =>
        {
            if (instrument.Name == "mediator.requests.total")
                _contadores.Add(new Medicao<long>(measurement, ExtrairTags(tags)));
        });

        _listener.SetMeasurementEventCallback<double>((instrument, measurement, tags, _) =>
        {
            if (instrument.Name == "mediator.request.duration")
                _duracoes.Add(new Medicao<double>(measurement, ExtrairTags(tags)));
        });

        _listener.Start();
    }

    [Fact]
    public async Task Handle_ResultadoComSucesso_IncrementaContadorERegistraDuracao()
    {
        using var provider = CriarProvedor();
        var mediator = provider.GetRequiredService<IMediator>();

        var resposta = await mediator.Send(new MetricaSucessoCommand());

        Assert.True(resposta.IsSuccess);

        var contador = Assert.Single(_contadores, m => m.Tags["mediator.request.name"] as string == nameof(MetricaSucessoCommand));
        Assert.Equal(1, contador.Valor);
        Assert.Equal("success", contador.Tags["outcome"]);
        Assert.False(contador.Tags.ContainsKey("error.code"));

        var duracao = Assert.Single(_duracoes, m => m.Tags["mediator.request.name"] as string == nameof(MetricaSucessoCommand));
        Assert.True(duracao.Valor >= 0);
    }

    [Fact]
    public async Task Handle_FalhaDeNegocio_RegistraOutcomeFailureECodigoDoErro()
    {
        using var provider = CriarProvedor();
        var mediator = provider.GetRequiredService<IMediator>();

        var resposta = await mediator.Send(new MetricaFalhaCommand());

        Assert.False(resposta.IsSuccess);

        var contador = Assert.Single(_contadores, m => m.Tags["mediator.request.name"] as string == nameof(MetricaFalhaCommand));
        Assert.Equal(1, contador.Valor);
        Assert.Equal("failure", contador.Tags["outcome"]);
        Assert.Equal("SolicitacaoArquivo.JaExisteAtiva", contador.Tags["error.code"]);
    }

    [Fact]
    public async Task Handle_ExcecaoInesperada_RegistraOutcomeExceptionENomeDaExcecao()
    {
        using var provider = CriarProvedor();
        var mediator = provider.GetRequiredService<IMediator>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => mediator.Send(new MetricaExcecaoCommand()));

        var contador = Assert.Single(_contadores, m => m.Tags["mediator.request.name"] as string == nameof(MetricaExcecaoCommand));
        Assert.Equal(1, contador.Valor);
        Assert.Equal("exception", contador.Tags["outcome"]);
        Assert.Equal(nameof(InvalidOperationException), contador.Tags["error.code"]);
    }

    private static Dictionary<string, object?> ExtrairTags(ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        var dict = new Dictionary<string, object?>(tags.Length);
        foreach (var tag in tags)
            dict[tag.Key] = tag.Value;
        return dict;
    }

    private static ServiceProvider CriarProvedor() =>
        new ServiceCollection()
            .AddMediator(cfg => cfg
                .RegisterHandlersFromAssembly(typeof(MetricsBehaviorTests).Assembly)
                .AddOpenBehavior(typeof(MetricsBehavior<,>)))
            .BuildServiceProvider();

    public void Dispose() => _listener.Dispose();

    private sealed record Medicao<T>(T Valor, Dictionary<string, object?> Tags);
    private sealed record FakeError(string Code);
    private sealed record FakeResult(bool IsSuccess, FakeError Error);

    private sealed record MetricaSucessoCommand : IRequest<FakeResult>;
    private sealed record MetricaFalhaCommand : IRequest<FakeResult>;
    private sealed record MetricaExcecaoCommand : IRequest<FakeResult>;

    private sealed class MetricaSucessoHandler : IRequestHandler<MetricaSucessoCommand, FakeResult>
    {
        public Task<FakeResult> Handle(MetricaSucessoCommand request, CancellationToken cancellationToken) =>
            Task.FromResult(new FakeResult(true, new FakeError(string.Empty)));
    }

    private sealed class MetricaFalhaHandler : IRequestHandler<MetricaFalhaCommand, FakeResult>
    {
        public Task<FakeResult> Handle(MetricaFalhaCommand request, CancellationToken cancellationToken) =>
            Task.FromResult(new FakeResult(false, new FakeError("SolicitacaoArquivo.JaExisteAtiva")));
    }

    private sealed class MetricaExcecaoHandler : IRequestHandler<MetricaExcecaoCommand, FakeResult>
    {
        public Task<FakeResult> Handle(MetricaExcecaoCommand request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Falha simulada");
    }
}

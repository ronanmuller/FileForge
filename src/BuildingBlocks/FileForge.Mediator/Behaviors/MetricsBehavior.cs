using System.Diagnostics;

namespace FileForge.Mediator.Behaviors;

/// <summary>
/// Centraliza métricas de throughput, falhas de negócio e latência de todos os requests do Mediator.
/// </summary>
public sealed class MetricsBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private static readonly string RequestName = typeof(TRequest).Name;

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(next);

        var startTimestamp = Stopwatch.GetTimestamp();

        try
        {
            var response = await next().ConfigureAwait(false);
            var (isResult, isSuccess, errorCode) = ResultInspector<TResponse>.Inspect(response);

            if (isResult && !isSuccess)
                Registrar(startTimestamp, "failure", errorCode);
            else
                Registrar(startTimestamp, "success");

            return response;
        }
        catch (Exception ex)
        {
            Registrar(startTimestamp, "exception", ex.GetType().Name);
            throw;
        }
    }

    private static void Registrar(long startTimestamp, string outcome, string? errorCode = null)
    {
        var elapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;

        var tags = new TagList
        {
            { "mediator.request.name", RequestName },
            { "outcome", outcome }
        };

        if (!string.IsNullOrEmpty(errorCode))
            tags.Add("error.code", errorCode);

        MediatorTelemetry.RequestsTotal.Add(1, tags);
        MediatorTelemetry.RequestDurationMs.Record(elapsedMs, tags);
    }
}

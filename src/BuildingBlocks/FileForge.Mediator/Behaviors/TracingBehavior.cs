using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace FileForge.Mediator.Behaviors;

/// <summary>
/// Identificadores e instrumentos de telemetria nativa do <c>FileForge.Mediator</c>.
/// </summary>
public static class MediatorTelemetry
{
    public const string ActivitySourceName = "FileForge.Mediator";
    internal static readonly ActivitySource ActivitySource = new(ActivitySourceName);

    public const string MeterName = "FileForge.Mediator";
    internal static readonly Meter Meter = new(MeterName);

    internal static readonly Counter<long> RequestsTotal =
        Meter.CreateCounter<long>(
            name: "mediator.requests.total",
            unit: "{request}",
            description: "Total de requests executados pelo Mediator por desfecho.");

    internal static readonly Histogram<double> RequestDurationMs =
        Meter.CreateHistogram<double>(
            name: "mediator.request.duration",
            unit: "ms",
            description: "Duração da execução dos requests no pipeline do Mediator.");
}

/// <summary>
/// Cria um span distribuído para cada <see cref="IRequest{TResponse}"/> executado no pipeline do Mediator.
/// </summary>
public sealed class TracingBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    private static readonly string RequestName = typeof(TRequest).Name;
    private static readonly string OperationName = $"Mediator {RequestName}";

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(next);

        using var activity = MediatorTelemetry.ActivitySource.StartActivity(OperationName, ActivityKind.Internal);
        activity?.SetTag("mediator.request.name", RequestName);

        try
        {
            var response = await next().ConfigureAwait(false);

            if (activity is not null)
            {
                var (isResult, isSuccess, errorCode) = ResultInspector<TResponse>.Inspect(response);
                if (isResult)
                {
                    activity.SetTag("mediator.result.is_success", isSuccess);
                    if (!isSuccess && !string.IsNullOrEmpty(errorCode))
                        activity.SetTag("error.code", errorCode);
                }
            }

            return response;
        }
        catch (Exception ex)
        {
            if (activity is not null)
            {
                activity.SetStatus(ActivityStatusCode.Error, ex.Message);
                activity.AddException(ex);
            }

            throw;
        }
    }
}

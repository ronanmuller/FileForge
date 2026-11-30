using FileForge.Application.Solicitacoes.Criar;
using FileForge.Mediator;
using Microsoft.AspNetCore.Mvc;

namespace FileForge.Api.Endpoints;

internal static class SolicitacoesEndpoints
{
    public static IEndpointRouteBuilder MapSolicitacoesEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/solicitacoes")
            .WithTags("Solicitações");

        group.MapPost("/", async (
            [FromBody] CriarSolicitacaoRequest request,
            IMediator mediator,
            CancellationToken cancellationToken) =>
        {
            var resultado = await mediator.Send(
                new CriarSolicitacaoCommand(request.DataReferencia),
                cancellationToken);

            if (resultado.IsSuccess)
                return Results.Accepted($"/api/solicitacoes/{resultado.Value}", new { id = resultado.Value });

            return resultado.Error.Code switch
            {
                "Auth.NaoAutenticado" => Results.Unauthorized(),
                "SolicitacaoArquivo.JaExisteAtiva" => Results.Conflict(new { code = resultado.Error.Code }),
                _ => Results.BadRequest(new { code = resultado.Error.Code })
            };
        });

        return app;
    }

    internal sealed record CriarSolicitacaoRequest(DateOnly DataReferencia);
}

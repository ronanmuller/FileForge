using FileForge.Application.Abstractions.Seguranca;
using FileForge.Domain.ValueObjects;

namespace FileForge.Api.Security;

internal sealed class HttpContextUsuarioAtual(IHttpContextAccessor httpContextAccessor) : IUsuarioAtual
{
    public bool Autenticado => ObterClienteGuid().HasValue;

    public string Id => ObterClienteGuid()?.ToString() ?? string.Empty;

    public ClienteId? ClienteId =>
        ObterClienteGuid() is { } guid ? new ClienteId(guid) : null;

    public bool PossuiPermissao(string permissao)
    {
        var context = httpContextAccessor.HttpContext;
        if (context is null || !Autenticado)
            return false;

        // Em desenvolvimento via header X-Cliente-Id, libera permissões; com JWT, valida claims "permissions" / "scope".
        if (context.Request.Headers.ContainsKey("X-Cliente-Id"))
            return true;

        return context.User.HasClaim("permissions", permissao)
            || context.User.IsInRole(permissao);
    }

    private Guid? ObterClienteGuid()
    {
        var context = httpContextAccessor.HttpContext;
        if (context is null)
            return null;

        var valor = context.User.FindFirst("sub")?.Value
                    ?? context.Request.Headers["X-Cliente-Id"].FirstOrDefault();

        return Guid.TryParse(valor, out var guid) && guid != Guid.Empty
            ? guid
            : null;
    }
}


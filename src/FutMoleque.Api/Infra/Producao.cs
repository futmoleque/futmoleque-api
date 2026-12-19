using Microsoft.AspNetCore.HttpOverrides;

namespace FutMoleque.Api.Infra;

/// <summary>O que a API precisa para rodar no Render (atrás do proxy dele).</summary>
public static class Producao
{
    /// <summary>Lê o IP e o https reais do cliente nos cabeçalhos X-Forwarded-* que o proxy do Render manda.</summary>
    public static IServiceCollection AddAtrasDoProxy(this IServiceCollection services) =>
        services.Configure<ForwardedHeadersOptions>(opcoes =>
        {
            opcoes.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            // O proxy do Render não tem IP fixo; a API só é alcançada por ele.
            opcoes.KnownIPNetworks.Clear();
            opcoes.KnownProxies.Clear();
        });

    /// <summary>GET /versao: o commit em execução (o Render informa em RENDER_GIT_COMMIT), para conferir o deploy.</summary>
    public static void MapVersao(this IEndpointRouteBuilder app) =>
        app.MapGet("/versao", () => new { Commit = Environment.GetEnvironmentVariable("RENDER_GIT_COMMIT") ?? "local" })
            .ExcludeFromDescription();
}

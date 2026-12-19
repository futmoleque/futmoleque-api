using Microsoft.AspNetCore.HttpOverrides;

namespace FutMoleque.Api.Infra;

/// <summary>
/// HTTPS e cabeçalhos de segurança. Em produção a API fica atrás do proxy do serviço de hospedagem,
/// que termina o HTTPS e manda o IP e o protocolo do cliente em X-Forwarded-For e X-Forwarded-Proto.
/// </summary>
public static class SegurancaDaApi
{
    private const string Saude = "/saude";

    public static IServiceCollection AddSegurancaDaApi(this IServiceCollection services)
    {
        services.Configure<ForwardedHeadersOptions>(opcoes =>
        {
            opcoes.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            // O IP do proxy muda; com ForwardLimit = 1 vale só o último IP, o que o próprio proxy anotou.
            opcoes.KnownIPNetworks.Clear();
            opcoes.KnownProxies.Clear();
        });
        services.AddHsts(opcoes => opcoes.MaxAge = TimeSpan.FromDays(365));
        services.AddHttpsRedirection(opcoes => opcoes.HttpsPort = 443);
        return services;
    }

    /// <summary>
    /// Em produção: lê os cabeçalhos do proxy, manda HSTS e leva HTTP para HTTPS
    /// (menos /saude, que o serviço de hospedagem chama por dentro, sem HTTPS).
    /// Em todo ambiente: cabeçalhos de segurança em todas as respostas.
    /// </summary>
    public static WebApplication UseSegurancaDaApi(this WebApplication app)
    {
        var producao = app.Environment.IsProduction();
        if (producao)
        {
            app.UseForwardedHeaders();
            app.UseHsts();
            app.UseWhen(contexto => !contexto.Request.Path.StartsWithSegments(Saude), ramo => ramo.UseHttpsRedirection());
        }

        app.Use((contexto, proximo) =>
        {
            var cabecalhos = contexto.Response.Headers;
            cabecalhos.XContentTypeOptions = "nosniff";
            cabecalhos.XFrameOptions = "DENY";
            cabecalhos["Referrer-Policy"] = "no-referrer";
            // A API só devolve JSON e imagens; em produção nada dela pode virar página.
            if (producao) cabecalhos.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
            return proximo(contexto);
        });
        return app;
    }

    /// <summary>OpenAPI e Scalar só fora de produção, para não publicar o mapa da API.</summary>
    public static bool PublicaDocumentacao(this IWebHostEnvironment ambiente) => !ambiente.IsProduction();
}

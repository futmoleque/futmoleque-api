using System.Globalization;

namespace FutMoleque.Api.Funcionalidades.Contas;

/// <summary>
/// O JWT vale pouco (Jwt:MinutosDeValidade) e é renovado a cada uso: toda resposta de sucesso (2xx)
/// a um pedido com token válido leva um token novo nestes cabeçalhos. Quem fica parado além da validade entra de novo.
/// </summary>
public static class RenovacaoDoToken
{
    public const string CabecalhoDoToken = "X-Token-Renovado";
    public const string CabecalhoDaValidade = "X-Token-Expira-Em";

    public static WebApplication UseRenovacaoDoToken(this WebApplication app)
    {
        var emissor = app.Services.GetRequiredService<EmissorDeJwt>();
        app.Use((contexto, proximo) =>
        {
            if (contexto.User.Identity?.IsAuthenticated == true)
                contexto.Response.OnStarting(() => Renovar(contexto, emissor));
            return proximo(contexto);
        });
        return app;
    }

    private static Task Renovar(HttpContext contexto, EmissorDeJwt emissor)
    {
        if (contexto.Response.StatusCode is >= 200 and < 300)
        {
            var novo = emissor.Renovar(contexto.User);
            contexto.Response.Headers[CabecalhoDoToken] = novo.Token;
            contexto.Response.Headers[CabecalhoDaValidade] = novo.ExpiraEm.ToString("O", CultureInfo.InvariantCulture);
        }
        return Task.CompletedTask;
    }
}

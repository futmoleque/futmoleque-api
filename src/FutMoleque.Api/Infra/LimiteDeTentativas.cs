using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace FutMoleque.Api.Infra;

/// <summary>
/// Limite de tentativas por IP nas rotas abertas de contas: barra robôs que testam senhas
/// e quem tenta gastar a cota de e-mails. O limite vem de Seguranca:TentativasPorMinuto.
/// </summary>
public static class LimiteDeTentativas
{
    private const string Politica = "tentativas-por-ip";
    private const int PadraoPorMinuto = 10;

    public static IServiceCollection AddLimiteDeTentativas(this IServiceCollection services, IConfiguration configuracao)
    {
        var porMinuto = configuracao.GetValue("Seguranca:TentativasPorMinuto", PadraoPorMinuto);

        return services.AddRateLimiter(opcoes =>
        {
            opcoes.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            opcoes.OnRejected = Recusar;
            opcoes.AddPolicy(Politica, contexto => RateLimitPartition.GetFixedWindowLimiter(
                contexto.Connection.RemoteIpAddress?.ToString() ?? "sem-ip",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = porMinuto, Window = TimeSpan.FromMinutes(1) }));
        });
    }

    /// <summary>Aplica o limite à rota e declara o 429 no contrato.</summary>
    public static RouteHandlerBuilder ComLimiteDeTentativas(this RouteHandlerBuilder rota) => rota
        .RequireRateLimiting(Politica)
        .ProducesProblem(StatusCodes.Status429TooManyRequests);

    private static async ValueTask Recusar(OnRejectedContext rejeicao, CancellationToken cancelamento)
    {
        if (rejeicao.Lease.TryGetMetadata(MetadataName.RetryAfter, out var espera))
            rejeicao.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(espera.TotalSeconds)).ToString(CultureInfo.InvariantCulture);

        await TypedResults.Problem("Muitas tentativas. Aguarde um minuto e tente de novo.", statusCode: StatusCodes.Status429TooManyRequests)
            .ExecuteAsync(rejeicao.HttpContext);
    }
}

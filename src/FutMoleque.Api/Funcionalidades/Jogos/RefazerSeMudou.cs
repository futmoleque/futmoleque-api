using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Duas pessoas mexeram na mesma pelada ao mesmo tempo (um admin responde o pedido enquanto a pessoa entra pelo convite, por
/// exemplo) e a gravação bateu na da outra: nada foi salvo, então a rota roda de novo com o que a outra gravou.
/// </summary>
public class RefazerSeMudou : IEndpointFilter
{
    private const int Tentativas = 3;

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext contexto, EndpointFilterDelegate proximo)
    {
        for (var tentativa = 1; ; tentativa++)
        {
            try
            {
                return await proximo(contexto);
            }
            catch (DbUpdateException erro) when (tentativa < Tentativas && Mudou(erro))
            {
                contexto.HttpContext.RequestServices.GetRequiredService<FutMolequeDb>().ChangeTracker.Clear();
            }
        }
    }

    private static bool Mudou(DbUpdateException erro) => erro is DbUpdateConcurrencyException
        || erro.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.DeadlockDetected,
        };
}

using Microsoft.AspNetCore.Diagnostics;

namespace FutMoleque.Api.Infra.Email;

/// <summary>O e-mail não pôde sair (teto diário atingido ou provedor fora). Vira 503 para o usuário.</summary>
public class EmailIndisponivelException(string motivo) : Exception(motivo);

/// <summary>Responde 503 com a mensagem para o usuário; o motivo real fica só no log.</summary>
public class TratadorDeEmailIndisponivel(IProblemDetailsService problemas) : IExceptionHandler
{
    public const string Mensagem = "O sistema está com instabilidade e será resolvido pelo administrador.";

    public async ValueTask<bool> TryHandleAsync(HttpContext contexto, Exception erro, CancellationToken cancelamento)
    {
        if (erro is not EmailIndisponivelException)
            return false;

        contexto.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        return await problemas.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = contexto,
            Exception = erro,
            ProblemDetails = { Status = StatusCodes.Status503ServiceUnavailable, Title = "Serviço indisponível", Detail = Mensagem },
        });
    }
}

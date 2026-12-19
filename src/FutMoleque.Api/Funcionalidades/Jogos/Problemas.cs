namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>Erros das rotas de jogos, no Problem Details: título curto e a mensagem para a tela em detail.</summary>
public static class Problemas
{
    public const string ConflitoDeHorario = "Já existe um jogo deste mensal nesse dia e horário.";

    public static IResult SoOrganizador() =>
        TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Acesso negado", detail: "Só o organizador pode fazer isso.");

    public static IResult Conflito(string mensagem) =>
        TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "Conflito", detail: mensagem);
}

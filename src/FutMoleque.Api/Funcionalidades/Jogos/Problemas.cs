namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>Erros das rotas de jogos, no Problem Details: título curto e a mensagem para a tela em detail.</summary>
public static class Problemas
{
    public const string ConflitoDeHorario = "Já existe um jogo deste mensal nesse dia e horário.";

    public static IResult SoAdmin() =>
        TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Acesso negado", detail: "Só um administrador pode fazer isso.");

    public static IResult Conflito(string mensagem) =>
        TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "Conflito", detail: mensagem);

    /// <summary>Erro de validação num campo do corpo (400), como os do [Required].</summary>
    public static IResult Campo(string campo, string mensagem) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [campo] = [mensagem] });

    /// <summary>A lista de jogadores muda até o fim do jogo; cancelado ou já terminado, congela (409).</summary>
    public static IResult? ListaFechada(Jogo jogo, DateTimeOffset agora) => jogo.SituacaoEm(agora) switch
    {
        SituacaoDoJogo.Cancelado => Conflito("O jogo foi cancelado."),
        SituacaoDoJogo.Finalizado => Conflito("O jogo já terminou: a lista de jogadores não muda mais."),
        _ => null,
    };

    public const string RankingPublicado = "O ranking já foi publicado: notas e estatísticas não mudam mais.";

    /// <summary>
    /// As estatísticas abrem no início do jogo e seguem abertas depois do fim até o ranking sair (por um admin ou no prazo);
    /// cancelado, antes do início ou publicado, 409.
    /// </summary>
    public static IResult? SumulaFechada(Jogo jogo, DateTimeOffset agora) => jogo.SituacaoEm(agora) switch
    {
        SituacaoDoJogo.Cancelado => Conflito("O jogo foi cancelado."),
        SituacaoDoJogo.Agendado => Conflito("O jogo ainda não começou: as estatísticas abrem no início."),
        _ when jogo.FaseDaAvaliacaoEm(agora) == FaseDaAvaliacao.Publicada => Conflito(RankingPublicado),
        _ => null,
    };

    /// <summary>
    /// O jogador que não é admin marca as próprias estatísticas com o jogo rolando e com a votação aberta: no lançamento elas são dos
    /// admins, e finalizada a votação não mudam mais por ele (409).
    /// </summary>
    public static IResult? MinhaSumulaFechada(Jogo jogo, DateTimeOffset agora) =>
        SumulaFechada(jogo, agora) ?? jogo.FaseDaAvaliacaoEm(agora) switch
        {
            FaseDaAvaliacao.Lancamento => Conflito("Os admins estão fechando as estatísticas: você confere as suas quando a votação abrir."),
            FaseDaAvaliacao.Encerrada => Conflito("A votação acabou: agora só um admin muda as estatísticas."),
            _ => null,
        };
}

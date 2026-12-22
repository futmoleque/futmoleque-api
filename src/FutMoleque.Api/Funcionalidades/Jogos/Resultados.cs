using System.Security.Claims;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Publicar o ranking e ver o resultado (Issue #58). O ranking sai quando um admin publica (com todos votando) ou sozinho
/// 24 h depois do início da votação; publicado, notas e estatísticas travam. Cálculo em Resultado.
/// Sigilo: as notas só saem do banco somadas por jogador (soma e quantidade), nunca uma a uma.
/// </summary>
public static class Resultados
{
    public static async Task<IResult> Publicar(Guid id, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await RotasDoJogo.BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();
        if (!jogo.AdministradoPor(eu))
            return Problemas.SoAdmin();
        var agora = relogio.GetUtcNow();
        switch (jogo.FaseDaAvaliacaoEm(agora))
        {
            case FaseDaAvaliacao.Aguardando when jogo.Cancelado:
                return Problemas.Conflito("O jogo foi cancelado.");
            case FaseDaAvaliacao.Aguardando:
                return Problemas.Conflito("O ranking só sai depois do fim do jogo.");
            case FaseDaAvaliacao.Lancamento:
                return Problemas.Conflito("O ranking só sai depois da votação: finalize as estatísticas para ela abrir.");
            case FaseDaAvaliacao.Aberta when await Avaliacoes.FaltaVotarAsync(db, jogo, cancelamento) is { } falta:
                return falta;
            case FaseDaAvaliacao.Publicada:
                return Problemas.Conflito("O ranking já foi publicado.");
        }

        jogo.PublicarRanking(agora);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Ok(await RespostaAsync(db, jogo, eu, agora, cancelamento));
    }

    public static async Task<IResult> Obter(Guid id, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await RotasDoJogo.BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();
        var agora = relogio.GetUtcNow();
        if (jogo.FaseDaAvaliacaoEm(agora) != FaseDaAvaliacao.Publicada)
            return Problemas.Conflito("O ranking ainda não saiu: sai quando um admin publicar ou 24 h depois do início da votação.");

        return TypedResults.Ok(await RespostaAsync(db, jogo, eu, agora, cancelamento));
    }

    private static async Task<ResultadoResposta> RespostaAsync(FutMolequeDb db, Jogo jogo, Guid eu, DateTimeOffset agora, CancellationToken cancelamento)
    {
        var participantes = RespostasDeJogos.ParticipantesEmOrdem(jogo).ToList();
        var jogadores = (await ParticipantesAsync(db, [jogo], agora, cancelamento))[jogo.Id];
        var avaliaram = await QuemAvaliou.DoJogoAsync(db, jogo, cancelamento);
        var rankings = Resultado.Rankings(jogadores);
        var meu = jogadores.FirstOrDefault(j => j.UsuarioId == eu);

        return new ResultadoResposta(
            RespostasDeJogos.Avaliacao(jogo, agora).PublicadaEm!.Value, rankings, Resultado.Destaques(rankings),
            meu is null ? null : new MeuResultado(meu.Nota, meu.Estatisticas),
            avaliaram.Count, participantes.Count, jogo.Ativos.Count(j => j.Resposta == RespostaDePresenca.NaoVou),
            RespostasDeJogos.QuemNaoAvaliou(participantes, avaliaram), RespostasDeJogos.Avaliadores(jogo));
    }

    /// <summary>
    /// Os participantes de cada jogo (com os jogadores e usuários carregados), com as estatísticas, a nota da partida e a
    /// carta base de hoje, em três consultas. Só contam as notas dadas por participantes.
    /// </summary>
    internal static async Task<Dictionary<Guid, List<Resultado.Participante>>> ParticipantesAsync(
        FutMolequeDb db, IReadOnlyCollection<Jogo> jogos, DateTimeOffset agora, CancellationToken cancelamento)
    {
        var ids = jogos.Select(j => j.Id).ToList();
        var estatisticas = await db.EstatisticasDosJogos.AsNoTracking()
            .Where(e => ids.Contains(e.JogoId))
            .ToDictionaryAsync(e => (e.JogoId, e.UsuarioId), e => new Estatisticas(e.Gols, e.Assistencias, e.Defesas, e.Desarmes), cancelamento);
        var notas = await NotasDasPartidasAsync(db, db.NotasDosJogos.Where(n => ids.Contains(n.JogoId)), cancelamento);
        var partidas = await PartidasJogadas.DosJogadoresAsync(
            db, [.. jogos.SelectMany(j => j.Participantes).Select(p => p.UsuarioId).Distinct()], agora, cancelamento);

        return jogos.ToDictionary(j => j.Id, j => j.Participantes
            .Select(p => new Resultado.Participante(
                p.UsuarioId, p.Usuario.NomeDeExibicao, p.Usuario.PosicaoPrincipal,
                estatisticas.GetValueOrDefault((j.Id, p.UsuarioId)) ?? new Estatisticas(0, 0, 0, 0), notas.GetValueOrDefault((j.Id, p.UsuarioId)),
                p.Usuario.NomeCompleto, p.Usuario.FotoAtualizadaEm, p.Usuario.SemConta, p.Usuario.CartaBase(partidas.GetValueOrDefault(p.UsuarioId))))
            .ToList());
    }

    /// <summary>
    /// A média das notas das partidas já publicadas de cada um (só de quem tem nota), em qualquer pelada. Só para equilibrar o
    /// sorteio dos times: não vai para nenhuma resposta.
    /// </summary>
    internal static async Task<Dictionary<Guid, decimal>> MediasPublicadasAsync(
        FutMolequeDb db, IReadOnlyCollection<Guid> usuarioIds, DateTimeOffset agora, CancellationToken cancelamento)
    {
        var publicados = db.Jogos.Where(Jogo.ComRankingPublicado(agora)).Select(j => j.Id);
        var notas = await NotasDasPartidasAsync(
            db, db.NotasDosJogos.Where(n => usuarioIds.Contains(n.AvaliadoId) && publicados.Contains(n.JogoId)), cancelamento);
        return notas.GroupBy(n => n.Key.AvaliadoId).ToDictionary(g => g.Key, g => g.Average(n => n.Value!.Value));
    }

    /// <summary>A nota de cada jogador em cada partida, só com as notas dadas por participantes.</summary>
    private static Task<Dictionary<(Guid JogoId, Guid AvaliadoId), decimal?>> NotasDasPartidasAsync(
        FutMolequeDb db, IQueryable<NotaDoJogo> notas, CancellationToken cancelamento) =>
        notas.AsNoTracking()
            .Where(n => db.Set<JogadorDoJogo>().Any(j => j.JogoId == n.JogoId && j.UsuarioId == n.AvaliadorId
                && j.Resposta == RespostaDePresenca.Vou && !j.NaEspera && j.RemovidoEm == null))
            .GroupBy(n => new { n.JogoId, n.AvaliadoId })
            .Select(g => new { g.Key.JogoId, g.Key.AvaliadoId, Soma = g.Sum(n => n.Estrelas), Quantidade = g.Count() })
            .ToDictionaryAsync(r => (r.JogoId, r.AvaliadoId), r => Resultado.Nota(r.Soma, r.Quantidade), cancelamento);
}

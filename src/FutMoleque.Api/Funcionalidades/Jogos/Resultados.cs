using System.Security.Claims;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Publicar o ranking e ver o resultado (Issue #58). O ranking sai quando um admin publica (depois do fim) ou sozinho
/// 24 h depois do fim; publicado, notas e estatísticas travam. Cálculo em Resultado.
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
            return Problemas.Conflito("O ranking ainda não saiu: sai quando um admin publicar ou 24 h depois do fim do jogo.");

        return TypedResults.Ok(await RespostaAsync(db, jogo, eu, agora, cancelamento));
    }

    private static async Task<ResultadoResposta> RespostaAsync(FutMolequeDb db, Jogo jogo, Guid eu, DateTimeOffset agora, CancellationToken cancelamento)
    {
        var participantes = RespostasDeJogos.ParticipantesEmOrdem(jogo).ToList();
        var ids = participantes.Select(p => p.UsuarioId).ToList();
        var estatisticas = await db.EstatisticasDosJogos.AsNoTracking()
            .Where(e => e.JogoId == jogo.Id)
            .ToDictionaryAsync(e => e.UsuarioId, e => new Estatisticas(e.Gols, e.Assistencias, e.Defesas, e.Desarmes), cancelamento);
        var recebidas = await db.NotasDosJogos.AsNoTracking()
            .Where(n => n.JogoId == jogo.Id && ids.Contains(n.AvaliadorId))
            .GroupBy(n => n.AvaliadoId)
            .Select(g => new { AvaliadoId = g.Key, Soma = g.Sum(n => n.Estrelas), Quantidade = g.Count() })
            .ToDictionaryAsync(r => r.AvaliadoId, r => Resultado.Nota(r.Soma, r.Quantidade), cancelamento);
        var avaliaram = await QuemAvaliou.DoJogoAsync(db, jogo, cancelamento);

        var jogadores = participantes
            .Select(p => new Resultado.Participante(
                p.UsuarioId, p.Usuario.NomeDeExibicao, p.Usuario.PosicaoPrincipal,
                estatisticas.GetValueOrDefault(p.UsuarioId) ?? new Estatisticas(0, 0, 0, 0), recebidas.GetValueOrDefault(p.UsuarioId),
                p.Usuario.NomeCompleto, p.Usuario.FotoAtualizadaEm))
            .ToList();
        var rankings = Resultado.Rankings(jogadores);
        var meu = jogadores.FirstOrDefault(j => j.UsuarioId == eu);

        return new ResultadoResposta(
            RespostasDeJogos.Avaliacao(jogo, agora).PublicadaEm!.Value, rankings, Resultado.Destaques(rankings),
            meu is null ? null : new MeuResultado(meu.Nota, meu.Estatisticas),
            avaliaram.Count, participantes.Count, jogo.Ativos.Count(j => j.Resposta == RespostaDePresenca.NaoVou),
            RespostasDeJogos.QuemNaoAvaliou(participantes, avaliaram));
    }
}

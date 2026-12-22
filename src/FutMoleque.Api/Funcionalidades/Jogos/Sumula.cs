using System.Security.Claims;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Súmula e encerrar partida (Issue #57). A súmula traz os confirmados com gols, assistências, defesas e desarmes;
/// todos do jogo veem. Os admins lançam para qualquer um, do início do jogo até o ranking sair; o jogador, só para si, com o jogo
/// rolando e na votação (Issue #80). Encerrar faz do momento atual o fim do jogo.
/// Quem não é do jogo recebe 404; quem é, mas não é admin, 403.
/// </summary>
public static class Sumula
{
    public static async Task<IResult> Obter(Guid id, ClaimsPrincipal logado, FutMolequeDb db, CancellationToken cancelamento)
    {
        if (await RotasDoJogo.BuscarAsync(db, id, Logado.Id(logado), cancelamento) is not { } jogo)
            return TypedResults.NotFound();

        return TypedResults.Ok(await LinhasAsync(db, jogo, cancelamento));
    }

    /// <summary>Cria ou substitui as estatísticas de um confirmado. Devolve a súmula inteira.</summary>
    public static async Task<IResult> Lancar(
        Guid id, Guid usuarioId, EstatisticasRequisicao corpo, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio,
        CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await RotasDoJogo.BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();
        var souAdmin = jogo.AdministradoPor(eu);
        if (!souAdmin && usuarioId != eu)
            return TypedResults.Problem(
                statusCode: StatusCodes.Status403Forbidden, title: "Acesso negado", detail: "Você só marca as suas estatísticas; as dos outros são com os admins.");
        var agora = relogio.GetUtcNow();
        if ((souAdmin ? Problemas.SumulaFechada(jogo, agora) : Problemas.MinhaSumulaFechada(jogo, agora)) is { } fechada)
            return fechada;
        if (jogo.JogadorDe(usuarioId) is not { Confirmado: true })
            return Problemas.Campo("UsuarioId", "Só jogador confirmado no jogo tem estatísticas.");

        var estatistica = await db.EstatisticasDosJogos.FindAsync([id, usuarioId], cancelamento);
        if (estatistica is null)
        {
            estatistica = new EstatisticaDoJogo { JogoId = id, UsuarioId = usuarioId };
            db.EstatisticasDosJogos.Add(estatistica);
        }
        estatistica.Lancar(corpo);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Ok(await LinhasAsync(db, jogo, cancelamento));
    }

    /// <summary>Só com o jogo em andamento: o fim passa a ser agora, a lista congela e os admins fecham as estatísticas.</summary>
    public static async Task<IResult> Encerrar(Guid id, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await RotasDoJogo.BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();
        if (!jogo.AdministradoPor(eu))
            return Problemas.SoAdmin();
        var agora = relogio.GetUtcNow();
        if (jogo.SituacaoEm(agora) != SituacaoDoJogo.EmAndamento)
            return Problemas.Conflito("Só dá para encerrar a partida com o jogo em andamento.");

        jogo.Encerrar(agora);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Ok(await RotasDoJogo.RespostaAsync(db, jogo, eu, agora, cancelamento));
    }

    /// <summary>Os confirmados agora (fora da espera), por nome de exibição; quem não tem lançamento sai com tudo 0.</summary>
    private static async Task<EstatisticaDoJogador[]> LinhasAsync(FutMolequeDb db, Jogo jogo, CancellationToken cancelamento)
    {
        var lancadas = await db.EstatisticasDosJogos.AsNoTracking()
            .Where(e => e.JogoId == jogo.Id)
            .ToDictionaryAsync(e => e.UsuarioId, cancelamento);
        var avaliaram = await QuemAvaliou.DoJogoAsync(db, jogo, cancelamento);
        return
        [
            .. RespostasDeJogos.ParticipantesEmOrdem(jogo)
                .Select(j => Linha(j, lancadas.GetValueOrDefault(j.UsuarioId), avaliaram.Contains(j.UsuarioId))),
        ];
    }

    private static EstatisticaDoJogador Linha(JogadorDoJogo jogador, EstatisticaDoJogo? estatistica, bool avaliou) => new(
        jogador.UsuarioId, jogador.Usuario.NomeDeExibicao, jogador.Usuario.PosicaoPrincipal,
        estatistica?.Gols ?? 0, estatistica?.Assistencias ?? 0, estatistica?.Defesas ?? 0, estatistica?.Desarmes ?? 0,
        avaliou, jogador.Usuario.NomeCompleto, jogador.Usuario.FotoAtualizadaEm, jogador.Usuario.SemConta, jogador.Time);
}

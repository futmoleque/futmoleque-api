using System.Security.Claims;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Presença (Issues #44 e #56): o jogador responde Vou / Não vou até o início; um admin ajusta a de qualquer jogador até o
/// fim do jogo (com o jogo rolando, o Vou confirma sem limite de vagas).
/// </summary>
public static class Presencas
{
    public static async Task<IResult> Responder(
        Guid id, PresencaRequisicao corpo, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await RotasDoJogo.BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();

        var agora = relogio.GetUtcNow();
        if (jogo.Cancelado)
            return Problemas.Conflito("O jogo foi cancelado.");
        if (agora >= jogo.Inicio)
            return Problemas.Conflito("O jogo já começou: a presença fecha no início.");
        if (JogadorOuMensalista(jogo, eu, agora) is not { } jogador)
            return TypedResults.NotFound();

        jogo.Responder(jogador, corpo.Resposta!.Value, agora);
        return await SalvarAsync(db, jogo, jogador, eu, agora, cancelamento);
    }

    public static async Task<IResult> Ajustar(
        Guid id, Guid usuarioId, PresencaRequisicao corpo, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await RotasDoJogo.BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();
        if (!jogo.AdministradoPor(eu))
            return Problemas.SoAdmin();
        var agora = relogio.GetUtcNow();
        if (Problemas.ListaFechada(jogo, agora) is { } fechada)
            return fechada;
        if (JogadorOuMensalista(jogo, usuarioId, agora) is not { } jogador)
            return TypedResults.NotFound();

        jogo.Ajustar(jogador, corpo.Resposta!.Value, agora);
        return await SalvarAsync(db, jogo, jogador, eu, agora, cancelamento);
    }

    /// <summary>
    /// O jogador do jogo; quem é do mensal e ainda não está no jogo (entrou depois de ele ser criado) passa a estar.
    /// Quem um admin tirou do jogo não volta (null).
    /// </summary>
    private static JogadorDoJogo? JogadorOuMensalista(Jogo jogo, Guid usuarioId, DateTimeOffset agora)
    {
        if (jogo.LinhaDe(usuarioId) is null && jogo.Mensal?.MembroDe(usuarioId) is { } membro)
            jogo.Convidar(usuarioId, membro.OrigemNoJogo, agora);
        return jogo.JogadorDe(usuarioId);
    }

    private static async Task<IResult> SalvarAsync(
        FutMolequeDb db, Jogo jogo, JogadorDoJogo jogador, Guid eu, DateTimeOffset agora, CancellationToken cancelamento)
    {
        await db.SaveChangesAsync(cancelamento);
        await db.Entry(jogador).Reference(j => j.Usuario).LoadAsync(cancelamento);
        return TypedResults.Ok(await RotasDoJogo.RespostaAsync(db, jogo, eu, agora, cancelamento));
    }
}

/// <summary>
/// Próximas peladas da home (Issues #44 e #58): os jogos agendados e em andamento de quem está logado, mensais e avulsos,
/// os que ele jogou ou administra no lançamento ou com a avaliação aberta ou encerrada, sem o ranking publicado, e, por último, os que ele jogou com o ranking
/// publicado há menos de 24 h (o cartão "Ver resultados"). Cada grupo por início.
/// </summary>
public static class ProximasPeladas
{
    public static async Task<IResult> Listar(ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        var agora = relogio.GetUtcNow();
        var meusMensais = await db.Mensais.Where(m => m.Membros.Any(membro => membro.UsuarioId == eu)).Select(m => m.Id).ToListAsync(cancelamento);
        await GeracaoDeJogos.GarantirAsync(db, meusMensais, agora, cancelamento);

        // Do lançamento à votação encerrada: o fim efetivo já passou, o prazo não, e nenhum admin publicou (Jogo.FaseDaAvaliacaoEm).
        // Só se alguém jogou: de quem jogou e dos admins (Jogo.AdministradoPor), mesmo sem terem jogado.
        // Ranking recente: saiu há menos de 24 h (Jogo.RankingSaiuEm): publicado por admin, ou sozinho no fim do prazo.
        var umDiaAtras = agora.AddHours(-24);
        var (votacaoVencida, fimVencido) = Jogo.LimitesDoPrazo(agora);
        var (votacaoVencidaOntem, fimVencidoOntem) = Jogo.LimitesDoPrazo(umDiaAtras);
        var jogos = await db.Jogos.Include(j => j.Jogadores).Include(j => j.Mensal).ThenInclude(m => m!.Membros)
            .Where(Jogo.SemRemocaoDe(eu))
            .Where(j => j.Situacao == SituacaoDoJogo.Agendado)
            .Where(j => ((j.EncerradoEm ?? j.Fim) > agora
                    && (j.Jogadores.Any(x => x.UsuarioId == eu) || (j.MensalId != null && meusMensais.Contains(j.MensalId.Value))))
                || ((j.EncerradoEm ?? j.Fim) <= agora
                    && (j.VotacaoAbertaEm != null ? j.VotacaoAbertaEm > votacaoVencida : (j.EncerradoEm ?? j.Fim) > fimVencido)
                    && j.RankingPublicadoEm == null
                    && j.Jogadores.Any(x => x.Resposta == RespostaDePresenca.Vou && !x.NaEspera
                        && (x.UsuarioId == eu || (j.Mensal != null
                            ? j.Mensal.Membros.Any(m => m.UsuarioId == eu && m.Papel != PapelNoMensal.Mensalista)
                            : j.Jogadores.Any(a => a.UsuarioId == eu && (a.Origem == OrigemNoJogo.Organizador || a.Administrador))))))
                || ((j.RankingPublicadoEm != null ? j.RankingPublicadoEm > umDiaAtras
                        : j.VotacaoAbertaEm != null ? j.VotacaoAbertaEm <= votacaoVencida && j.VotacaoAbertaEm > votacaoVencidaOntem
                        : (j.EncerradoEm ?? j.Fim) <= fimVencido && (j.EncerradoEm ?? j.Fim) > fimVencidoOntem)
                    && j.Jogadores.Any(x => x.UsuarioId == eu && x.Resposta == RespostaDePresenca.Vou && !x.NaEspera)))
            .AsSplitQuery()
            .ToListAsync(cancelamento);
        jogos = [.. jogos.OrderBy(j => j.FaseDaAvaliacaoEm(agora) == FaseDaAvaliacao.Publicada).ThenBy(j => j.Inicio)];
        var avaliaram = await QuemAvaliou.DosJogosAsync(db, jogos, cancelamento);
        return TypedResults.Ok(jogos.Select(j => RespostasDeJogos.Resumo(j, eu, agora, avaliaram[j.Id].Contains(eu))).ToArray());
    }
}

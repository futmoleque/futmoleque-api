using System.Security.Claims;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>Presença (Issue #44): Vou / Não vou até o início; o organizador ajusta a de qualquer convidado.</summary>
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

        return await SalvarAsync(db, jogo, eu, eu, corpo.Resposta!.Value, agora, cancelamento);
    }

    public static async Task<IResult> Ajustar(
        Guid id, Guid usuarioId, PresencaRequisicao corpo, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await RotasDoJogo.BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();
        if (!jogo.OrganizadoPor(eu))
            return Problemas.SoOrganizador();
        if (jogo.Cancelado)
            return Problemas.Conflito("O jogo foi cancelado.");

        return await SalvarAsync(db, jogo, eu, usuarioId, corpo.Resposta!.Value, relogio.GetUtcNow(), cancelamento);
    }

    /// <summary>Quem é do mensal e ainda não está no jogo (entrou depois de ele ser criado) passa a estar ao responder.</summary>
    private static async Task<IResult> SalvarAsync(
        FutMolequeDb db, Jogo jogo, Guid eu, Guid usuarioId, RespostaDePresenca resposta, DateTimeOffset agora, CancellationToken cancelamento)
    {
        if (jogo.JogadorDe(usuarioId) is null && jogo.Mensal?.MembroDe(usuarioId) is { } membro)
            jogo.Convidar(usuarioId, membro.OrigemNoJogo, agora);
        if (jogo.JogadorDe(usuarioId) is not { } jogador)
            return TypedResults.NotFound();

        jogo.Responder(jogador, resposta, agora);
        await db.SaveChangesAsync(cancelamento);
        await db.Entry(jogador).Reference(j => j.Usuario).LoadAsync(cancelamento);
        return TypedResults.Ok(RespostasDeJogos.Jogo(jogo, eu, agora));
    }
}

/// <summary>Próximas peladas da home (Issue #44): os jogos agendados de quem está logado, mensais e avulsos, por data.</summary>
public static class ProximasPeladas
{
    public static async Task<IResult> Listar(ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        var agora = relogio.GetUtcNow();
        var meusMensais = await db.Mensais.Where(m => m.Membros.Any(membro => membro.UsuarioId == eu)).Select(m => m.Id).ToListAsync(cancelamento);
        await GeracaoDeJogos.GarantirAsync(db, meusMensais, agora, cancelamento);

        var jogos = await db.Jogos.Include(j => j.Jogadores).Include(j => j.Mensal)
            .Where(j => j.Situacao == SituacaoDoJogo.Agendado && j.Fim > agora
                && (j.Jogadores.Any(x => x.UsuarioId == eu) || (j.MensalId != null && meusMensais.Contains(j.MensalId.Value))))
            .OrderBy(j => j.Inicio)
            .AsSplitQuery()
            .ToListAsync(cancelamento);
        return TypedResults.Ok(jogos.Select(j => RespostasDeJogos.Resumo(j, eu, agora)).ToArray());
    }
}

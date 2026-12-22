using System.Security.Claims;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// O que os jogadores acharam de quem organiza (Issue #70): as experiências de todos os jogos com ranking publicado que a pessoa
/// organizou. Sigilo: o autor nunca sai do banco, e a data é só o dia do jogo.
/// </summary>
public static class Organizadores
{
    public const int MaximoDeComentarios = 50;

    public static async Task<IResult> Avaliacoes(
        Guid id, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        if (await RotasDoJogo.BuscarAsync(db, id, Logado.Id(logado), cancelamento) is not { } jogo)
            return TypedResults.NotFound();

        var organizador = jogo.QuemOrganiza();
        var recebidas = Recebidas(db, organizador.Id, relogio.GetUtcNow());
        var positivas = await recebidas.CountAsync(r => r.Experiencia.Positiva, cancelamento);
        var negativas = await recebidas.CountAsync(r => !r.Experiencia.Positiva, cancelamento);
        var comentarios = await recebidas
            .Where(r => r.Experiencia.Comentario != null)
            .OrderByDescending(r => r.Jogo.Inicio)
            .ThenByDescending(r => EF.Property<DateTimeOffset>(r.Experiencia, DatasDoRegistro.Criacao))
            .Take(MaximoDeComentarios)
            .Select(r => new { r.Experiencia.Positiva, r.Experiencia.Comentario, r.Jogo.Nome, r.Jogo.Inicio, r.Jogo.Fuso })
            .ToListAsync(cancelamento);

        return TypedResults.Ok(new AvaliacoesDoOrganizador(
            organizador.NomeDeExibicao, positivas, negativas,
            [.. comentarios.Select(c => new ComentarioDoOrganizador(
                c.Positiva, c.Comentario!, c.Nome, Agenda.DataNoFuso(c.Inicio, Agenda.FusoHorario(c.Fuso))))]));
    }

    public static Task<int> ContarAsync(FutMolequeDb db, Guid organizadorId, DateTimeOffset agora, CancellationToken cancelamento) =>
        Recebidas(db, organizadorId, agora).CountAsync(cancelamento);

    private static IQueryable<Recebida> Recebidas(FutMolequeDb db, Guid organizadorId, DateTimeOffset agora) =>
        db.Jogos.Where(Jogo.OrganizadosPor(organizadorId)).Where(Jogo.ComRankingPublicado(agora))
            .Join(db.ExperienciasDosJogos, j => j.Id, e => e.JogoId, (j, e) => new Recebida { Jogo = j, Experiencia = e });

    private sealed class Recebida
    {
        public required Jogo Jogo { get; init; }
        public required ExperienciaDoJogo Experiencia { get; init; }
    }
}

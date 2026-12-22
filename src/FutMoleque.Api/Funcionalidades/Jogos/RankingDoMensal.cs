using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Ranking do ano de um mensal (Issue #70): os jogos dele (da semana e extras) com ranking publicado que começaram no ano, no fuso
/// do mensal. Entra quem jogou, mesmo que já tenha saído do mensal. Cálculo em Resultado.DoAno.
/// </summary>
public static class RankingDoMensal
{
    public static async Task<IResult> Obter(
        Guid id, [Range(2000, 2100, ErrorMessage = "Ano inválido.")] int? ano, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio,
        CancellationToken cancelamento)
    {
        if (await Mensais.BuscarAsync(db, id, Logado.Id(logado), cancelamento) is not { } mensal)
            return TypedResults.NotFound();

        var agora = relogio.GetUtcNow();
        var pedido = ano ?? Agenda.DataNoFuso(agora, mensal.FusoHorario).Year;
        var (desde, ate) = (InicioDoAno(pedido, mensal.FusoHorario), InicioDoAno(pedido + 1, mensal.FusoHorario));
        var jogos = await db.Jogos.AsNoTracking()
            .Include(j => j.Jogadores).ThenInclude(j => j.Usuario)
            .Where(j => j.MensalId == id && j.Inicio >= desde && j.Inicio < ate)
            .Where(Jogo.ComRankingPublicado(agora))
            .AsSplitQuery()
            .ToListAsync(cancelamento);

        var partidas = (await Resultados.ParticipantesAsync(db, jogos, cancelamento)).Values.Where(p => p.Count > 0).ToList();
        return TypedResults.Ok(new RankingDoAno(pedido, partidas.Count, Resultado.Rankings(Resultado.DoAno(partidas))));
    }

    private static DateTimeOffset InicioDoAno(int ano, TimeZoneInfo fuso) =>
        Agenda.Intervalo(new DateOnly(ano, 1, 1), TimeOnly.MinValue, 0, fuso).Inicio.ToUniversalTime();
}

using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Ranking do ano (Issue #70) ou de um mês (Issue #77) de um mensal: os jogos dele (da semana e extras) com ranking publicado que
/// começaram no período, no fuso do mensal. O do mês só abre quando o mês termina. Entra quem jogou, mesmo que já tenha saído do mensal. Cálculo em Resultado.DoAno.
/// </summary>
public static class RankingDoMensal
{
    public static async Task<IResult> Obter(
        Guid id, [Range(2000, 2100, ErrorMessage = "Ano inválido.")] int? ano, [Range(1, 12, ErrorMessage = "Mês inválido: de 1 a 12.")] int? mes, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio,
        CancellationToken cancelamento)
    {
        if (await Mensais.BuscarAsync(db, id, Logado.Id(logado), cancelamento) is not { } mensal)
            return TypedResults.NotFound();

        var agora = relogio.GetUtcNow();
        var pedido = ano ?? Agenda.DataNoFuso(agora, mensal.FusoHorario).Year;
        var primeiroDia = new DateOnly(pedido, mes ?? 1, 1);
        var (desde, ate) = (InicioDoDia(primeiroDia, mensal.FusoHorario), InicioDoDia(primeiroDia.AddMonths(mes is null ? 12 : 1), mensal.FusoHorario));
        if (mes is not null && agora < ate)
            return Problemas.Conflito("O ranking do mês só abre quando o mês terminar.");

        var jogos = await db.Jogos.AsNoTracking()
            .Include(j => j.Jogadores).ThenInclude(j => j.Usuario)
            .Where(j => j.MensalId == id && j.Inicio >= desde && j.Inicio < ate)
            .Where(Jogo.ComRankingPublicado(agora))
            .AsSplitQuery()
            .ToListAsync(cancelamento);

        var partidas = (await Resultados.ParticipantesAsync(db, jogos, agora, cancelamento)).Values.Where(p => p.Count > 0).ToList();
        return TypedResults.Ok(new RankingDoAno(pedido, partidas.Count, Resultado.Rankings(Resultado.DoAno(partidas)), mes));
    }

    /// <summary>O último mês que já terminou, no fuso do mensal: do começo dele ao começo do mês atual.</summary>
    internal static (DateTimeOffset Desde, DateTimeOffset Ate) MesPassado(DateTimeOffset agora, TimeZoneInfo fuso)
    {
        var hoje = Agenda.DataNoFuso(agora, fuso);
        var esteMes = new DateOnly(hoje.Year, hoje.Month, 1);
        return (InicioDoDia(esteMes.AddMonths(-1), fuso), InicioDoDia(esteMes, fuso));
    }

    private static DateTimeOffset InicioDoDia(DateOnly dia, TimeZoneInfo fuso) =>
        Agenda.Intervalo(dia, TimeOnly.MinValue, 0, fuso).Inicio.ToUniversalTime();
}

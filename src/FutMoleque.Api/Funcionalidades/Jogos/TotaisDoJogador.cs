using System.Security.Claims;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>Os jogos terminados que a pessoa jogou e a soma dos números dela neles.</summary>
public record TotaisDoJogador(int Partidas, Estatisticas Estatisticas);

/// <summary>
/// Os números de quem está logado em todos os jogos já terminados ou só nos de um mensal, com os extras dele (Issue #87). Não
/// espera o ranking: até ele sair, uma correção na súmula muda a soma.
/// </summary>
public static class MeusTotais
{
    public static async Task<IResult> Obter(Guid? mensalId, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var (eu, agora) = (Logado.Id(logado), relogio.GetUtcNow());
        var jogos = CartasDoInicio.MeusJogos(db, eu).Where(j => (j.EncerradoEm ?? j.Fim) <= agora && (mensalId == null || j.MensalId == mensalId));
        var partidas = await jogos.CountAsync(cancelamento);
        var soma = await db.EstatisticasDosJogos
            .Where(e => e.UsuarioId == eu && jogos.Any(j => j.Id == e.JogoId))
            .GroupBy(e => e.UsuarioId)
            .Select(g => new Estatisticas(g.Sum(e => e.Gols), g.Sum(e => e.Assistencias), g.Sum(e => e.Defesas), g.Sum(e => e.Desarmes)))
            .FirstOrDefaultAsync(cancelamento);
        return TypedResults.Ok(new TotaisDoJogador(partidas, soma ?? new Estatisticas(0, 0, 0, 0)));
    }
}

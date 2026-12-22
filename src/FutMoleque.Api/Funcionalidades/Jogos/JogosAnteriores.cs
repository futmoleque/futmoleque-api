using System.Security.Claims;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>Uma página do histórico; temMais: há jogos mais antigos na página seguinte.</summary>
public record PaginaDeJogosAnteriores(JogoAnterior[] Jogos, bool TemMais);

/// <summary>Um jogo terminado, com os números de quem está logado nele e a nota, que só vem depois do ranking (nula se ninguém deu nota).</summary>
public record JogoAnterior(JogoResumo Jogo, Estatisticas MinhasEstatisticas, decimal? MinhaNota);

/// <summary>
/// O histórico de quem está logado (Issue #91): todos os jogos terminados em que estava confirmado, os mesmos de MeusTotais, do mais
/// recente ao mais antigo e sem prazo para sumir.
/// </summary>
public static class JogosAnteriores
{
    public const int PorPagina = 20;

    public static async Task<IResult> Listar(
        ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento, bool soAvulsos = false, int pagina = 1)
    {
        if (pagina < 1)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["pagina"] = ["A página começa em 1."] });

        var (eu, agora) = (Logado.Id(logado), relogio.GetUtcNow());
        // Um a mais, só para saber se há outra página.
        var achados = await CartasDoInicio.MeusJogos(db, eu).Where(Jogo.Terminado(agora)).Where(j => !soAvulsos || j.Tipo == TipoDeJogo.Avulso)
            .OrderByDescending(j => j.Inicio).ThenBy(j => j.Id)
            .Skip((pagina - 1) * PorPagina).Take(PorPagina + 1)
            .AsNoTracking()
            .Include(j => j.Jogadores).ThenInclude(j => j.Usuario)
            .Include(j => j.Mensal).ThenInclude(m => m!.Membros)
            .AsSplitQuery()
            .ToListAsync(cancelamento);
        var jogos = achados.Take(PorPagina).ToList();
        var avaliaram = await QuemAvaliou.DosJogosAsync(db, jogos, cancelamento);
        var participantes = await Resultados.ParticipantesAsync(db, jogos, agora, cancelamento);

        return TypedResults.Ok(new PaginaDeJogosAnteriores([.. jogos.Select(Anterior)], achados.Count > PorPagina));

        JogoAnterior Anterior(Jogo jogo)
        {
            var meu = participantes[jogo.Id].Single(p => p.UsuarioId == eu);
            var publicado = jogo.FaseDaAvaliacaoEm(agora) == FaseDaAvaliacao.Publicada;
            return new(RespostasDeJogos.Resumo(jogo, eu, agora, avaliaram[jogo.Id].Contains(eu)), meu.Estatisticas, publicado ? meu.Nota : null);
        }
    }
}

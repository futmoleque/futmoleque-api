using FutMoleque.Api.Funcionalidades.Contas;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Sorteio dos times (Issue #72), sem banco. Cada tentativa embaralha os jogadores e os distribui por posição, goleiros primeiro;
/// de várias, fica a que deixa as médias dos times mais próximas. Por isso sortear de novo muda os times.
/// </summary>
public static class SorteioDeTimes
{
    private const int Tentativas = 40;

    /// <summary>nota: a média das notas publicadas (nula sem nota: vale a média do grupo).</summary>
    public record Jogador(Guid UsuarioId, Posicao? Posicao, decimal? Nota);

    /// <summary>Os ids por time, com diferença de no máximo 1 jogador entre eles. Precisa de ao menos um jogador por time.</summary>
    public static Guid[][] Sortear(IReadOnlyCollection<Jogador> jogadores, int quantidade, Random aleatorio)
    {
        var mediaDoGrupo = jogadores.Average(j => j.Nota) ?? 0;
        var melhor = Enumerable.Range(0, Tentativas)
            .Select(_ => Distribuir(jogadores, quantidade, mediaDoGrupo, aleatorio))
            .MinBy(times => times.Max(t => t.Media) - times.Min(t => t.Media))!;
        return [.. melhor.Select(t => t.Jogadores.Select(j => j.UsuarioId).ToArray())];
    }

    /// <summary>
    /// Uma posição por vez, na ordem do enum (GOL é a primeira). Cada jogador vai para um time com lugar, de preferência o que tem
    /// menos gente da posição dele e, no empate, o que soma menos nota.
    /// </summary>
    private static List<Time> Distribuir(IReadOnlyCollection<Jogador> jogadores, int quantidade, decimal mediaDoGrupo, Random aleatorio)
    {
        var (minimo, comUmAMais) = Math.DivRem(jogadores.Count, quantidade);
        var times = Enumerable.Range(0, quantidade).Select(_ => new Time(mediaDoGrupo)).ToList();
        foreach (var jogador in jogadores.OrderBy(j => j.Posicao is null).ThenBy(j => j.Posicao).ThenBy(_ => aleatorio.Next()))
        {
            var cabeUmAMais = times.Count(t => t.Jogadores.Count > minimo) < comUmAMais;
            times.Where(t => t.Jogadores.Count < minimo || (t.Jogadores.Count == minimo && cabeUmAMais))
                .OrderBy(t => t.Jogadores.Count(j => j.Posicao == jogador.Posicao))
                .ThenBy(t => t.Soma)
                .ThenBy(_ => aleatorio.Next())
                .First()
                .Jogadores.Add(jogador);
        }
        return times;
    }

    private sealed class Time(decimal mediaDoGrupo)
    {
        public List<Jogador> Jogadores { get; } = [];
        public decimal Soma => Jogadores.Sum(j => j.Nota ?? mediaDoGrupo);
        public decimal Media => Soma / Jogadores.Count;
    }
}

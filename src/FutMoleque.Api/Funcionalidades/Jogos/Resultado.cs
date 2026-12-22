using FutMoleque.Api.Funcionalidades.Contas;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Cálculo do resultado publicado (Issue #58), sem banco: nota da partida, rankings e destaques.
/// Empate em qualquer lista: maior nota (sem nota fica atrás), depois a nota exata e o nome.
/// </summary>
public static class Resultado
{
    // Os números da nota com estatísticas (NotaComEstatisticas), todos aqui.
    private const decimal FatorDasEstrelas = 1.2m;
    /// <summary>O bônus se aproxima deste valor e nunca chega nele.</summary>
    private const decimal BonusMaximo = 4m;
    private const decimal PesoDoGol = 1.3m;
    private const decimal PesoDaDefesa = 1m;
    private const decimal PesoDaAssistencia = 0.75m;
    private const decimal PesoDoDesarme = 0.75m;
    /// <summary>Quantos pontos dão metade do bônus máximo: quanto maior, mais devagar ele cresce.</summary>
    private const decimal MeioBonus = 3m;
    private const decimal PunicaoDeQuemNaoVotou = 1.75m;

    /// <summary>Um participante com as estatísticas e a nota da partida (nula sem notas recebidas).</summary>
    public record Participante(
        Guid UsuarioId, string Nome, Posicao? Posicao, Estatisticas Estatisticas, decimal? Nota, string NomeCompleto, DateTimeOffset? FotoAtualizadaEm,
        bool SemConta = false, CategoriaDaCartinha? CartaBase = null, decimal? NotaExata = null);

    /// <summary>A nota que aparece e o valor sem teto, piso e arredondamento, que só desempata.</summary>
    public record NotaDaPartida(decimal Final, decimal Exata);

    /// <summary>
    /// Só as estrelas: a média das recebidas x 2, de 1 a 10, com uma casa. Sem estrelas: nula. Vale para o sorteio dos times e para as
    /// partidas que terminaram antes da nota com estatísticas.
    /// </summary>
    public static decimal? Nota(decimal somaDasEstrelas, int quantidade) =>
        quantidade == 0 ? null : UmaCasa(somaDasEstrelas * 2m / quantidade);

    /// <summary>
    /// A nota da partida (Issue #93): as estrelas x FatorDasEstrelas mais o bônus das estatísticas (sempre menor que BonusMaximo), até 10, menos a punição de quem
    /// não votou, no mínimo 1. Sem estrelas: nula. Só a nota final sai nas respostas.
    /// </summary>
    public static NotaDaPartida? NotaComEstatisticas(decimal somaDasEstrelas, int quantidade, Estatisticas estatisticas, bool naoVotou)
    {
        if (quantidade == 0)
            return null;
        var pontos = estatisticas.Gols * PesoDoGol + estatisticas.Defesas * PesoDaDefesa
            + estatisticas.Assistencias * PesoDaAssistencia + estatisticas.Desarmes * PesoDoDesarme;
        var semTeto = somaDasEstrelas * FatorDasEstrelas / quantidade + BonusMaximo * pontos / (pontos + MeioBonus);
        var punicao = naoVotou ? PunicaoDeQuemNaoVotou : 0m;
        return new(UmaCasa(Math.Max(1m, Math.Min(10m, semTeto) - punicao)), semTeto - punicao);
    }

    private static decimal UmaCasa(decimal valor) => Math.Round(valor, 1, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Junta as partidas do ano (ou do mês), uma linha por jogador: a nota é a média das notas das partidas em que ele teve nota (uma casa) e
    /// as estatísticas somam.
    /// </summary>
    public static IReadOnlyCollection<Participante> DoAno(IEnumerable<IReadOnlyCollection<Participante>> partidas) =>
    [
        .. partidas.SelectMany(p => p).GroupBy(p => p.UsuarioId).Select(dele => dele.First() with
        {
            Estatisticas = new Estatisticas(
                dele.Sum(p => p.Estatisticas.Gols), dele.Sum(p => p.Estatisticas.Assistencias),
                dele.Sum(p => p.Estatisticas.Defesas), dele.Sum(p => p.Estatisticas.Desarmes)),
            Nota = dele.Average(p => p.Nota) is { } media ? UmaCasa(media) : null,
            NotaExata = null,
        }),
    ];

    /// <summary>Nota só com quem recebeu nota; gols, assistências, defesas e desarmes com todos.</summary>
    public static Rankings Rankings(IReadOnlyCollection<Participante> participantes) => new(
        Ranking(participantes.Where(p => p.Nota is not null), p => p.Nota!.Value),
        Ranking(participantes, p => p.Estatisticas.Gols),
        Ranking(participantes, p => p.Estatisticas.Assistencias),
        Ranking(participantes, p => p.Estatisticas.Defesas),
        Ranking(participantes, p => p.Estatisticas.Desarmes));

    /// <summary>
    /// O 1º de cada lista (estatística zerada não tem destaque). Bola Bucha: o último da nota, só com 3 ou mais notas
    /// e nunca o melhor da partida.
    /// </summary>
    public static Destaques Destaques(Rankings rankings)
    {
        var melhor = rankings.Nota.FirstOrDefault();
        var pior = rankings.Nota.Length >= 3 ? rankings.Nota[^1] : null;
        return new Destaques(
            Destaque(melhor),
            PrimeiroComValor(rankings.Gols),
            PrimeiroComValor(rankings.Assistencias),
            PrimeiroComValor(rankings.Defesas),
            PrimeiroComValor(rankings.Desarmes),
            pior is not null && pior.UsuarioId != melhor!.UsuarioId ? Destaque(pior) : null);
    }

    private static LinhaDoRanking[] Ranking(IEnumerable<Participante> participantes, Func<Participante, decimal> valor) =>
    [
        .. participantes
            .OrderByDescending(valor)
            .ThenByDescending(p => p.Nota ?? decimal.MinValue)
            .ThenByDescending(p => p.NotaExata ?? decimal.MinValue)
            .ThenBy(p => p.Nome, StringComparer.CurrentCultureIgnoreCase)
            .Select((p, i) => new LinhaDoRanking(i + 1, p.UsuarioId, p.Nome, p.Posicao, valor(p), p.NomeCompleto, p.FotoAtualizadaEm, p.SemConta, p.CartaBase)),
    ];

    private static Destaque? PrimeiroComValor(LinhaDoRanking[] ranking) =>
        ranking.FirstOrDefault() is { Valor: > 0 } primeiro ? Destaque(primeiro) : null;

    private static Destaque? Destaque(LinhaDoRanking? linha) =>
        linha is null ? null : new Destaque(
            linha.UsuarioId, linha.Nome, linha.Valor, linha.NomeCompleto, linha.PosicaoEmCampo, linha.FotoAtualizadaEm, linha.SemConta, linha.CartaBase);
}

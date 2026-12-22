using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Funcionalidades.Jogos;

namespace FutMoleque.Api.Testes;

/// <summary>Sorteio dos times (Issue #72), sem banco e com semente fixa: tamanhos, posições, equilíbrio e variação.</summary>
public class SorteioDeTimesTestes
{
    private static SorteioDeTimes.Jogador Jogador(Posicao? posicao, decimal? nota = null) => new(Guid.NewGuid(), posicao, nota);

    private static SorteioDeTimes.Jogador[] Varios(Posicao? posicao, int quantos) => [.. Enumerable.Range(0, quantos).Select(_ => Jogador(posicao))];

    public static TheoryData<int, int> Combinacoes()
    {
        var combinacoes = new TheoryData<int, int>();
        for (var times = 2; times <= Jogo.MaximoDeTimes; times++)
            for (var jogadores = times; jogadores <= 23; jogadores++)
                combinacoes.Add(jogadores, times);
        return combinacoes;
    }

    [Theory]
    [MemberData(nameof(Combinacoes))]
    public void Todos_entram_uma_vez_e_os_tamanhos_diferem_de_no_maximo_1(int quantos, int quantidade)
    {
        var aleatorio = new Random(quantos * 10 + quantidade);
        SorteioDeTimes.Jogador[] jogadores = [.. Enumerable.Range(0, quantos)
            .Select(i => Jogador(i % 7 == 6 ? null : (Posicao)(i % 6), i % 3 == 0 ? null : aleatorio.Next(20, 101) / 10m))];

        var times = SorteioDeTimes.Sortear(jogadores, quantidade, aleatorio);

        Assert.Equal(quantidade, times.Length);
        Assert.Equal(jogadores.Select(j => j.UsuarioId).Order(), times.SelectMany(t => t).Order());
        Assert.InRange(times.Max(t => t.Length) - times.Min(t => t.Length), 0, 1);
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    [InlineData(3, 2)]
    [InlineData(5, 3)]
    [InlineData(2, 4)]
    public void Goleiros_ficam_espalhados(int goleiros, int quantidade)
    {
        var aleatorio = new Random(7);
        for (var vez = 0; vez < 30; vez++)
        {
            var doGol = Varios(Posicao.GOL, goleiros);
            var times = SorteioDeTimes.Sortear([.. Varios(Posicao.ATA, 9), .. doGol, .. Varios(Posicao.ZAG, 4)], quantidade, aleatorio);
            var porTime = times.Select(t => t.Count(id => doGol.Any(g => g.UsuarioId == id))).ToList();
            Assert.InRange(porTime.Max() - porTime.Min(), 0, 1);
        }
    }

    [Fact]
    public void Equilibra_pelas_notas()
    {
        // 4 craques e 4 pernas de pau na mesma posição: cada time fica com 2 de cada.
        var craques = Enumerable.Range(0, 4).Select(_ => Jogador(Posicao.MEI, 9m)).ToList();
        var outros = Enumerable.Range(0, 4).Select(_ => Jogador(Posicao.MEI, 3m)).ToList();
        for (var semente = 0; semente < 20; semente++)
            Assert.All(SorteioDeTimes.Sortear([.. craques, .. outros], 2, new Random(semente)),
                time => Assert.Equal(2, time.Count(id => craques.Any(c => c.UsuarioId == id))));
    }

    [Fact]
    public void Mesma_semente_repete_e_sortear_de_novo_muda()
    {
        SorteioDeTimes.Jogador[] jogadores = [.. Enumerable.Range(0, 12).Select(i => Jogador((Posicao)(i % 6), 5 + i * 0.3m))];
        Assert.Equal(SorteioDeTimes.Sortear(jogadores, 2, new Random(1)), SorteioDeTimes.Sortear(jogadores, 2, new Random(1)));

        var aleatorio = new Random(1);
        var sorteios = Enumerable.Range(0, 10)
            .Select(_ => string.Join('|', SorteioDeTimes.Sortear(jogadores, 2, aleatorio).Select(t => string.Join(',', t.Order())).Order()))
            .Distinct().Count();
        Assert.True(sorteios > 1, "Sortear de novo precisa mudar os times.");
    }
}

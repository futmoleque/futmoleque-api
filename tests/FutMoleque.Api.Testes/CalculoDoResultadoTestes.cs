using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Funcionalidades.Jogos;

namespace FutMoleque.Api.Testes;

/// <summary>Cálculo do resultado (Issue #58), sem banco: médias, empates e destaques.</summary>
public class CalculoDoResultadoTestes
{
    [Theory]
    [InlineData(9, 2, "9.0")]     // 4 e 5 estrelas
    [InlineData(14, 3, "9.3")]    // 28 / 3 = 9,333
    [InlineData(25, 8, "6.3")]    // 6,25: arredonda para cima, não para o par
    [InlineData(1, 1, "2.0")]
    [InlineData(5, 1, "10.0")]
    public void Nota_e_a_media_das_estrelas_x_2_com_uma_casa(int soma, int quantidade, string esperada) =>
        Assert.Equal(decimal.Parse(esperada, System.Globalization.CultureInfo.InvariantCulture), Resultado.Nota(soma, quantidade));

    [Fact]
    public void Sem_notas_a_nota_e_nula() => Assert.Null(Resultado.Nota(0, 0));

    [Fact]
    public void Empate_vai_para_a_maior_nota_sem_nota_atras_e_depois_o_nome()
    {
        var rankings = Resultado.Rankings(
        [
            Jogador("Bruno", gols: 1, nota: null),
            Jogador("Ana", gols: 1, nota: null),
            Jogador("Caio", gols: 1, nota: 7.0m),
            Jogador("Davi", gols: 3, nota: 4.0m),
            Jogador("Edu", gols: 1, nota: 7.0m),
        ]);

        Assert.Equal(["Davi", "Caio", "Edu", "Ana", "Bruno"], rankings.Gols.Select(l => l.Nome));
        Assert.Equal([1, 2, 3, 4, 5], rankings.Gols.Select(l => l.Posicao));
        Assert.Equal(["Caio", "Edu", "Davi"], rankings.Nota.Select(l => l.Nome));
        Assert.Equal([7.0m, 7.0m, 4.0m], rankings.Nota.Select(l => l.Valor));
    }

    [Fact]
    public void Destaques_ficam_nulos_com_estatistica_zerada_e_bola_bucha_so_com_3_notas()
    {
        var comDuas = Resultado.Destaques(Resultado.Rankings([Jogador("Ana", 0, 8.0m), Jogador("Bia", 0, 6.0m), Jogador("Cris", 0, null)]));
        Assert.Equal(("Ana", (string?)null, (string?)null), (comDuas.MelhorDaPartida!.Nome, comDuas.Artilheiro?.Nome, comDuas.BolaBucha?.Nome));

        var comTres = Resultado.Destaques(Resultado.Rankings([Jogador("Ana", 2, 8.0m), Jogador("Bia", 0, 6.0m), Jogador("Cris", 0, 6.0m)]));
        Assert.Equal(("Ana", "Ana", "Cris"), (comTres.MelhorDaPartida!.Nome, comTres.Artilheiro!.Nome, comTres.BolaBucha!.Nome));
        Assert.Equal(6.0m, comTres.BolaBucha.Valor);
        Assert.Null(comTres.Garcom);
    }

    private static Resultado.Participante Jogador(string nome, int gols, decimal? nota) =>
        new(Guid.NewGuid(), nome, Posicao.MEI, new Estatisticas(gols, 0, 0, 0), nota, nome, null);
}

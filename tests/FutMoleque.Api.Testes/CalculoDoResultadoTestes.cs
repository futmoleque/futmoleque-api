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

    [Theory]
    [InlineData(4, 1, 3, 1, 0, 0, false, "7.2")]        // o exemplo da proposta: 4,8 + 4 x 4,65 / 7,65
    [InlineData(4, 1, 3, 1, 0, 0, true, "5.5")]         // o mesmo, sem votar: 5,48
    [InlineData(4, 1, 0, 0, 0, 0, false, "4.8")]
    [InlineData(4, 1, 1, 0, 0, 0, false, "6.0")]        // gol 1,3
    [InlineData(4, 1, 0, 2, 0, 0, false, "6.1")]        // assistência 0,75
    [InlineData(4, 1, 0, 0, 3, 0, false, "6.8")]        // defesa 1,0
    [InlineData(4, 1, 0, 0, 0, 1, false, "5.6")]        // desarme 0,75
    [InlineData(5, 2, 0, 0, 0, 8, false, "5.7")]        // 2,5 estrelas com 8 desarmes passam 4,0 com 1
    [InlineData(5, 2, 0, 0, 0, 7, false, "5.5")]        // com 7, não
    [InlineData(2, 1, 10, 5, 0, 3, false, "5.9")]
    [InlineData(5, 1, 30, 30, 30, 30, false, "9.9")]    // o máximo de tudo
    [InlineData(5, 1, 30, 30, 30, 30, true, "8.1")]
    [InlineData(1, 1, 0, 0, 0, 0, true, "1.0")]         // piso
    public void Nota_com_estatisticas_soma_o_bonus_e_pune_quem_nao_votou(
        int soma, int quantidade, int gols, int assistencias, int defesas, int desarmes, bool naoVotou, string esperada) =>
        Assert.Equal(
            decimal.Parse(esperada, System.Globalization.CultureInfo.InvariantCulture),
            Resultado.NotaComEstatisticas(soma, quantidade, new Estatisticas(gols, assistencias, defesas, desarmes), naoVotou)!.Final);

    [Fact]
    public void Sem_estrelas_as_estatisticas_nao_dao_nota() =>
        Assert.Null(Resultado.NotaComEstatisticas(0, 0, new Estatisticas(5, 0, 0, 0), naoVotou: true));

    [Fact]
    public void Empate_na_nota_vai_para_o_maior_valor_sem_teto_piso_e_arredondamento()
    {
        var rankings = Resultado.Rankings(
        [
            ComEstrelas("Ana", 5, gols: 29), ComEstrelas("Bia", 5, gols: 30), ComEstrelas("Caio", 5, gols: 30),
            ComEstrelas("Davi", 1, gols: 0, naoVotou: true), ComEstrelas("Edu", 1, gols: 1, naoVotou: true),
        ]);

        Assert.Equal(["Bia", "Caio", "Ana", "Edu", "Davi"], rankings.Nota.Select(l => l.Nome));
        Assert.Equal([9.7m, 9.7m, 9.7m, 1m, 1m], rankings.Nota.Select(l => l.Valor));
    }

    private static Resultado.Participante ComEstrelas(string nome, int estrelas, int gols, bool naoVotou = false)
    {
        var nota = Resultado.NotaComEstatisticas(estrelas, 1, new Estatisticas(gols, 0, 0, 0), naoVotou)!;
        return Jogador(nome, gols, nota.Final) with { NotaExata = nota.Exata };
    }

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

using FutMoleque.Api.Funcionalidades.Jogos;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Testes;

/// <summary>Nota da partida com estatísticas e punição para quem não votou (Issue #93), da votação ao resultado.</summary>
public class NotaComEstatisticasTestes(FabricaComRelogio fabrica) : TestesDaPartida(fabrica)
{
    /// <summary>a e b votam em todos; c dá uma nota só. b e c: 4 estrelas, 3 gols e 1 assistência.</summary>
    private async Task<(JogoResposta Jogo, JogadorDeTeste A, JogadorDeTeste B, JogadorDeTeste C)> PartidaVotada()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(3);
        confirmados = await NaVotacao(jogo.Id, jogo.Fim.AddMinutes(5), confirmados);
        var (a, b, c) = (confirmados[0], confirmados[1], confirmados[2]);
        await Avaliar(jogo, a, (b, 4), (c, 4));
        await Ler<AvaliacaoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/avaliacao", b, Corpo(Numeros(gols: 3, assistencias: 1), (a, 3), (c, 4)));
        await Ler<AvaliacaoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/avaliacao", c, Corpo(Numeros(gols: 3, assistencias: 1), (b, 4)));
        return (jogo, a, b, c);
    }

    private static Dictionary<Guid, decimal> Notas(ResultadoResposta resultado) => resultado.Rankings.Nota.ToDictionary(l => l.UsuarioId, l => l.Valor);

    [Fact]
    public async Task Estatisticas_somam_e_quem_nao_deu_nota_a_todos_perde_pontos()
    {
        var (jogo, a, b, c) = await PartidaVotada();

        var notas = Notas(await Publicar(jogo.Id, a));

        Assert.Equal((6.0m, 8.6m, 6.9m), (notas[a.Id], notas[b.Id], notas[c.Id]));
    }

    [Fact]
    public async Task Partida_de_antes_da_regra_fica_so_com_as_estrelas()
    {
        var (jogo, a, b, c) = await PartidaVotada();
        await Banco(db => db.Jogos.Where(j => j.Id == jogo.Id)
            .ExecuteUpdateAsync(j => j.SetProperty(x => x.NotaComEstatisticas, false), Cancelamento));

        var notas = Notas(await Publicar(jogo.Id, a));

        Assert.Equal((6.0m, 8.0m, 8.0m), (notas[a.Id], notas[b.Id], notas[c.Id]));
    }
}

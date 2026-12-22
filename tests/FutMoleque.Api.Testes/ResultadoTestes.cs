using System.Net;
using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Funcionalidades.Jogos;

namespace FutMoleque.Api.Testes;

/// <summary>Resultado publicado (Issue #58): notas, rankings, destaques e números da partida.</summary>
public class ResultadoTestes(FabricaComRelogio fabrica) : TestesDaPartida(fabrica)
{
    /// <summary>Destaque como a API devolve para um NovoJogador (sem foto).</summary>
    private static Destaque Destaque(JogadorDeTeste jogador, decimal valor) => new(jogador.Id, jogador.Nome, valor, "Jogador de Teste", Posicao.MEI, null, false, CategoriaDaCartinha.Bronze);

    [Fact]
    public async Task Resultado_com_medias_rankings_destaques_e_numeros()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(4);
        var naoVai = await Convidado(jogo, RespostaDePresenca.NaoVou);
        var pendente = await Convidado(jogo);
        var estranho = await NovoJogador();
        var tokens = await Andar(jogo.Fim.AddMinutes(10), [.. confirmados, naoVai, pendente, estranho]);
        var (p1, p2, p3, p4) = (tokens[0], tokens[1], tokens[2], tokens[3]);
        (naoVai, pendente, estranho) = (tokens[4], tokens[5], tokens[6]);
        var rota = $"/jogos/{jogo.Id}";

        // p1 (organizador) e p2 avaliam todos; p3 deixa p4 sem nota; p4 não manda.
        await Avaliar(jogo, p1, (p2, 4), (p3, 5), (p4, 1));
        await Avaliar(jogo, p2, (p1, 5), (p3, 5), (p4, 2));
        await Ler<AvaliacaoResposta>(HttpMethod.Put, $"{rota}/avaliacao", p3, Corpo(Numeros(gols: 2), (p1, 4), (p2, 5)));
        await Ler<EstatisticaDoJogador[]>(HttpMethod.Put, $"{rota}/estatisticas/{p2.Id}", p1, Numeros(gols: 2, desarmes: 0));
        await Ler<EstatisticaDoJogador[]>(HttpMethod.Put, $"{rota}/estatisticas/{p4.Id}", p1, Numeros(defesas: 1));
        var resultado = await Ler<ResultadoResposta>(HttpMethod.Post, $"{rota}/ranking/publicar", p1);

        // Notas: p1 (5, 4) = 9,0; p2 (4, 5) = 9,0; p3 (5, 5) = 10,0; p4 (1, 2) = 3,0. Empate em 9,0: por nome.
        var empatados = new[] { p1, p2 }.OrderBy(j => j.Nome, StringComparer.CurrentCultureIgnoreCase).ToArray();
        Assert.Equal(
            [(1, p3.Id, 10.0m), (2, empatados[0].Id, 9.0m), (3, empatados[1].Id, 9.0m), (4, p4.Id, 3.0m)],
            resultado.Rankings.Nota.Select(l => (l.Posicao, l.UsuarioId, l.Valor)));
        Assert.Equal(Posicao.MEI, resultado.Rankings.Nota[0].PosicaoEmCampo);
        Assert.Equal(p3.Nome, resultado.Rankings.Nota[0].Nome);
        // Gols: p2 e p3 com 2; p3 tem a nota maior. Os outros com 0, também na lista.
        Assert.Equal([p3.Id, p2.Id], resultado.Rankings.Gols.Take(2).Select(l => l.UsuarioId));
        Assert.Equal(4, resultado.Rankings.Gols.Length);
        Assert.Equal([1, 2, 3, 4], resultado.Rankings.Desarmes.Select(l => l.Posicao));
        Assert.Equal(resultado.Rankings.Nota.Select(l => l.UsuarioId), resultado.Rankings.Desarmes.Select(l => l.UsuarioId));

        Assert.Equal(new Destaques(
            Destaque(p3, 10.0m), Destaque(p3, 2), null, Destaque(p4, 1), null,
            Destaque(p4, 3.0m)), resultado.Destaques);

        Assert.Equal((2, 4, 1), (resultado.Avaliacoes, resultado.Participantes, resultado.NaoForam));
        Assert.Equal(new[] { p3.Nome, p4.Nome }.Order(StringComparer.CurrentCultureIgnoreCase), resultado.QuemNaoAvaliou);
        Assert.Equal(9.0m, resultado.MeuResultado!.Nota);
        Assert.Equal(new Estatisticas(0, 0, 0, 0), resultado.MeuResultado.Estatisticas);

        var doP4 = await Ler<ResultadoResposta>(HttpMethod.Get, $"{rota}/resultado", p4);
        Assert.Equal(new MeuResultado(3.0m, new Estatisticas(0, 0, 1, 0)), doP4.MeuResultado);
        Assert.Null((await Ler<ResultadoResposta>(HttpMethod.Get, $"{rota}/resultado", naoVai)).MeuResultado);
        Assert.Null((await Ler<ResultadoResposta>(HttpMethod.Get, $"{rota}/resultado", pendente)).MeuResultado);
        Assert.Equal(HttpStatusCode.NotFound, await Status(HttpMethod.Get, $"{rota}/resultado", estranho));
    }

    [Fact]
    public async Task Sem_nota_fica_fora_do_ranking_da_nota_e_sem_bola_bucha_com_menos_de_3()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(3);
        confirmados = await Andar(jogo.Fim.AddMinutes(10), confirmados);
        var (a, b, c) = (confirmados[0], confirmados[1], confirmados[2]);
        await Avaliar(jogo, b, (a, 5), (c, 3));

        var resultado = await Ler<ResultadoResposta>(HttpMethod.Post, $"/jogos/{jogo.Id}/ranking/publicar", a);

        Assert.Equal([a.Id, c.Id], resultado.Rankings.Nota.Select(l => l.UsuarioId));
        Assert.Equal(Destaque(a, 10.0m), resultado.Destaques.MelhorDaPartida);
        Assert.Null(resultado.Destaques.BolaBucha);
        Assert.Null(resultado.Destaques.Artilheiro);
        Assert.Null((await Ler<ResultadoResposta>(HttpMethod.Get, $"/jogos/{jogo.Id}/resultado", b)).MeuResultado!.Nota);
        Assert.Equal(3, resultado.Rankings.Gols.Length);
    }

    [Fact]
    public async Task Sem_nenhuma_nota_nao_tem_melhor_da_partida()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        var organizador = (await Andar(jogo.Fim.AddHours(25), confirmados[0]))[0];

        var resultado = await Ler<ResultadoResposta>(HttpMethod.Get, $"/jogos/{jogo.Id}/resultado", organizador);

        Assert.Empty(resultado.Rankings.Nota);
        Assert.Equal(new Destaques(null, null, null, null, null, null), resultado.Destaques);
        Assert.Equal((0, 2), (resultado.Avaliacoes, resultado.Participantes));
    }
}

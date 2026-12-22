using System.Net;
using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Funcionalidades.Jogos;

namespace FutMoleque.Api.Testes;

/// <summary>Do apito final à votação (Issue #80): lançamento das estatísticas, quem marca o quê em cada fase e quando dá para finalizar.</summary>
public class LancamentoTestes(FabricaComRelogio fabrica) : TestesDaPartida(fabrica)
{
    private static readonly TimeSpan UmSegundo = TimeSpan.FromSeconds(1);

    [Fact]
    public async Task Sem_ninguem_finalizar_a_votacao_abre_em_1h30_e_o_ranking_sai_24_h_depois()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        var (abre, sai) = (jogo.Fim.AddMinutes(90), jogo.Fim.AddMinutes(90).AddHours(24));
        async Task Conferir(DateTimeOffset instante, AvaliacaoDoJogo esperada)
        {
            confirmados = await Andar(instante, confirmados);
            var visto = await Ler<JogoResposta>(HttpMethod.Get, $"/jogos/{jogo.Id}", confirmados[1]);
            Assert.Equal(esperada, visto.Avaliacao);
            // A mesma fase nas consultas em SQL: o cartão das próximas peladas.
            Assert.Equal(esperada, (await Cartao(confirmados[1]))!.Avaliacao);
        }

        await Conferir(jogo.Fim, new(FaseDaAvaliacao.Lancamento, abre, null, null));
        await Conferir(abre - UmSegundo, new(FaseDaAvaliacao.Lancamento, abre, null, null));
        await Conferir(abre, new(FaseDaAvaliacao.Aberta, abre, sai, null));
        await Conferir(sai - UmSegundo, new(FaseDaAvaliacao.Aberta, abre, sai, null));
        await Conferir(sai, new(FaseDaAvaliacao.Publicada, abre, sai, sai));
        await Conferir(sai.AddHours(24) - UmSegundo, new(FaseDaAvaliacao.Publicada, abre, sai, sai));
        confirmados = await Andar(sai.AddHours(24), confirmados);
        Assert.Null(await Cartao(confirmados[1]));
    }

    [Fact]
    public async Task Admin_finaliza_as_estatisticas_e_a_votacao_abre_na_hora_por_24_h()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        var estranho = await NovoJogador();
        var rota = $"/jogos/{jogo.Id}/estatisticas/finalizar";
        var todos = await Andar(jogo.Fim - UmSegundo, [.. confirmados, estranho]);
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Post, rota, todos[0]));

        var agora = jogo.Fim.AddMinutes(20);
        todos = await Andar(agora, todos);
        Assert.Equal(HttpStatusCode.Forbidden, await Status(HttpMethod.Post, rota, todos[1]));
        Assert.Equal(HttpStatusCode.NotFound, await Status(HttpMethod.Post, rota, todos[2]));
        Assert.Equal(HttpStatusCode.Conflict, (await EnviarAvaliacao(jogo, todos[1], (todos[0], 4))).StatusCode);
        var aberta = await Ler<AvaliacaoResposta>(HttpMethod.Post, rota, todos[0]);

        Assert.Equal((FaseDaAvaliacao.Aberta, agora, agora.AddHours(24)), (aberta.Fase, aberta.VotacaoAbreEm, aberta.TerminaEm!.Value));
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Post, rota, todos[0]));
        await Avaliar(jogo, todos[1], (todos[0], 4));

        todos = await Andar(agora.AddHours(24) - UmSegundo, todos);
        Assert.Equal(FaseDaAvaliacao.Aberta, (await Cartao(todos[1]))!.Avaliacao.Fase);
        todos = await Andar(agora.AddHours(24), todos);
        Assert.Equal((FaseDaAvaliacao.Publicada, agora.AddHours(24)), await Cartao(todos[1]) is { } cartao ? (cartao.Avaliacao.Fase, cartao.Avaliacao.PublicadaEm!.Value) : default);
        Assert.Equal(agora.AddHours(24), (await Ler<ResultadoResposta>(HttpMethod.Get, $"/jogos/{jogo.Id}/resultado", todos[1])).PublicadaEm);
    }

    [Fact]
    public async Task Jogo_cancelado_nao_tem_lancamento()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(1);
        Assert.Equal(HttpStatusCode.NoContent, await Status(HttpMethod.Post, $"/jogos/{jogo.Id}/cancelar", confirmados[0]));

        confirmados = await Andar(jogo.Fim.AddMinutes(1), confirmados);

        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Post, $"/jogos/{jogo.Id}/estatisticas/finalizar", confirmados[0]));
    }

    [Fact]
    public async Task Jogador_marca_so_as_proprias_com_o_jogo_rolando_e_na_votacao()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        var pendente = await Convidado(jogo);
        var todos = await Andar(jogo.Inicio - UmSegundo, [.. confirmados, pendente]);
        string Rota(JogadorDeTeste de) => $"/jogos/{jogo.Id}/estatisticas/{de.Id}";
        async Task Conferir(DateTimeOffset instante, HttpStatusCode doJogador, HttpStatusCode doAdmin)
        {
            todos = await Andar(instante, todos);
            Assert.Equal(doJogador, await Status(HttpMethod.Put, Rota(todos[1]), todos[1], Numeros(gols: 2)));
            Assert.Equal(doAdmin, await Status(HttpMethod.Put, Rota(todos[1]), todos[0], Numeros(gols: 1)));
            Assert.Equal(HttpStatusCode.Forbidden, await Status(HttpMethod.Put, Rota(todos[0]), todos[1], Numeros(gols: 9)));
        }

        await Conferir(jogo.Inicio - UmSegundo, HttpStatusCode.Conflict, HttpStatusCode.Conflict);
        await Conferir(jogo.Inicio, HttpStatusCode.OK, HttpStatusCode.OK);
        Assert.Equal(HttpStatusCode.BadRequest, await Status(HttpMethod.Put, Rota(todos[2]), todos[2], Numeros(gols: 1))); // não confirmou
        await Conferir(jogo.Fim - UmSegundo, HttpStatusCode.OK, HttpStatusCode.OK);
        await Conferir(jogo.Fim, HttpStatusCode.Conflict, HttpStatusCode.OK);
        await Conferir(jogo.Fim.AddMinutes(90) - UmSegundo, HttpStatusCode.Conflict, HttpStatusCode.OK);
        await Conferir(jogo.Fim.AddMinutes(90), HttpStatusCode.OK, HttpStatusCode.OK);

        // O admin lançou 1 gol; o jogador corrige o dele, para mais ou para menos, e o do admin fica como estava.
        var sumula = await Ler<EstatisticaDoJogador[]>(HttpMethod.Put, Rota(todos[1]), todos[1], Numeros(assistencias: 3));
        Assert.Equal((0, 3), sumula.Single(l => l.UsuarioId == todos[1].Id) is var minha ? (minha.Gols, minha.Assistencias) : default);
        Assert.Equal(0, sumula.Single(l => l.UsuarioId == todos[0].Id).Gols);

        await Avaliar(jogo, todos[0], (todos[1], 4));
        await Avaliar(jogo, todos[1], (todos[0], 4));
        await Ler<AvaliacaoResposta>(HttpMethod.Post, $"/jogos/{jogo.Id}/avaliacao/encerrar", todos[0]);
        await Conferir(Relogio.Agora, HttpStatusCode.Conflict, HttpStatusCode.OK);
        await Ler<ResultadoResposta>(HttpMethod.Post, $"/jogos/{jogo.Id}/ranking/publicar", todos[0]);
        await Conferir(Relogio.Agora, HttpStatusCode.Conflict, HttpStatusCode.Conflict);
    }

    [Theory]
    [InlineData("avaliacao/encerrar")]
    [InlineData("ranking/publicar")]
    public async Task Admin_so_finaliza_a_votacao_quando_todos_com_conta_votaram(string acao)
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(3);
        var rota = $"/jogos/{jogo.Id}/{acao}";
        confirmados = await Andar(jogo.Inicio.AddMinutes(5), confirmados);
        var comSemConta = await Ler<JogoResposta>(HttpMethod.Post, $"/jogos/{jogo.Id}/sem-conta", confirmados[0], new JogadorSemContaRequisicao("Zé", Posicao.ATA));
        var ze = new JogadorDeTeste(comSemConta.Jogadores.Single(j => j.SemConta).Id, "Zé", ""); // recebe nota, mas não vota nem trava
        Task<AvaliacaoResposta> Votar(JogadorDeTeste quem) =>
            Avaliar(jogo, quem, [.. confirmados.Append(ze).Where(j => j.Id != quem.Id).Select(j => (j, 4))]);

        confirmados = await Andar(jogo.Fim, confirmados);
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Post, rota, confirmados[0])); // no lançamento
        Assert.False((await VerAvaliacao(jogo, confirmados[0])).PodeEncerrar);

        confirmados = await Andar(jogo.Fim.AddMinutes(90), confirmados);
        await Votar(confirmados[0]);
        var faltando = await Votar(confirmados[1]);
        Assert.Equal((2, 3), (faltando.Avaliacoes, faltando.Avaliadores));
        Assert.False((await VerAvaliacao(jogo, confirmados[0])).PodeEncerrar);
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Post, rota, confirmados[0]));

        Assert.False((await Votar(confirmados[2])).PodeEncerrar); // todos votaram, mas não é admin
        Assert.True((await VerAvaliacao(jogo, confirmados[0])).PodeEncerrar);
        Assert.Equal(HttpStatusCode.OK, await Status(HttpMethod.Post, rota, confirmados[0]));
    }

    [Fact]
    public async Task Quem_disse_que_nao_foi_nao_trava_a_votacao()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        confirmados = await Andar(jogo.Fim.AddMinutes(90), confirmados);
        await Avaliar(jogo, confirmados[0], (confirmados[1], 4));
        Assert.False((await VerAvaliacao(jogo, confirmados[0])).PodeEncerrar);

        Assert.Equal(HttpStatusCode.OK, await Status(HttpMethod.Post, $"/jogos/{jogo.Id}/avaliacao/nao-fui", confirmados[1]));

        Assert.True((await VerAvaliacao(jogo, confirmados[0])).PodeEncerrar);
    }

    private async Task<JogoResumo?> Cartao(JogadorDeTeste quem) =>
        (await Ler<JogoResumo[]>(HttpMethod.Get, "/jogos/proximos", quem)).SingleOrDefault(j => j.Situacao == SituacaoDoJogo.Finalizado);
}

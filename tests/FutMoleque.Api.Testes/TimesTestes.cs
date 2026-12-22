using System.Net;
using System.Text.Json;
using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Funcionalidades.Jogos;

namespace FutMoleque.Api.Testes;

/// <summary>Separar times (Issue #72): sortear sem gravar, salvar, quem vê e quem perde o time.</summary>
public class TimesTestes(FabricaComRelogio fabrica) : TestesDaPartida(fabrica)
{
    private static TimesRequisicao CorpoDosTimes(params JogadorDeTeste[][] times) =>
        new([.. times.Select(t => new TimeRequisicao([.. t.Select(j => j.Id)]))]);

    private Task<JogoResposta> Salvar(JogoResposta jogo, JogadorDeTeste admin, params JogadorDeTeste[][] times) =>
        Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/times", admin, CorpoDosTimes(times));

    private Task<JogoResposta> Ver(JogoResposta jogo, JogadorDeTeste quem) => Ler<JogoResposta>(HttpMethod.Get, $"/jogos/{jogo.Id}", quem);

    private static int? TimeDe(JogoResposta jogo, JogadorDeTeste jogador) => jogo.Jogadores.Single(j => j.Id == jogador.Id).Time;

    [Fact]
    public async Task Sorteia_sem_gravar_nem_mostrar_a_media()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(5);
        var pendente = await Convidado(jogo);
        await Ler<JogoResposta>(HttpMethod.Post, $"/jogos/{jogo.Id}/sem-conta", confirmados[0], new JogadorSemContaRequisicao("Zé", Posicao.GOL));

        var resposta = await Enviar(HttpMethod.Post, $"/jogos/{jogo.Id}/times/sortear", confirmados[0], new SorteioRequisicao(4));
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync(Cancelamento)).RootElement;

        // Só o número e os ids: nenhuma média.
        Assert.Equal(["times"], json.EnumerateObject().Select(p => p.Name));
        var times = json.GetProperty("times").EnumerateArray().ToList();
        Assert.All(times, t => Assert.Equal(["jogadores", "numero"], t.EnumerateObject().Select(p => p.Name).Order()));
        Assert.Equal([1, 2, 3, 4], times.Select(t => t.GetProperty("numero").GetInt32()));
        var ids = times.SelectMany(t => t.GetProperty("jogadores").EnumerateArray().Select(j => j.GetGuid())).ToList();
        Assert.Equal((6, 6, false), (ids.Count, ids.Distinct().Count(), ids.Contains(pendente.Id)));

        Assert.All((await Ver(jogo, confirmados[0])).Jogadores, j => Assert.Null(j.Time));
    }

    [Fact]
    public async Task Sorteio_usa_so_as_estrelas_das_partidas_publicadas()
    {
        // 1ª partida, pelas estrelas: 7, 8, 6 e 5, então na 2ª quem tem 8 joga com quem tem 5. Quem tem 8 não votou: com a punição na conta,
        // jogaria com quem tem 6.
        var (jogo, g) = await AvulsoComConfirmados(4);
        g = await NaVotacao(jogo.Id, jogo.Fim.AddMinutes(5), g);
        await Avaliar(jogo, g[0], (g[1], 4), (g[2], 3), (g[3], 2.5m));
        await Avaliar(jogo, g[2], (g[0], 3.5m), (g[1], 4), (g[3], 2.5m));
        await Avaliar(jogo, g[3], (g[0], 3.5m), (g[1], 4), (g[2], 3));
        await Publicar(jogo.Id, g[0]);

        var agora = Relogio.Agora;
        var novo = await Ler<JogoResposta>(HttpMethod.Post, "/jogos", g[0],
            new AvulsoRequisicao(null, Dados(DateOnly.FromDateTime(agora.UtcDateTime).AddDays(3), "21:00", 60)), HttpStatusCode.Created);
        foreach (var jogador in g)
        {
            if (jogador != g[0])
                await Ler<ConviteAceito>(HttpMethod.Post, $"/convites/{novo.CodigoConvite}/entrar", jogador);
            await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{novo.Id}/presenca", jogador, new PresencaRequisicao(RespostaDePresenca.Vou));
        }
        for (var vez = 0; vez < 5; vez++)
        {
            var sorteio = await Ler<TimesSorteados>(HttpMethod.Post, $"/jogos/{novo.Id}/times/sortear", g[0], new SorteioRequisicao(2));
            Assert.All(sorteio.Times, t => Assert.Equal(t.Jogadores.Contains(g[1].Id), t.Jogadores.Contains(g[3].Id)));
        }
    }

    [Fact]
    public async Task Salvos_todos_veem_no_jogo_e_na_sumula_e_lista_vazia_desfaz()
    {
        var (jogo, g) = await AvulsoComConfirmados(4);
        var salvo = await Salvar(jogo, g[0], [g[2]], [g[0], g[1]]);
        Assert.Equal([2, 2, 1, null], g.Select(j => TimeDe(salvo, j)));
        Assert.Equal([2, 2, 1, null], (await Ver(jogo, g[3])) is var visto ? g.Select(j => TimeDe(visto, j)) : []);

        g = await Andar(jogo.Inicio.AddMinutes(5), g);
        var sumula = await Ler<EstatisticaDoJogador[]>(HttpMethod.Get, $"/jogos/{jogo.Id}/estatisticas", g[3]);
        Assert.Equal([2, 2, 1, null], g.Select(j => sumula.Single(l => l.UsuarioId == j.Id).Time));

        // Com o jogo rolando ainda dá para mudar: substitui tudo.
        Assert.Equal([1, null, null, 2], await Salvar(jogo, g[0], [g[0]], [g[3]]) is var trocado ? g.Select(j => TimeDe(trocado, j)) : []);
        Assert.All((await Salvar(jogo, g[0])).Jogadores, j => Assert.Null(j.Time));
    }

    [Fact]
    public async Task Quem_sai_de_dentro_perde_o_time()
    {
        var (jogo, g) = await AvulsoComConfirmados(5, vagas: 5);
        var espera = await Convidado(jogo, RespostaDePresenca.Vou);
        await Salvar(jogo, g[0], [g[0], g[1], g[2]], [g[3], g[4]]);

        // Não vou, e volta sem time; quem veio da espera também entra sem time.
        async Task Presenca(JogadorDeTeste quem, RespostaDePresenca resposta) =>
            await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/presenca", quem, new PresencaRequisicao(resposta));
        await Presenca(g[1], RespostaDePresenca.NaoVou);
        var visto = await Ver(jogo, g[0]);
        Assert.Equal((null, null), (TimeDe(visto, g[1]), TimeDe(visto, espera)));
        Assert.Null(visto.Jogadores.Single(j => j.Id == espera.Id).PosicaoNaEspera);
        await Presenca(espera, RespostaDePresenca.NaoVou);
        await Presenca(g[1], RespostaDePresenca.Vou);
        Assert.Null(TimeDe(await Ver(jogo, g[0]), g[1]));

        // Tirado do jogo, volta sem time (com o jogo rolando, sem limite de vagas).
        var tokens = await Andar(jogo.Inicio.AddMinutes(5), g);
        Assert.Equal(HttpStatusCode.NoContent, await Status(HttpMethod.Delete, $"/jogos/{jogo.Id}/jogadores/{g[3].Id}", tokens[0]));
        var admin = tokens[0];
        await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/jogadores/{g[2].Id}/presenca", admin, new PresencaRequisicao(RespostaDePresenca.NaoVou));
        await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/jogadores/{g[2].Id}/presenca", admin, new PresencaRequisicao(RespostaDePresenca.Vou));
        Assert.Null(TimeDe(await Ver(jogo, admin), g[2]));

        // "Não fui", depois do fim.
        tokens = await NaVotacao(jogo.Id, jogo.Fim.AddMinutes(5), g);
        Assert.Equal(2, TimeDe(await Ver(jogo, tokens[0]), g[4]));
        await Ler<AvaliacaoResposta>(HttpMethod.Post, $"/jogos/{jogo.Id}/avaliacao/nao-fui", tokens[4]);
        visto = await Ver(jogo, tokens[0]);
        Assert.Equal((1, null), (TimeDe(visto, g[0]), TimeDe(visto, g[4])));
    }

    [Fact]
    public async Task Corpo_errado_responde_400_e_nada_e_gravado()
    {
        var (jogo, g) = await AvulsoComConfirmados(3);
        var pendente = await Convidado(jogo);
        await Salvar(jogo, g[0], [g[0]], [g[1]]);
        var rota = $"/jogos/{jogo.Id}/times";
        foreach (var corpo in new object[]
        {
            CorpoDosTimes([g[0]], [pendente]), CorpoDosTimes([g[0], g[1]], [g[1]]), CorpoDosTimes([g[0], g[0]]),
            CorpoDosTimes([[], [], [], [], [], [], []]), new { }, new { times = new object?[] { null } }, new { times = new[] { new { } } },
        })
            Assert.Equal(HttpStatusCode.BadRequest, await Status(HttpMethod.Put, rota, g[0], corpo));
        Assert.Equal([1, 2, null], await Ver(jogo, g[0]) is var visto ? g.Select(j => TimeDe(visto, j)) : []);

        foreach (var quantidade in new int?[] { null, 1, 7, 4 }) // 4 times com 3 confirmados
            Assert.Equal(HttpStatusCode.BadRequest, await Status(HttpMethod.Post, $"{rota}/sortear", g[0], new SorteioRequisicao(quantidade)));
    }

    [Fact]
    public async Task So_admin_e_so_ate_o_fim_do_jogo()
    {
        var (jogo, g) = await AvulsoComConfirmados(2);
        var estranho = await NovoJogador();
        async Task Conferir(JogadorDeTeste quem, HttpStatusCode esperado)
        {
            Assert.Equal(esperado, await Status(HttpMethod.Post, $"/jogos/{jogo.Id}/times/sortear", quem, new SorteioRequisicao(2)));
            Assert.Equal(esperado, await Status(HttpMethod.Put, $"/jogos/{jogo.Id}/times", quem, CorpoDosTimes([g[0]], [g[1]])));
        }
        await Conferir(g[1], HttpStatusCode.Forbidden);
        await Conferir(estranho, HttpStatusCode.NotFound);
        await Conferir((await Andar(jogo.Fim, g[0]))[0], HttpStatusCode.Conflict);

        (jogo, g) = await AvulsoComConfirmados(2);
        Assert.Equal(HttpStatusCode.NoContent, await Status(HttpMethod.Post, $"/jogos/{jogo.Id}/cancelar", g[0]));
        await Conferir(g[0], HttpStatusCode.Conflict);
    }
}

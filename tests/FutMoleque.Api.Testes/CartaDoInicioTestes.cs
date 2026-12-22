using System.Net;
using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Funcionalidades.Jogos;

namespace FutMoleque.Api.Testes;

/// <summary>A carta da tela inicial (Issue #82): prêmios somados, Bola Bucha, melhor do mês e até quando cada uma vale.</summary>
public class CartaDoInicioTestes(FabricaComRelogio fabrica) : TestesDaPartida(fabrica)
{
    private static readonly TimeSpan UmSegundo = TimeSpan.FromSeconds(1);

    private Task<CartaDoInicio> Carta(JogadorDeTeste quem) => Ler<CartaDoInicio>(HttpMethod.Get, "/jogos/minha-carta", quem);

    private static void AssertBase(CartaDoInicio carta)
    {
        Assert.Equal((TipoDaCartaDoInicio.Base, null, null, null), (carta.Tipo, carta.Nota, carta.Estatisticas, carta.ValeAte));
        Assert.Empty(carta.Premios);
    }

    /// <summary>Com o jogo na votação: cada um manda os próprios números e as notas, e o ranking sai na hora.</summary>
    private async Task Votar(Guid jogoId, DateTimeOffset saiuEm, params (JogadorDeTeste Quem, EstatisticasRequisicao Numeros, (JogadorDeTeste, decimal)[] Notas)[] votos)
    {
        await NaVotacao(jogoId, saiuEm);
        foreach (var (quem, numeros, notas) in votos)
            await Ler<AvaliacaoResposta>(HttpMethod.Put, $"/jogos/{jogoId}/avaliacao", await TokenNovo(quem), Corpo(numeros, notas));
        await Publicar(jogoId, await TokenNovo(votos[0].Quem));
    }

    [Fact]
    public async Task Sem_premio_e_a_base_ate_antes_de_o_ranking_sair()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        AssertBase(await Carta(confirmados[0]));

        confirmados = await NaVotacao(jogo.Id, jogo.Fim, confirmados);
        await Avaliar(jogo, confirmados[0], (confirmados[1], 5));

        AssertBase(await Carta(confirmados[1])); // é o melhor até aqui, mas nada aparece antes da publicação
    }

    [Fact]
    public async Task Inform_junta_todos_os_premios_da_partida_e_vale_7_dias()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(4);
        var (a, b, c, d) = (confirmados[0], confirmados[1], confirmados[2], confirmados[3]);
        var saiu = jogo.Fim.AddMinutes(30);
        await Votar(jogo.Id, saiu,
            (a, Numeros(gols: 3, assistencias: 1), [(b, 3), (c, 4), (d, 0.5m)]),
            (b, Numeros(assistencias: 2, defesas: 7), [(a, 5)]),
            (c, Numeros(desarmes: 4), []),
            (d, Numeros(gols: 1, desarmes: 9), []));

        var carta = await Carta(await TokenNovo(a));
        Assert.Equal((TipoDaCartaDoInicio.Inform, 8.4m, new Estatisticas(3, 1, 0, 0), saiu.AddDays(7)), (carta.Tipo, carta.Nota, carta.Estatisticas, carta.ValeAte));
        Assert.Equal([new PremioDoJogador(Premio.MelhorDaPartida, jogo.Dados.Nome, 8.4m), new PremioDoJogador(Premio.Artilheiro, jogo.Dados.Nome, 3m)], carta.Premios);
        Assert.Equal([Premio.Garcom, Premio.Paredao], (await Carta(await TokenNovo(b))).Premios.Select(p => p.Premio));
        AssertBase(await Carta(await TokenNovo(c))); // 2º em tudo

        // Pior da partida e 1º em desarmes: fica só com a Bola Bucha.
        var bucha = await Carta(await TokenNovo(d));
        Assert.Equal((TipoDaCartaDoInicio.BolaBucha, saiu.AddDays(7)), (bucha.Tipo, bucha.ValeAte));
        Assert.Equal([new PremioDoJogador(Premio.BolaBucha, jogo.Dados.Nome, 1.8m)], bucha.Premios);

        var tokens = await Andar(saiu.AddDays(7) - UmSegundo, a, d);
        Assert.Equal((TipoDaCartaDoInicio.Inform, TipoDaCartaDoInicio.BolaBucha), ((await Carta(tokens[0])).Tipo, (await Carta(tokens[1])).Tipo));
        tokens = await Andar(saiu.AddDays(7), a, d);
        AssertBase(await Carta(tokens[0]));
        AssertBase(await Carta(tokens[1]));
    }

    [Fact]
    public async Task Ranking_que_saiu_sozinho_tambem_da_a_carta()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        confirmados = await Andar(jogo.Fim.AddMinutes(90), confirmados);
        await Avaliar(jogo, confirmados[0], (confirmados[1], 4));
        var saiu = jogo.Fim.AddMinutes(90).AddHours(24);

        AssertBase(await Carta((await Andar(saiu - UmSegundo, confirmados))[1]));
        Assert.Equal(saiu.AddDays(7), (await Carta((await Andar(saiu, confirmados))[1])).ValeAte);
        Assert.Equal(TipoDaCartaDoInicio.Inform, (await Carta((await Andar(saiu.AddDays(7) - UmSegundo, confirmados))[1])).Tipo);
        AssertBase(await Carta((await Andar(saiu.AddDays(7), confirmados))[1]));
    }

    [Fact]
    public async Task O_proximo_jogo_em_que_a_pessoa_esta_confirmada_encerra_a_carta_quando_comeca()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        var (a, b) = (confirmados[0], confirmados[1]);
        async Task<JogoResposta> Outro(DayOfWeek dia)
        {
            var outro = await Ler<JogoResposta>(HttpMethod.Post, "/jogos", await TokenNovo(a), new AvulsoRequisicao(null, Dados(ApartirDe(jogo.Fim, dia), "20:00", 60)), HttpStatusCode.Created);
            await Ler<ConviteAceito>(HttpMethod.Post, $"/convites/{outro.CodigoConvite}/entrar", await TokenNovo(b));
            return outro;
        }
        async Task Vou(JogoResposta qual, JogadorDeTeste quem, RespostaDePresenca resposta) =>
            await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{qual.Id}/presenca", await TokenNovo(quem), new PresencaRequisicao(resposta));

        var saiu = jogo.Fim.AddMinutes(30);
        await Votar(jogo.Id, saiu, (a, Numeros(gols: 2), [(b, 5)]), (b, Numeros(), [(a, 3)]));
        var (domingo, segunda) = (await Outro(DayOfWeek.Sunday), await Outro(DayOfWeek.Monday));
        await Vou(domingo, a, RespostaDePresenca.Vou);
        await Vou(domingo, b, RespostaDePresenca.NaoVou);
        await Vou(segunda, b, RespostaDePresenca.Vou);

        // a joga no domingo; b, só na segunda.
        Assert.Equal((domingo.Inicio, segunda.Inicio), ((await Carta(await TokenNovo(a))).ValeAte, (await Carta(await TokenNovo(b))).ValeAte));
        Assert.Equal(TipoDaCartaDoInicio.Inform, (await Carta((await Andar(domingo.Inicio - UmSegundo, a))[0])).Tipo);
        var tokens = await Andar(domingo.Inicio, a, b);
        AssertBase(await Carta(tokens[0]));
        Assert.Equal(TipoDaCartaDoInicio.Inform, (await Carta(tokens[1])).Tipo);

        // Jogo cancelado não conta: a carta volta a valer os 7 dias.
        Assert.Equal(HttpStatusCode.NoContent, await Status(HttpMethod.Post, $"/jogos/{segunda.Id}/cancelar", tokens[0]));
        Assert.Equal(saiu.AddDays(7), (await Carta(tokens[1])).ValeAte);
    }

    [Fact]
    public async Task Melhor_do_mes_vem_antes_soma_a_inform_e_esconde_a_bola_bucha()
    {
        // Quinta às 21:00, em janeiro de 2027: 7, 14, 21 e 28. O mês termina em 01/02 à meia-noite de Brasília.
        Relogio.Agora = MeiaNoite(2027, 1, 4);
        var (a, b, c) = (await NovoJogador(), await NovoJogador(), await NovoJogador());
        var mensal = await CriarMensal(await TokenNovo(a), Dados(new DateOnly(2027, 1, 7), "21:00", 60));
        foreach (var membro in new[] { b, c })
            await Ler<ConviteAceito>(HttpMethod.Post, $"/convites/{mensal.CodigoConvite}/entrar", await TokenNovo(membro));
        var jogos = await JogosDoMensal(await TokenNovo(a), mensal.Id);
        async Task Confirmar(Guid jogoId)
        {
            foreach (var quem in new[] { a, b, c })
                await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{jogoId}/presenca", await TokenNovo(quem), new PresencaRequisicao(RespostaDePresenca.Vou));
        }

        // Dia 7: a é o melhor. Dia 28: a é o pior (Bola Bucha) e b, o melhor; na média do mês, a ainda fica na frente.
        await Confirmar(jogos[0].Id);
        await Votar(jogos[0].Id, jogos[0].Fim, (a, Numeros(gols: 1), [(b, 1), (c, 1)]), (b, Numeros(), [(a, 5)]), (c, Numeros(), []));
        Relogio.Agora = jogos[3].Inicio.AddHours(-1);
        await Confirmar(jogos[3].Id);
        var saiu = jogos[3].Fim.AddHours(1);
        await Votar(jogos[3].Id, saiu, (a, Numeros(), [(b, 4), (c, 3.5m)]), (b, Numeros(gols: 2), [(a, 3), (c, 3.5m)]), (c, Numeros(), [(a, 3), (b, 4)]));

        var virada = MeiaNoite(2027, 2, 1);
        Assert.Equal(TipoDaCartaDoInicio.BolaBucha, (await Carta((await Andar(virada - UmSegundo, a))[0])).Tipo);
        var tokens = await Andar(virada, a, b);
        var doMes = await Carta(tokens[0]);
        Assert.Equal((TipoDaCartaDoInicio.Mes, 5.4m, new Estatisticas(1, 0, 0, 0), virada.AddDays(7)), (doMes.Tipo, doMes.Nota, doMes.Estatisticas, doMes.ValeAte));
        Assert.Equal([new PremioDoJogador(Premio.MelhorDoMes, mensal.Nome, 5.4m)], doMes.Premios);
        Assert.Equal((TipoDaCartaDoInicio.Inform, saiu.AddDays(7)), await Carta(tokens[1]) is var deB ? (deB.Tipo, deB.ValeAte) : default);

        // Um avulso na terça, 2/2: só encerra a carta se ele confirmar.
        var avulso = await Ler<JogoResposta>(HttpMethod.Post, "/jogos", tokens[0], new AvulsoRequisicao(null, Dados(new DateOnly(2027, 2, 2), "20:00", 60)), HttpStatusCode.Created);
        Assert.Equal(virada.AddDays(7), (await Carta(tokens[0])).ValeAte); // sem confirmar, o avulso não conta
        await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{avulso.Id}/presenca", tokens[0], new PresencaRequisicao(RespostaDePresenca.Vou));
        Assert.Equal(avulso.Inicio, (await Carta(tokens[0])).ValeAte);
        AssertBase(await Carta((await Andar(avulso.Inicio, a))[0]));
    }

    [Fact]
    public async Task Melhor_do_mes_espera_todos_os_rankings_do_mes_e_soma_os_premios_da_partida()
    {
        // Domingo às 21:00: o último de janeiro de 2027 é 31/01, e a votação dele passa da virada do mês.
        Relogio.Agora = MeiaNoite(2027, 1, 28);
        var (a, b) = (await NovoJogador(), await NovoJogador());
        var mensal = await CriarMensal(await TokenNovo(a), Dados(new DateOnly(2027, 1, 31), "21:00", 60));
        await Ler<ConviteAceito>(HttpMethod.Post, $"/convites/{mensal.CodigoConvite}/entrar", await TokenNovo(b));
        var jogo = (await JogosDoMensal(await TokenNovo(a), mensal.Id))[0];
        foreach (var quem in new[] { a, b })
            await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/presenca", await TokenNovo(quem), new PresencaRequisicao(RespostaDePresenca.Vou));
        var abre = jogo.Fim.AddMinutes(90);
        var tokens = await Andar(abre, a, b);
        await Ler<AvaliacaoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/avaliacao", tokens[1], Corpo(Numeros(), (a, 4.5m)));

        AssertBase(await Carta((await Andar(abre.AddHours(24) - UmSegundo, a))[0])); // já é fevereiro, mas falta o ranking do dia 31
        var carta = await Carta((await Andar(abre.AddHours(24), a))[0]);

        Assert.Equal((TipoDaCartaDoInicio.Mes, abre.AddHours(24).AddDays(7)), (carta.Tipo, carta.ValeAte));
        Assert.Equal([new PremioDoJogador(Premio.MelhorDoMes, mensal.Nome, 3.7m), new PremioDoJogador(Premio.MelhorDaPartida, jogo.Nome, 3.7m)], carta.Premios); // 5,4 - 1,75: a não votou
        AssertBase(await Carta((await Andar(abre.AddHours(24).AddDays(7), a))[0]));
    }

    private static DateTimeOffset MeiaNoite(int ano, int mes, int dia) => new(ano, mes, dia, 0, 0, 0, TimeSpan.FromHours(-3)); // de Brasília

    private static DateOnly ApartirDe(DateTimeOffset instante, DayOfWeek dia)
    {
        var data = DateOnly.FromDateTime(instante.DateTime).AddDays(1);
        while (data.DayOfWeek != dia)
            data = data.AddDays(1);
        return data;
    }
}

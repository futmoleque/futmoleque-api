using System.Net;
using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Funcionalidades.Jogos;

namespace FutMoleque.Api.Testes;

/// <summary>Ranking do ano do mensal (Issue #70): médias, somas, virada do ano no fuso, extras e quem saiu.</summary>
public class RankingDoAnoTestes(FabricaComRelogio fabrica) : TestesDaPartida(fabrica)
{
    // Quarta, 30/12/2026, às 12h de Brasília: o horário de quinta às 23:30 cai em 31/12, já 2027 em UTC.
    private static readonly DateTimeOffset Comeco = new(2026, 12, 30, 12, 0, 0, TimeSpan.FromHours(-3));

    private async Task<JogadorDeTeste[]> Renovar(params JogadorDeTeste[] jogadores) => await Task.WhenAll(jogadores.Select(TokenNovo));

    private Task<RankingDoAno> Ranking(Guid mensalId, JogadorDeTeste quem, string filtro = "") =>
        Ler<RankingDoAno>(HttpMethod.Get, $"/mensais/{mensalId}/ranking{filtro}", quem);

    private async Task<(MensalResposta Mensal, JogadorDeTeste Organizador, JogadorDeTeste A, JogadorDeTeste B)> Mensal(DayOfWeek dia, string horario)
    {
        Relogio.Agora = Comeco;
        var jogadores = await Renovar(await NovoJogador(), await NovoJogador(), await NovoJogador());
        var data = new DateOnly(2026, 12, 31);
        while (data.DayOfWeek != dia)
            data = data.AddDays(1);
        var mensal = await CriarMensal(jogadores[0], Dados(data, horario, 60));
        foreach (var membro in jogadores.Skip(1))
            await Ler<ConviteAceito>(HttpMethod.Post, $"/convites/{mensal.CodigoConvite}/entrar", membro);
        return (mensal, jogadores[0], jogadores[1], jogadores[2]);
    }

    /// <summary>Todos confirmam antes, o relógio vai para depois do fim e cada um manda os gols e as notas.</summary>
    private async Task Jogar(JogoResumo jogo, bool publicar, params (JogadorDeTeste Quem, int Gols, (JogadorDeTeste, decimal)[] Notas)[] avaliacoes)
    {
        Relogio.Agora = jogo.Inicio.AddMinutes(-30);
        foreach (var (quem, _, _) in avaliacoes)
            await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/presenca", await TokenNovo(quem), new PresencaRequisicao(RespostaDePresenca.Vou));
        await NaVotacao(jogo.Id, jogo.Fim.AddMinutes(5));
        foreach (var (quem, gols, notas) in avaliacoes)
            await Ler<AvaliacaoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/avaliacao", await TokenNovo(quem), Corpo(Numeros(gols), notas));
        if (publicar)
            await Publicar(jogo.Id, await TokenNovo(avaliacoes[0].Quem));
    }

    [Fact]
    public async Task Media_das_notas_soma_dos_numeros_extras_quem_saiu_e_so_publicados()
    {
        var (mensal, organizador, a, b) = await Mensal(DayOfWeek.Saturday, "10:00"); // 02/01/2027 em diante
        var jogos = await JogosDoMensal(organizador, mensal.Id);
        var extra = await Ler<JogoResposta>(HttpMethod.Post, "/jogos", organizador,
            new AvulsoRequisicao(mensal.Id, Dados(new DateOnly(2027, 1, 5), "20:00", 60)), HttpStatusCode.Created);
        var doExtra = (await JogosDoMensal(organizador, mensal.Id)).Single(j => j.Id == extra.Id);

        // A não vota: 6,1 (6,0 + 1,86 dos 2 gols - 1,75) e 4,7 (4,2 + 2,26 dos 3 gols - 1,75), média 5,4. B: 1,0 (o piso), só na 1ª (na 2ª ninguém deu nota a ele).
        await Jogar(jogos[0], true, (organizador, 1, [(a, 5), (b, 2)]), (a, 2, []), (b, 0, []));
        await Jogar(doExtra, true, (organizador, 0, [(a, 3)]), (a, 3, []), (b, 0, [(a, 4)]));

        // B sai do mensal e continua no ranking.
        organizador = await TokenNovo(organizador);
        Assert.Equal(HttpStatusCode.NoContent, await Status(HttpMethod.Delete, $"/mensais/{mensal.Id}/membros/{b.Id}", organizador));
        await Jogar(jogos[1], false, (organizador, 5, [(a, 1)]), (a, 5, []));

        a = await TokenNovo(a);
        var ranking = await Ranking(mensal.Id, a);
        Assert.Equal((2027, 2), (ranking.Ano, ranking.Partidas)); // o 3º ainda não saiu
        Assert.Equal([(1, a.Id, 5.4m), (2, b.Id, 1.0m)], ranking.Rankings.Nota.Select(l => (l.Posicao, l.UsuarioId, l.Valor)));
        Assert.Equal([(a.Id, 5m), (organizador.Id, 1m), (b.Id, 0m)], ranking.Rankings.Gols.Select(l => (l.UsuarioId, l.Valor)));
        Assert.Equal(HttpStatusCode.NotFound, await Status(HttpMethod.Get, $"/mensais/{mensal.Id}/ranking", await TokenNovo(b)));

        // 24 h depois do fim, o 3º sai sozinho e entra na conta: A = (6,1 + 4,7 + 2,2) / 3 = 4,3.
        a = (await NaVotacao(jogos[1].Id, jogos[1].Fim.AddHours(24), a))[0];
        ranking = await Ranking(mensal.Id, a);
        Assert.Equal(3, ranking.Partidas);
        Assert.Equal(4.3m, ranking.Rankings.Nota.Single(l => l.UsuarioId == a.Id).Valor);
        Assert.Equal(10, ranking.Rankings.Gols[0].Valor);
        Assert.Equal((2026, 0, 0), await Ranking(mensal.Id, a, "?ano=2026") is var antes ? (antes.Ano, antes.Partidas, antes.Rankings.Gols.Length) : default);
    }

    private Task<TotaisDoJogador> Totais(JogadorDeTeste quem, string filtro = "") =>
        Ler<TotaisDoJogador>(HttpMethod.Get, $"/jogos/meus-totais{filtro}", quem);

    [Fact]
    public async Task Totais_somam_todos_os_jogos_terminados_ou_so_os_do_mensal_com_os_extras()
    {
        var (mensal, organizador, a, b) = await Mensal(DayOfWeek.Saturday, "10:00"); // 02/01/2027 em diante
        var doMensal = $"?mensalId={mensal.Id}";
        var nada = new TotaisDoJogador(0, new Estatisticas(0, 0, 0, 0));
        Assert.Equal(nada, await Totais(a));

        var jogos = await JogosDoMensal(organizador, mensal.Id);
        var extra = await Ler<JogoResposta>(HttpMethod.Post, "/jogos", organizador,
            new AvulsoRequisicao(mensal.Id, Dados(new DateOnly(2027, 1, 5), "20:00", 60)), HttpStatusCode.Created);
        var doExtra = (await JogosDoMensal(organizador, mensal.Id)).Single(j => j.Id == extra.Id);
        var solto = await Ler<JogoResposta>(HttpMethod.Post, "/jogos", a, new AvulsoRequisicao(null, Dados(new DateOnly(2027, 1, 7), "20:00", 60)), HttpStatusCode.Created);

        await Jogar(jogos[0], true, (organizador, 1, [(a, 5)]), (a, 2, []));
        await Jogar(doExtra, false, (organizador, 0, []), (a, 3, [])); // sem ranking ainda, já conta
        Relogio.Agora = solto.Inicio.AddMinutes(-30);
        await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{solto.Id}/presenca", await TokenNovo(a), new PresencaRequisicao(RespostaDePresenca.Vou));
        a = (await Andar(solto.Fim.AddSeconds(-1), a))[0];
        await Ler<EstatisticaDoJogador[]>(HttpMethod.Put, $"/jogos/{solto.Id}/estatisticas/{a.Id}", a, Numeros(4, 1, 2, 3));

        Assert.Equal(new TotaisDoJogador(2, new Estatisticas(5, 0, 0, 0)), await Totais(a)); // o solto ainda rola
        a = (await Andar(solto.Fim, a))[0];
        Assert.Equal(new TotaisDoJogador(3, new Estatisticas(9, 1, 2, 3)), await Totais(a));
        Assert.Equal(new TotaisDoJogador(2, new Estatisticas(5, 0, 0, 0)), await Totais(a, doMensal));
        Assert.Equal(nada, await Totais(await TokenNovo(b), doMensal)); // não jogou nenhum
        Assert.Equal(new TotaisDoJogador(2, new Estatisticas(1, 0, 0, 0)), await Totais(await TokenNovo(organizador)));
    }

    [Fact]
    public async Task Virada_do_ano_vale_no_fuso_do_mensal()
    {
        var (mensal, organizador, a, _) = await Mensal(DayOfWeek.Thursday, "23:30"); // 31/12/2026 23:30 = 01/01/2027 02:30 UTC
        var jogo = (await JogosDoMensal(organizador, mensal.Id))[0];
        Assert.Equal(new DateTime(2026, 12, 31, 23, 30, 0), jogo.Inicio.DateTime);
        await Jogar(jogo, true, (organizador, 1, [(a, 5)]), (a, 2, []));

        a = await TokenNovo(a);
        var padrao = await Ranking(mensal.Id, a); // já é 01/01/2027 em Brasília
        Assert.Equal((2027, 0), (padrao.Ano, padrao.Partidas));
        Assert.Empty(padrao.Rankings.Nota);
        var de2026 = await Ranking(mensal.Id, a, "?ano=2026");
        Assert.Equal((2026, 1), (de2026.Ano, de2026.Partidas));
        Assert.Equal(a.Id, de2026.Rankings.Gols[0].UsuarioId);

        // Antes da virada em Brasília (já 2027 em UTC), o padrão ainda é 2026.
        a = (await Andar(new DateTimeOffset(2026, 12, 31, 23, 59, 0, TimeSpan.FromHours(-3)), a))[0];
        Assert.Equal(2026, (await Ranking(mensal.Id, a)).Ano);
    }

    [Fact]
    public async Task Ranking_do_mes_so_abre_quando_o_mes_termina_e_conta_so_o_mes()
    {
        var (mensal, organizador, a, _) = await Mensal(DayOfWeek.Thursday, "23:30"); // 31/12/2026 23:30 = 01/01/2027 02:30 UTC
        var jogos = await JogosDoMensal(organizador, mensal.Id);
        var rota = $"/mensais/{mensal.Id}/ranking";
        await Jogar(jogos[0], true, (organizador, 1, [(a, 5)]), (a, 2, []));
        await Jogar(jogos[1], true, (organizador, 0, [(a, 3)]), (a, 4, []));

        // Já é janeiro: dezembro abriu, só com o jogo dele; janeiro (atual) e fevereiro (futuro), não. O ano segue aberto.
        a = await TokenNovo(a);
        var dezembro = await Ranking(mensal.Id, a, "?ano=2026&mes=12");
        Assert.Equal((2026, 12, 1), (dezembro.Ano, dezembro.Mes, dezembro.Partidas));
        Assert.Equal((a.Id, 2m), (dezembro.Rankings.Gols[0].UsuarioId, dezembro.Rankings.Gols[0].Valor));
        Assert.Equal(CategoriaDaCartinha.Bronze, dezembro.Rankings.Nota[0].CartaBase);
        foreach (var filtro in new[] { "?ano=2027&mes=1", "?mes=1", "?ano=2027&mes=2" })
        {
            var resposta = await Enviar(HttpMethod.Get, rota + filtro, a);
            Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
            Assert.DoesNotContain("rankings", await resposta.Content.ReadAsStringAsync(Cancelamento));
        }
        var doAno = await Ranking(mensal.Id, a);
        Assert.Equal((2027, null, 1), (doAno.Ano, doAno.Mes, doAno.Partidas));

        // O mês vira no fuso de Brasília, não em UTC.
        a = (await Andar(new DateTimeOffset(2027, 1, 31, 23, 59, 59, TimeSpan.FromHours(-3)), a))[0];
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Get, $"{rota}?mes=1", a));
        a = (await Andar(new DateTimeOffset(2027, 2, 1, 0, 0, 0, TimeSpan.FromHours(-3)), a))[0];
        var janeiro = await Ranking(mensal.Id, a, "?mes=1");
        Assert.Equal((1, 1, 4m), (janeiro.Mes, janeiro.Partidas, janeiro.Rankings.Gols[0].Valor));

        Assert.Equal(HttpStatusCode.NotFound, await Status(HttpMethod.Get, $"{rota}?ano=2026&mes=12", await TokenNovo(await NovoJogador())));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("13")]
    [InlineData("abc")]
    public async Task Mes_invalido_responde_400(string mes)
    {
        Relogio.Agora = DateTimeOffset.UtcNow;
        Assert.Equal(HttpStatusCode.BadRequest, await Status(HttpMethod.Get, $"/mensais/{Guid.NewGuid()}/ranking?ano=2026&mes={mes}", await NovoJogador()));
    }

    [Theory]
    [InlineData("1999")]
    [InlineData("2101")]
    [InlineData("abc")]
    public async Task Ano_invalido_responde_400(string ano)
    {
        Relogio.Agora = DateTimeOffset.UtcNow;
        Assert.Equal(HttpStatusCode.BadRequest, await Status(HttpMethod.Get, $"/mensais/{Guid.NewGuid()}/ranking?ano={ano}", await NovoJogador()));
    }
}

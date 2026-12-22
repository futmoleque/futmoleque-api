using System.Net;
using System.Net.Http.Json;
using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Funcionalidades.Jogos;
using Microsoft.AspNetCore.Mvc;

namespace FutMoleque.Api.Testes;

/// <summary>Súmula e encerrar partida (Issue #57), com o relógio falso.</summary>
public class SumulaTestes(FabricaComRelogio fabrica) : TestesDeJogos(fabrica), IClassFixture<FabricaComRelogio>
{
    private readonly RelogioFalso relogio = fabrica.Relogio;

    private static EstatisticasRequisicao Numeros(int gols, int assistencias, int defesas, int desarmes) =>
        new(gols, assistencias, defesas, desarmes);

    [Fact]
    public async Task Durante_o_jogo_o_admin_lanca_e_todos_do_jogo_veem_so_os_confirmados()
    {
        var (jogo, organizador, jogador) = await AvulsoComDoisConfirmados();
        var pendente = await NovoJogador();
        var estranho = await NovoJogador();
        await Ler<ConviteAceito>(HttpMethod.Post, $"/convites/{jogo.CodigoConvite}/entrar", pendente);
        var rota = $"/jogos/{jogo.Id}/estatisticas";
        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Put, $"{rota}/{jogador.Id}", organizador, Numeros(1, 0, 0, 0))).StatusCode);

        var tokens = await Andar(jogo.Inicio.AddMinutes(10), organizador, jogador, pendente, estranho);
        (organizador, jogador, pendente, estranho) = (tokens[0], tokens[1], tokens[2], tokens[3]);
        var sumula = await Ler<EstatisticaDoJogador[]>(HttpMethod.Put, $"{rota}/{jogador.Id}", organizador, Numeros(30, 0, 30, 0));

        Assert.Equal(new EstatisticaDoJogador(jogador.Id, jogador.Nome, Posicao.MEI, 30, 0, 30, 0, false, "Jogador de Teste", null, false, null), sumula.Single(l => l.UsuarioId == jogador.Id));
        Assert.Equal(new EstatisticaDoJogador(organizador.Id, organizador.Nome, Posicao.MEI, 0, 0, 0, 0, false, "Jogador de Teste", null, false, null), sumula.Single(l => l.UsuarioId == organizador.Id));
        Assert.Equal(2, sumula.Length);
        Assert.Equal(sumula.Select(l => l.Nome).Order(StringComparer.CurrentCultureIgnoreCase), sumula.Select(l => l.Nome));
        Assert.Equal(sumula, await Ler<EstatisticaDoJogador[]>(HttpMethod.Get, rota, jogador));
        Assert.Equal(sumula, await Ler<EstatisticaDoJogador[]>(HttpMethod.Get, rota, pendente));

        Assert.Equal(HttpStatusCode.Forbidden, (await Enviar(HttpMethod.Put, $"{rota}/{jogador.Id}", jogador, Numeros(5, 5, 5, 5))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Get, rota, estranho)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Put, $"{rota}/{jogador.Id}", estranho, Numeros(1, 1, 1, 1))).StatusCode);
        await AssertCampoUsuarioId(await Enviar(HttpMethod.Put, $"{rota}/{pendente.Id}", organizador, Numeros(1, 0, 0, 0)));
        await AssertCampoUsuarioId(await Enviar(HttpMethod.Put, $"{rota}/{estranho.Id}", organizador, Numeros(1, 0, 0, 0)));

        var regravada = await Ler<EstatisticaDoJogador[]>(HttpMethod.Put, $"{rota}/{jogador.Id}", organizador, Numeros(2, 1, 0, 3));
        Assert.Equal((2, 1, 0, 3), regravada.Where(l => l.UsuarioId == jogador.Id).Select(l => (l.Gols, l.Assistencias, l.Defesas, l.Desarmes)).Single());
    }

    [Fact]
    public async Task Depois_do_fim_o_admin_ainda_lanca()
    {
        var (jogo, organizador, jogador) = await AvulsoComDoisConfirmados();

        var tokens = await Andar(jogo.Fim.AddHours(1), organizador, jogador);
        (organizador, jogador) = (tokens[0], tokens[1]);
        var sumula = await Ler<EstatisticaDoJogador[]>(HttpMethod.Put, $"/jogos/{jogo.Id}/estatisticas/{jogador.Id}", organizador, Numeros(1, 2, 3, 4));

        Assert.Equal(1, sumula.Single(l => l.UsuarioId == jogador.Id).Gols);
    }

    [Fact]
    public async Task Jogo_cancelado_nao_aceita_estatisticas()
    {
        var (jogo, organizador, jogador) = await AvulsoComDoisConfirmados();
        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(HttpMethod.Post, $"/jogos/{jogo.Id}/cancelar", organizador)).StatusCode);

        organizador = (await Andar(jogo.Inicio.AddMinutes(10), organizador))[0];
        var resposta = await Enviar(HttpMethod.Put, $"/jogos/{jogo.Id}/estatisticas/{jogador.Id}", organizador, Numeros(1, 0, 0, 0));

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
    }

    [Fact]
    public async Task Encerrar_faz_de_agora_o_fim_congela_a_lista_e_abre_a_avaliacao()
    {
        var (jogo, organizador, jogador) = await AvulsoComDoisConfirmados();
        var estranho = await NovoJogador();
        var atrasado = await NovoJogadorCompleto();
        var rota = $"/jogos/{jogo.Id}";
        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Post, $"{rota}/encerrar", organizador)).StatusCode);

        var agora = jogo.Inicio.AddMinutes(20);
        var tokens = await Andar(agora, organizador, jogador, estranho);
        (organizador, jogador, estranho) = (tokens[0], tokens[1], tokens[2]);
        Assert.Equal(HttpStatusCode.Forbidden, (await Enviar(HttpMethod.Post, $"{rota}/encerrar", jogador)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Post, $"{rota}/encerrar", estranho)).StatusCode);
        var encerrado = await Ler<JogoResposta>(HttpMethod.Post, $"{rota}/encerrar", organizador);

        Assert.Equal((SituacaoDoJogo.Finalizado, agora, agora), (encerrado.Situacao, encerrado.EncerradoEm, encerrado.Fim));
        Assert.Equal(new AvaliacaoDoJogo(FaseDaAvaliacao.Aberta, agora, agora.AddHours(24), null), encerrado.Avaliacao);
        Assert.Equal(60, encerrado.Dados.DuracaoMinutos); // o formulário segue com a duração marcada
        Assert.Equal(encerrado.EncerradoEm, (await Ler<JogoResposta>(HttpMethod.Get, rota, jogador)).EncerradoEm);

        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Post, $"{rota}/encerrar", organizador)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Post, $"{rota}/jogadores", organizador, new JogadorRequisicao(atrasado.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Delete, $"{rota}/jogadores/{jogador.Id}", organizador)).StatusCode);
        var paraAvaliar = Assert.Single(await Ler<JogoResumo[]>(HttpMethod.Get, "/jogos/proximos", organizador), j => j.Id == jogo.Id);
        Assert.Equal((SituacaoDoJogo.Finalizado, FaseDaAvaliacao.Aberta), (paraAvaliar.Situacao, paraAvaliar.Avaliacao.Fase)); // "Avalie até ..."
        await Ler<EstatisticaDoJogador[]>(HttpMethod.Put, $"{rota}/estatisticas/{jogador.Id}", organizador, Numeros(1, 0, 0, 0));
    }

    [Fact]
    public async Task Jogo_do_mensal_encerrado_vai_para_as_ultimas_partidas()
    {
        relogio.Agora = DateTimeOffset.UtcNow;
        var organizador = await NovoJogador();
        var domingo = PrimeiroDoMensal(DayOfWeek.Sunday);
        var mensal = await CriarMensal(organizador, Dados(domingo)); // 08:30 às 10:30
        var agora = NoFuso(domingo, "09:00");

        organizador = (await Andar(agora, organizador))[0];
        var rolando = (await Ler<MensalResposta>(HttpMethod.Get, $"/mensais/{mensal.Id}", organizador)).ProximoJogo!;
        await Ler<JogoResposta>(HttpMethod.Post, $"/jogos/{rolando.Id}/encerrar", organizador);

        var depois = await Ler<MensalResposta>(HttpMethod.Get, $"/mensais/{mensal.Id}", organizador);
        var ultimo = Assert.Single(depois.UltimosJogos);
        Assert.Equal((rolando.Id, SituacaoDoJogo.Finalizado, agora), (ultimo.Id, ultimo.Situacao, ultimo.Fim));
        Assert.Equal(NoFuso(domingo.AddDays(7), "08:30"), depois.ProximoJogo!.Inicio);
        Assert.Equal(depois.ProximoJogo.Id, (await Ler<MensalResumo[]>(HttpMethod.Get, "/mensais", organizador)).Single().ProximoJogo!.Id);
        Assert.DoesNotContain(await Ler<JogoResumo[]>(HttpMethod.Get, "/jogos/proximos", organizador), j => j.Id == rolando.Id);
    }

    /// <summary>Avulso (sexta, 21:00, 60 min) com o organizador e um convidado confirmados. O relógio fica em agora.</summary>
    private async Task<(JogoResposta Jogo, JogadorDeTeste Organizador, JogadorDeTeste Jogador)> AvulsoComDoisConfirmados()
    {
        relogio.Agora = DateTimeOffset.UtcNow;
        var organizador = await NovoJogador();
        var jogador = await NovoJogador();
        var jogo = await Ler<JogoResposta>(HttpMethod.Post, "/jogos", organizador,
            new AvulsoRequisicao(null, Dados(Proximo(DayOfWeek.Friday), "21:00", 60)), HttpStatusCode.Created);
        await Ler<ConviteAceito>(HttpMethod.Post, $"/convites/{jogo.CodigoConvite}/entrar", jogador);
        await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/presenca", organizador, new PresencaRequisicao(RespostaDePresenca.Vou));
        await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/presenca", jogador, new PresencaRequisicao(RespostaDePresenca.Vou));
        return (jogo, organizador, jogador);
    }

    private static async Task AssertCampoUsuarioId(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<ValidationProblemDetails>(Cancelamento);
        Assert.Contains("UsuarioId", problema!.Errors.Keys);
    }

    /// <summary>Acerta o relógio e devolve os jogadores com tokens emitidos nessa hora (o JWT vale 1 hora).</summary>
    private async Task<JogadorDeTeste[]> Andar(DateTimeOffset instante, params JogadorDeTeste[] jogadores)
    {
        relogio.Agora = instante;
        return await Task.WhenAll(jogadores.Select(TokenNovo));
    }
}

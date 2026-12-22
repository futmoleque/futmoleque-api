using System.Net;
using FutMoleque.Api.Funcionalidades.Jogos;
using Microsoft.AspNetCore.Mvc;

namespace FutMoleque.Api.Testes;

/// <summary>Avulso (Issue #43): solto ou de um mensal, a regra de conflito, editar e cancelar.</summary>
public class AvulsosTestes(FabricaDaApi fabrica) : TestesDeJogos(fabrica)
{
    private Task<HttpResponseMessage> CriarAvulso(JogadorDeTeste quem, DadosDoJogo dados, Guid? mensalId = null) =>
        Enviar(HttpMethod.Post, "/jogos", quem, new AvulsoRequisicao(mensalId, dados));

    private async Task AssertConflito(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        var problema = await Ler<ProblemDetails>(resposta, HttpStatusCode.Conflict);
        Assert.Equal("Já existe um jogo deste mensal nesse dia e horário.", problema.Detail);
    }

    [Fact]
    public async Task Avulso_solto_tem_organizador_e_codigo_de_convite()
    {
        var organizador = await NovoJogador();
        var terca = Proximo(DayOfWeek.Tuesday);

        var jogo = await Ler<JogoResposta>(await CriarAvulso(organizador, Dados(terca, "19:05", 60, nome: "Racha de terça")), HttpStatusCode.Created);

        Assert.Equal(TipoDeJogo.Avulso, jogo.Tipo);
        Assert.Null(jogo.MensalId);
        Assert.True(jogo.SouOrganizador);
        Assert.Matches("^[A-Z]{3}-[A-Z2-9]{4}$", jogo.CodigoConvite!);
        Assert.Equal(NoFuso(terca, "19:05"), jogo.Inicio);
        Assert.Equal(Dados(terca, "19:05", 60, nome: "Racha de terça"), jogo.Dados);
        var eu = Assert.Single(jogo.Jogadores);
        Assert.Equal((organizador.Id, OrigemNoJogo.Organizador, RespostaDePresenca.Pendente), (eu.Id, eu.Origem, eu.Resposta));
        Assert.Equal(RespostaDePresenca.Pendente, jogo.MinhaPresenca!.Resposta);
    }

    [Fact]
    public async Task Avulso_do_mensal_convida_os_mensalistas_sem_codigo_proprio()
    {
        var organizador = await NovoJogador();
        var mensalista = await NovoJogador();
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Sunday)));
        await EntrarNoMensal(mensal.Id, mensalista);

        var jogo = await Ler<JogoResposta>(await CriarAvulso(organizador, Dados(Proximo(DayOfWeek.Thursday), "20:00"), mensal.Id), HttpStatusCode.Created);

        Assert.Equal(mensal.Id, jogo.MensalId);
        Assert.Equal("Pelada de domingo", jogo.NomeDoMensal);
        Assert.Null(jogo.CodigoConvite);
        Assert.Equal([OrigemNoJogo.Organizador, OrigemNoJogo.Mensalista],
            jogo.Jogadores.OrderBy(j => j.Origem).Select(j => j.Origem));

        var visto = await Ler<JogoResposta>(HttpMethod.Get, $"/jogos/{jogo.Id}", mensalista);
        Assert.False(visto.SouOrganizador);
        Assert.Equal(RespostaDePresenca.Pendente, visto.MinhaPresenca!.Resposta);
    }

    [Theory]
    [InlineData("08:30", 120)] // mesmo horário
    [InlineData("10:00", 60)] // começa no meio
    [InlineData("07:30", 90)] // termina no meio
    [InlineData("08:00", 240)] // cobre o jogo inteiro
    public async Task Avulso_que_cruza_o_jogo_do_mensal_e_recusado(string horario, int duracao)
    {
        var organizador = await NovoJogador();
        var domingo = Proximo(DayOfWeek.Sunday);
        var mensal = await CriarMensal(organizador, Dados(domingo)); // 08:30 às 10:30

        await AssertConflito(await CriarAvulso(organizador, Dados(domingo, horario, duracao), mensal.Id));
    }

    [Theory]
    [InlineData("10:30", 60)] // começa quando o mensal termina
    [InlineData("06:30", 120)] // termina quando o mensal começa
    public async Task Avulso_encostado_no_jogo_do_mensal_e_aceito(string horario, int duracao)
    {
        var organizador = await NovoJogador();
        var domingo = Proximo(DayOfWeek.Sunday);
        var mensal = await CriarMensal(organizador, Dados(domingo));

        var resposta = await CriarAvulso(organizador, Dados(domingo, horario, duracao), mensal.Id);

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
    }

    [Fact]
    public async Task Mensal_que_passa_da_meia_noite_bloqueia_o_comeco_do_dia_seguinte()
    {
        var organizador = await NovoJogador();
        var sabado = Proximo(DayOfWeek.Saturday);
        var mensal = await CriarMensal(organizador, Dados(sabado, "23:00", 120)); // sábado 23:00 até domingo 01:00

        await AssertConflito(await CriarAvulso(organizador, Dados(sabado.AddDays(1), "00:30", 60), mensal.Id));
        Assert.Equal(HttpStatusCode.Created, (await CriarAvulso(organizador, Dados(sabado.AddDays(1), "01:00", 60), mensal.Id)).StatusCode);
    }

    [Fact]
    public async Task Semana_ainda_nao_gerada_tambem_conta()
    {
        var organizador = await NovoJogador();
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Sunday)));

        await AssertConflito(await CriarAvulso(organizador, Dados(Proximo(DayOfWeek.Sunday, semanasDepois: 8), "09:00", 60), mensal.Id));
    }

    [Fact]
    public async Task Jogo_do_mensal_cancelado_libera_o_horario()
    {
        var organizador = await NovoJogador();
        var domingo = PrimeiroDoMensal(DayOfWeek.Sunday);
        var mensal = await CriarMensal(organizador, Dados(domingo));

        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(HttpMethod.Post, $"/jogos/{(await JogosDoMensal(organizador, mensal.Id))[0].Id}/cancelar", organizador)).StatusCode);

        Assert.Equal(HttpStatusCode.Created, (await CriarAvulso(organizador, Dados(domingo), mensal.Id)).StatusCode);
    }

    [Fact]
    public async Task Outro_avulso_agendado_do_mesmo_mensal_tambem_bloqueia()
    {
        var organizador = await NovoJogador();
        var quarta = Proximo(DayOfWeek.Wednesday);
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Sunday)));
        await Ler<JogoResposta>(await CriarAvulso(organizador, Dados(quarta, "20:00", 60), mensal.Id), HttpStatusCode.Created);

        await AssertConflito(await CriarAvulso(organizador, Dados(quarta, "20:30", 60), mensal.Id));
        Assert.Equal(HttpStatusCode.Created, (await CriarAvulso(organizador, Dados(quarta, "20:30", 60))).StatusCode); // solto: sem regra
    }

    [Fact]
    public async Task Editar_o_avulso_para_cruzar_o_mensal_e_recusado()
    {
        var organizador = await NovoJogador();
        var domingo = Proximo(DayOfWeek.Sunday);
        var mensal = await CriarMensal(organizador, Dados(domingo));
        var avulso = await Ler<JogoResposta>(await CriarAvulso(organizador, Dados(domingo, "14:00", 60), mensal.Id), HttpStatusCode.Created);

        await AssertConflito(await Enviar(HttpMethod.Put, $"/jogos/{avulso.Id}", organizador, new JogoRequisicao(Dados(domingo, "10:00", 60))));

        var editado = await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{avulso.Id}", organizador,
            new JogoRequisicao(Dados(domingo, "15:00", 90, vagas: 22, nome: "Pelada extra")));
        Assert.Equal(NoFuso(domingo, "15:00"), editado.Inicio);
        Assert.Equal(NoFuso(domingo, "16:30"), editado.Fim);
        Assert.Equal((22, "Pelada extra"), (editado.Dados.Vagas, editado.Dados.Nome));
    }

    [Fact]
    public async Task Editar_um_jogo_do_mensal_mexe_so_nele()
    {
        var organizador = await NovoJogador();
        var domingo = PrimeiroDoMensal(DayOfWeek.Sunday);
        var mensal = await CriarMensal(organizador, Dados(domingo));

        var editado = await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{(await JogosDoMensal(organizador, mensal.Id))[0].Id}", organizador,
            new JogoRequisicao(Dados(domingo, "09:00", 120)));

        Assert.Equal(NoFuso(domingo, "09:00"), editado.Inicio);
        var lido = await JogosDoMensal(organizador, mensal.Id);
        Assert.Equal(NoFuso(domingo.AddDays(7), "08:30"), lido[1].Inicio);
        Assert.Equal(4, lido.Length);
    }

    [Fact]
    public async Task Cancelar_so_uma_vez_e_cancelado_nao_se_edita()
    {
        var organizador = await NovoJogador();
        var sexta = Proximo(DayOfWeek.Friday);
        var jogo = await Ler<JogoResposta>(await CriarAvulso(organizador, Dados(sexta, "21:00", 60)), HttpStatusCode.Created);

        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(HttpMethod.Post, $"/jogos/{jogo.Id}/cancelar", organizador)).StatusCode);

        Assert.Equal(SituacaoDoJogo.Cancelado, (await Ler<JogoResposta>(HttpMethod.Get, $"/jogos/{jogo.Id}", organizador)).Situacao);
        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Post, $"/jogos/{jogo.Id}/cancelar", organizador)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Put, $"/jogos/{jogo.Id}", organizador, new JogoRequisicao(Dados(sexta)))).StatusCode);
    }

    [Fact]
    public async Task So_o_organizador_cria_edita_e_cancela_e_quem_e_de_fora_recebe_404()
    {
        var organizador = await NovoJogador();
        var mensalista = await NovoJogador();
        var estranho = await NovoJogador();
        var domingo = Proximo(DayOfWeek.Sunday);
        var mensal = await CriarMensal(organizador, Dados(domingo));
        await EntrarNoMensal(mensal.Id, mensalista);
        var jogoDoMensal = (await JogosDoMensal(organizador, mensal.Id))[0].Id;
        var solto = await Ler<JogoResposta>(await CriarAvulso(organizador, Dados(domingo, "15:00")), HttpStatusCode.Created);

        Assert.Equal(HttpStatusCode.Forbidden, (await CriarAvulso(mensalista, Dados(domingo, "15:00"), mensal.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await CriarAvulso(estranho, Dados(domingo, "15:00"), mensal.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Enviar(HttpMethod.Put, $"/jogos/{jogoDoMensal}", mensalista, new JogoRequisicao(Dados(domingo)))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Enviar(HttpMethod.Post, $"/jogos/{jogoDoMensal}/cancelar", mensalista)).StatusCode);
        Assert.Null((await Ler<JogoResposta>(HttpMethod.Get, $"/jogos/{jogoDoMensal}", mensalista)).CodigoConvite);

        foreach (var jogo in new[] { jogoDoMensal, solto.Id })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Get, $"/jogos/{jogo}", estranho)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Put, $"/jogos/{jogo}", estranho, new JogoRequisicao(Dados(domingo)))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Post, $"/jogos/{jogo}/cancelar", estranho)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Get, $"/jogos/{solto.Id}", mensalista)).StatusCode);
    }
}

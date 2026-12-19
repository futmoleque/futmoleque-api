using System.Net;
using FutMoleque.Api.Funcionalidades.Jogos;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Testes;

/// <summary>Convites, presença, vagas e espera e as próximas peladas (Issue #44).</summary>
public class ConvitesEPresencaTestes(FabricaDaApi fabrica) : TestesDeJogos(fabrica)
{
    private Task<JogoResposta> CriarAvulso(JogadorDeTeste organizador, DadosDoJogo dados, Guid? mensalId = null) =>
        Ler<JogoResposta>(HttpMethod.Post, "/jogos", organizador, new AvulsoRequisicao(mensalId, dados), HttpStatusCode.Created);

    private Task<HttpResponseMessage> Responder(Guid jogoId, JogadorDeTeste jogador, RespostaDePresenca resposta) =>
        Enviar(HttpMethod.Put, $"/jogos/{jogoId}/presenca", jogador, new PresencaRequisicao(resposta));

    private async Task<JogoResposta> Vou(Guid jogoId, JogadorDeTeste jogador, RespostaDePresenca resposta = RespostaDePresenca.Vou) =>
        await Ler<JogoResposta>(await Responder(jogoId, jogador, resposta));

    private async Task Entrar(string codigo, JogadorDeTeste jogador) =>
        await Ler<ConviteAceito>(HttpMethod.Post, $"/convites/{codigo}/entrar", jogador);

    [Fact]
    public async Task Entrar_no_mensal_pelo_convite_vira_mensalista_dos_jogos_sem_duplicar()
    {
        var organizador = await NovoJogador();
        var novato = await NovoJogador();
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Sunday)));

        var previa = await Ler<ConviteResposta>(HttpMethod.Get, $"/convites/{mensal.CodigoConvite!.ToLowerInvariant()}", novato);
        Assert.Equal((TipoDeJogo.Mensal, mensal.Id, organizador.Nome), (previa.Tipo, previa.Id, previa.Organizador));
        Assert.Equal((DiaDaSemana.Domingo, "08:30", 1, false), (previa.DiaDaSemana, previa.HorarioInicio, previa.Participantes, previa.JaParticipo));
        Assert.Equal((DiaDaSemana.Domingo, "08:30"), (previa.Horarios![0].DiaDaSemana, previa.Horarios[0].HorarioInicio));
        Assert.Null(previa.Inicio);

        var aceito = await Ler<ConviteAceito>(HttpMethod.Post, $"/convites/{mensal.CodigoConvite}/entrar", novato);
        await Entrar(mensal.CodigoConvite, novato);

        Assert.Equal(new ConviteAceito(TipoDeJogo.Mensal, mensal.Id), aceito);
        var visto = await Ler<MensalResposta>(HttpMethod.Get, $"/mensais/{mensal.Id}", novato);
        Assert.Equal((PapelNoMensal.Mensalista, 2), (visto.MeuPapel, visto.Mensalistas));
        Assert.All(await JogosDoMensal(novato, mensal.Id), jogo => Assert.Equal(RespostaDePresenca.Pendente, jogo.MinhaPresenca!.Resposta));
        Assert.True((await Ler<ConviteResposta>(HttpMethod.Get, $"/convites/{mensal.CodigoConvite}", novato)).JaParticipo);
        var linhas = await Banco(db => db.Jogos.Where(j => j.MensalId == mensal.Id).SelectMany(j => j.Jogadores).CountAsync(j => j.UsuarioId == novato.Id, Cancelamento));
        Assert.Equal(4, linhas);
    }

    [Fact]
    public async Task Codigo_novo_invalida_o_anterior_e_so_o_organizador_troca()
    {
        var organizador = await NovoJogador();
        var mensalista = await NovoJogador();
        var estranho = await NovoJogador();
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Monday)));
        await Entrar(mensal.CodigoConvite!, mensalista);

        Assert.Equal(HttpStatusCode.Forbidden, (await Enviar(HttpMethod.Post, $"/mensais/{mensal.Id}/convite", mensalista)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Post, $"/mensais/{mensal.Id}/convite", estranho)).StatusCode);
        var novo = await Ler<CodigoDeConvite>(HttpMethod.Post, $"/mensais/{mensal.Id}/convite", organizador);

        Assert.NotEqual(mensal.CodigoConvite, novo.Codigo);
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Get, $"/convites/{mensal.CodigoConvite}", estranho)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Post, $"/convites/{mensal.CodigoConvite}/entrar", estranho)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Get, $"/mensais/{mensal.Id}", estranho)).StatusCode);
        Assert.Equal(novo.Codigo, (await Ler<MensalResposta>(HttpMethod.Get, $"/mensais/{mensal.Id}", organizador)).CodigoConvite);
        await Entrar(novo.Codigo, estranho);
        Assert.Equal(HttpStatusCode.OK, (await Enviar(HttpMethod.Get, $"/mensais/{mensal.Id}", estranho)).StatusCode);
    }

    [Fact]
    public async Task Convite_do_avulso_solto_e_o_do_mensal_usa_o_do_mensal()
    {
        var organizador = await NovoJogador();
        var amigo = await NovoJogador();
        var quinta = Proximo(DayOfWeek.Thursday);
        var solto = await CriarAvulso(organizador, Dados(quinta, "19:00", 60));
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Sunday)));
        var doMensal = await CriarAvulso(organizador, Dados(quinta, "21:00", 60), mensal.Id);

        var previa = await Ler<ConviteResposta>(HttpMethod.Get, $"/convites/{solto.CodigoConvite}", amigo);
        Assert.Equal((TipoDeJogo.Avulso, solto.Id, NoFuso(quinta, "19:00"), 1), (previa.Tipo, previa.Id, previa.Inicio, previa.Participantes));
        Assert.Null(previa.DiaDaSemana);
        Assert.Equal(new ConviteAceito(TipoDeJogo.Avulso, solto.Id), await Ler<ConviteAceito>(HttpMethod.Post, $"/convites/{solto.CodigoConvite}/entrar", amigo));
        var visto = await Ler<JogoResposta>(HttpMethod.Get, $"/jogos/{solto.Id}", amigo);
        Assert.Equal(OrigemNoJogo.Convidado, visto.Jogadores.Single(j => j.Id == amigo.Id).Origem);
        Assert.Null(visto.CodigoConvite);

        var novo = await Ler<CodigoDeConvite>(HttpMethod.Post, $"/jogos/{solto.Id}/convite", organizador);
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Get, $"/convites/{solto.CodigoConvite}", amigo)).StatusCode);
        Assert.Equal(novo.Codigo, (await Ler<JogoResposta>(HttpMethod.Get, $"/jogos/{solto.Id}", organizador)).CodigoConvite);
        Assert.Equal(HttpStatusCode.Forbidden, (await Enviar(HttpMethod.Post, $"/jogos/{solto.Id}/convite", amigo)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Post, $"/jogos/{doMensal.Id}/convite", organizador)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Get, "/convites/ZZZ-9999", amigo)).StatusCode);
    }

    [Fact]
    public async Task Lotado_vai_para_a_espera_e_quem_sai_libera_a_vaga()
    {
        var organizador = await NovoJogador();
        var amigos = new[] { await NovoJogador(), await NovoJogador(), await NovoJogador() };
        var jogo = await CriarAvulso(organizador, Dados(Proximo(DayOfWeek.Saturday), "16:00", 60, vagas: 2));
        foreach (var amigo in amigos)
            await Entrar(jogo.CodigoConvite!, amigo);

        await Vou(jogo.Id, organizador);
        await Vou(jogo.Id, amigos[0]);
        var segundo = await Vou(jogo.Id, amigos[1]);
        var terceiro = await Vou(jogo.Id, amigos[2]);

        Assert.Equal(1, segundo.MinhaPresenca!.PosicaoNaEspera);
        Assert.Equal(2, terceiro.MinhaPresenca!.PosicaoNaEspera);
        Assert.Equal([organizador.Id, amigos[0].Id, amigos[1].Id, amigos[2].Id], terceiro.Jogadores.Select(j => j.Id));
        Assert.Equal([null, null, 1, 2], terceiro.Jogadores.Select(j => j.PosicaoNaEspera));
        Assert.Equal(1, (await Vou(jogo.Id, amigos[1])).MinhaPresenca!.PosicaoNaEspera); // repetir não perde o lugar

        var depois = await Vou(jogo.Id, amigos[0], RespostaDePresenca.NaoVou);

        Assert.Null(depois.Jogadores.Single(j => j.Id == amigos[1].Id).PosicaoNaEspera);
        Assert.Equal(1, depois.Jogadores.Single(j => j.Id == amigos[2].Id).PosicaoNaEspera);
        var resumo = (await Ler<JogoResumo[]>(HttpMethod.Get, "/jogos/proximos", amigos[2])).Single(j => j.Id == jogo.Id);
        Assert.Equal((2, 2, 1), (resumo.Confirmados, resumo.Vagas, resumo.MinhaPresenca!.PosicaoNaEspera));
    }

    [Fact]
    public async Task Mais_vagas_ao_editar_tira_gente_da_espera()
    {
        var organizador = await NovoJogador();
        var amigo = await NovoJogador();
        var sabado = Proximo(DayOfWeek.Saturday);
        var jogo = await CriarAvulso(organizador, Dados(sabado, "18:00", 60, vagas: 2));
        await Entrar(jogo.CodigoConvite!, amigo);
        await Vou(jogo.Id, organizador);
        await Banco(db => db.Jogos.Where(j => j.Id == jogo.Id).ExecuteUpdateAsync(j => j.SetProperty(x => x.Vagas, 1), Cancelamento));
        Assert.Equal(1, (await Vou(jogo.Id, amigo)).MinhaPresenca!.PosicaoNaEspera);

        var editado = await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}", organizador, new JogoRequisicao(Dados(sabado, "18:00", 60, vagas: 4)));

        Assert.All(editado.Jogadores, j => Assert.Null(j.PosicaoNaEspera));
    }

    [Fact]
    public async Task Organizador_ajusta_a_presenca_e_os_outros_nao()
    {
        var organizador = await NovoJogador();
        var mensalista = await NovoJogador();
        var estranho = await NovoJogador();
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Sunday)));
        await Entrar(mensal.CodigoConvite!, mensalista);
        var jogoId = (await JogosDoMensal(organizador, mensal.Id))[0].Id;
        var rota = $"/jogos/{jogoId}/jogadores/{mensalista.Id}/presenca";

        var ajustado = await Ler<JogoResposta>(HttpMethod.Put, rota, organizador, new PresencaRequisicao(RespostaDePresenca.Vou));

        Assert.Equal(RespostaDePresenca.Vou, ajustado.Jogadores.Single(j => j.Id == mensalista.Id).Resposta);
        Assert.Equal(1, ajustado.Jogadores.Count(j => j.Resposta == RespostaDePresenca.Vou));
        Assert.Equal(HttpStatusCode.Forbidden, (await Enviar(HttpMethod.Put, $"/jogos/{jogoId}/jogadores/{organizador.Id}/presenca", mensalista, new PresencaRequisicao(RespostaDePresenca.NaoVou))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Put, $"/jogos/{jogoId}/jogadores/{estranho.Id}/presenca", organizador, new PresencaRequisicao(RespostaDePresenca.Vou))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Responder(jogoId, estranho, RespostaDePresenca.Vou)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Enviar(HttpMethod.Put, $"/jogos/{jogoId}/presenca", mensalista, new { resposta = "pendente" })).StatusCode);
    }

    [Fact]
    public async Task Presenca_fecha_no_inicio_e_no_jogo_cancelado()
    {
        var organizador = await NovoJogador();
        var comecou = await CriarAvulso(organizador, Dados(Hoje, "00:00", 45));
        var cancelado = await CriarAvulso(organizador, Dados(Proximo(DayOfWeek.Friday), "20:00", 60));
        await Enviar(HttpMethod.Post, $"/jogos/{cancelado.Id}/cancelar", organizador);

        Assert.Equal(HttpStatusCode.Conflict, (await Responder(comecou.Id, organizador, RespostaDePresenca.Vou)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Responder(cancelado.Id, organizador, RespostaDePresenca.Vou)).StatusCode);
    }

    [Fact]
    public async Task Proximas_peladas_traz_meus_jogos_agendados_por_data()
    {
        var eu = await NovoJogador();
        var outro = await NovoJogador();
        var domingo = Proximo(DayOfWeek.Sunday);
        var meuMensal = await CriarMensal(eu, Dados(domingo));
        var meuAvulso = await CriarAvulso(eu, Dados(domingo.AddDays(1), "19:00", 60));
        var cancelado = await CriarAvulso(eu, Dados(domingo.AddDays(2), "19:00", 60));
        await Enviar(HttpMethod.Post, $"/jogos/{cancelado.Id}/cancelar", eu);
        var mensalDoOutro = await CriarMensal(outro, Dados(domingo, "18:00"));
        await CriarAvulso(outro, Dados(domingo, "20:00", 60));
        await Entrar(mensalDoOutro.CodigoConvite!, eu);
        await Banco(db => db.Jogos.Where(j => j.MensalId == meuMensal.Id).ExecuteDeleteAsync(Cancelamento)); // a leitura gera de novo

        var proximos = await Ler<JogoResumo[]>(HttpMethod.Get, "/jogos/proximos", eu);

        Assert.Equal(9, proximos.Length); // 4 do meu mensal, 4 do mensal em que entrei e o meu avulso
        Assert.Equal(proximos.OrderBy(j => j.Inicio).Select(j => j.Id), proximos.Select(j => j.Id));
        Assert.Contains(proximos, j => j.Id == meuAvulso.Id);
        Assert.DoesNotContain(proximos, j => j.Id == cancelado.Id);
        Assert.Equal(4, proximos.Count(j => j.MensalId == meuMensal.Id));
        Assert.Equal(4, proximos.Count(j => j.MensalId == mensalDoOutro.Id && j.MinhaPresenca!.Resposta == RespostaDePresenca.Pendente));
        Assert.Equal(meuMensal.Nome, proximos[0].NomeDoMensal);
    }
}

using System.Net;
using FutMoleque.Api.Funcionalidades.Jogos;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Testes;

/// <summary>Busca de peladas e solicitações para entrar (Issue #65).</summary>
public class SolicitacoesTestes(FabricaDaApi fabrica) : TestesDeJogos(fabrica)
{
    private static string NomeUnico(string nome) => $"{nome} {Guid.NewGuid():N}"[..30];

    [Fact]
    public async Task Busca_acha_mensal_e_avulso_pelo_nome_sem_acento_e_pelo_codigo()
    {
        var organizador = await NovoJogador();
        var eu = await NovoJogadorCompleto();
        var nome = NomeUnico("Fut do Céu");
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Sunday), nome: nome));
        var avulso = await CriarAvulso(organizador, nome);

        var achadas = await Buscar(eu, nome.Replace("Céu", "ceu").ToLowerInvariant());
        Assert.Equal([(TipoDeJogo.Mensal, mensal.Id), (TipoDeJogo.Avulso, avulso.Id)], achadas.Select(p => (p.Tipo, p.Id)));
        Assert.All(achadas, p => Assert.Equal((organizador.Nome, 1, false, false), (p.Organizador, p.Participantes, p.Participo, p.JaPedi)));

        Assert.Equal(mensal.Id, Assert.Single(await Buscar(eu, mensal.CodigoConvite!.ToLowerInvariant())).Id);
        Assert.Equal(avulso.Id, Assert.Single(await Buscar(eu, avulso.CodigoConvite!)).Id);
        Assert.True(Assert.Single(await Buscar(organizador, avulso.CodigoConvite!)).Participo);
        Assert.Empty(await Buscar(eu, "fu"));
    }

    [Fact]
    public async Task Pedido_aparece_so_para_os_admins_e_aceito_vira_mensalista_nos_proximos_jogos()
    {
        var organizador = await NovoJogador();
        var mensalista = await NovoJogador();
        var eu = await NovoJogadorCompleto();
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Sunday)));
        await EntrarNoMensal(mensal.Id, mensalista);

        await Pedir(eu, TipoDeJogo.Mensal, mensal.Id);
        await Pedir(eu, TipoDeJogo.Mensal, mensal.Id); // de novo: não duplica

        var pendente = Assert.Single(await Pendentes(organizador));
        Assert.Equal((mensal.Id, mensal.Nome, eu.Id, eu.Nome), (pendente.PeladaId, pendente.NomeDaPelada, pendente.JogadorId, pendente.Jogador));
        Assert.Empty(await Pendentes(mensalista));
        Assert.Empty(await Pendentes(eu));
        Assert.True(Assert.Single(await Buscar(eu, mensal.CodigoConvite!)).JaPedi);
        Assert.Equal(HttpStatusCode.NotFound, await Responder(mensalista, pendente.Id, "aceitar"));
        Assert.Equal(HttpStatusCode.NotFound, await Responder(eu, pendente.Id, "aceitar"));

        Assert.Equal(HttpStatusCode.NoContent, await Responder(organizador, pendente.Id, "aceitar"));

        Assert.Empty(await Pendentes(organizador));
        Assert.Equal(PapelNoMensal.Mensalista, (await Ler<MensalResposta>(HttpMethod.Get, $"/mensais/{mensal.Id}", eu)).MeuPapel);
        Assert.Equal(4, (await JogosDoMensal(eu, mensal.Id)).Length);
        var repetido = await Enviar(HttpMethod.Post, "/solicitacoes", eu, new SolicitacaoRequisicao(TipoDeJogo.Mensal, mensal.Id));
        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);
        Assert.Equal(organizador.Id, await Banco(db => db.Solicitacoes.Where(s => s.Id == pendente.Id).Select(s => s.RespondidaPorId).SingleAsync(Cancelamento)));
    }

    [Fact]
    public async Task Admins_respondendo_ao_mesmo_tempo_so_a_primeira_resposta_vale()
    {
        var organizador = await NovoJogador();
        var admin = await NovoJogador();
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Sunday)));
        await EntrarNoMensal(mensal.Id, admin);
        await Ler<MembroDoMensal[]>(HttpMethod.Put, $"/mensais/{mensal.Id}/administradores", organizador, new AdministradoresRequisicao([admin.Id]));

        for (var rodada = 0; rodada < 5; rodada++)
        {
            var eu = await NovoJogadorCompleto();
            await Pedir(eu, TipoDeJogo.Mensal, mensal.Id);
            var id = Assert.Single(await Pendentes(admin)).Id;

            var respostas = await Task.WhenAll(Responder(organizador, id, "aceitar"), Responder(admin, id, "recusar"), Responder(admin, id, "aceitar"));

            Assert.Single(respostas, HttpStatusCode.NoContent);
            Assert.Equal(2, respostas.Count(r => r == HttpStatusCode.Conflict));
            var situacao = await Banco(db => db.Solicitacoes.Where(s => s.Id == id).Select(s => s.Situacao).SingleAsync(Cancelamento));
            var entrou = (await Enviar(HttpMethod.Get, $"/mensais/{mensal.Id}", eu)).StatusCode == HttpStatusCode.OK;
            Assert.Equal(situacao == SituacaoDaSolicitacao.Aceita, entrou);
            Assert.Equal(respostas[1] == HttpStatusCode.NoContent, situacao == SituacaoDaSolicitacao.Recusada);
            Assert.Empty(await Pendentes(organizador));
        }
    }

    [Fact]
    public async Task Avulso_recusado_nao_entra_pode_pedir_de_novo_e_aceito_vira_convidado()
    {
        var organizador = await NovoJogador();
        var eu = await NovoJogadorCompleto();
        var avulso = await CriarAvulso(organizador, "Racha solto");
        await Pedir(eu, TipoDeJogo.Avulso, avulso.Id);
        Assert.Equal(HttpStatusCode.NoContent, await Responder(organizador, Assert.Single(await Pendentes(organizador)).Id, "recusar"));
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Get, $"/jogos/{avulso.Id}", eu)).StatusCode);

        await Pedir(eu, TipoDeJogo.Avulso, avulso.Id);
        Assert.Equal(HttpStatusCode.NoContent, await Responder(organizador, Assert.Single(await Pendentes(organizador)).Id, "aceitar"));

        var jogo = await Ler<JogoResposta>(HttpMethod.Get, $"/jogos/{avulso.Id}", eu);
        Assert.Equal(RespostaDePresenca.Pendente, jogo.MinhaPresenca!.Resposta);
    }

    [Fact]
    public async Task Entrar_pelo_convite_ou_ser_adicionado_fecha_o_pedido()
    {
        var organizador = await NovoJogador();
        var peloConvite = await NovoJogadorCompleto();
        var adicionado = await NovoJogadorCompleto();
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Sunday)));
        var avulso = await CriarAvulso(organizador, "Racha solto");
        await Pedir(peloConvite, TipoDeJogo.Mensal, mensal.Id);
        await Pedir(adicionado, TipoDeJogo.Avulso, avulso.Id);
        Assert.Equal(2, (await Pendentes(organizador)).Length);

        await Enviar(HttpMethod.Post, $"/convites/{mensal.CodigoConvite}/entrar", peloConvite);
        await Enviar(HttpMethod.Post, $"/jogos/{avulso.Id}/jogadores", organizador, new JogadorRequisicao(adicionado.Id));

        Assert.Empty(await Pendentes(organizador));
    }

    [Fact]
    public async Task Sem_cadastro_completo_ou_pelada_que_nao_existe_nao_pede()
    {
        var organizador = await NovoJogador();
        var semCadastro = await NovoJogador();
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Sunday)));

        var incompleto = await Enviar(HttpMethod.Post, "/solicitacoes", semCadastro, new SolicitacaoRequisicao(TipoDeJogo.Mensal, mensal.Id));
        Assert.Equal(HttpStatusCode.Conflict, incompleto.StatusCode);
        var inexistente = await Enviar(HttpMethod.Post, "/solicitacoes", await NovoJogadorCompleto(), new SolicitacaoRequisicao(TipoDeJogo.Avulso, mensal.Id));
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
    }

    [Fact]
    public async Task Responder_enquanto_a_pessoa_entra_por_outro_caminho_nunca_da_erro_e_ela_entra()
    {
        var organizador = await NovoJogador();
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Sunday)));
        var avulso = await CriarAvulso(organizador, "Racha solto");

        for (var rodada = 0; rodada < 8; rodada++)
        {
            var eu = await NovoJogadorCompleto();
            var resposta = rodada % 2 == 0 ? "recusar" : "aceitar";
            await Pedir(eu, TipoDeJogo.Mensal, mensal.Id);
            await Pedir(eu, TipoDeJogo.Avulso, avulso.Id);
            var pedidos = await Pendentes(organizador);
            var jogador = new JogadorRequisicao(eu.Id);

            var entradas = new[]
            {
                Enviar(HttpMethod.Post, $"/convites/{mensal.CodigoConvite}/entrar", eu),
                Enviar(HttpMethod.Post, $"/jogos/{avulso.Id}/jogadores", organizador, jogador),
                Enviar(HttpMethod.Post, $"/mensais/{mensal.Id}/membros", organizador, jogador),
            };
            var respostas = await Task.WhenAll(pedidos.Select(p => Responder(organizador, p.Id, resposta)));

            Assert.All(await Task.WhenAll(entradas), r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
            Assert.All(respostas, r => Assert.Contains(r, new[] { HttpStatusCode.NoContent, HttpStatusCode.Conflict }));
            Assert.Equal(HttpStatusCode.OK, (await Enviar(HttpMethod.Get, $"/mensais/{mensal.Id}", eu)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await Enviar(HttpMethod.Get, $"/jogos/{avulso.Id}", eu)).StatusCode);
            Assert.Empty(await Pendentes(organizador));
        }
    }

    [Fact]
    public async Task Busca_nao_mostra_o_email_do_organizador_sem_nome_e_aceita_qualquer_texto()
    {
        var organizador = await NovoJogador();
        var eu = await NovoJogadorCompleto();
        var nome = NomeUnico("Fut 100%");
        await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Sunday), nome: nome));
        await CriarAvulso(organizador, nome);
        await Banco(db => db.Users.Where(u => u.Id == organizador.Id)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.Nome, (string?)null).SetProperty(x => x.Apelido, (string?)null), Cancelamento));

        Assert.Equal(["Jogador", "Jogador"], (await Buscar(eu, nome)).Select(p => p.Organizador));
        Assert.Empty(await Buscar(eu, nome.Replace('0', '_')));
        Assert.Equal(2, (await Buscar(eu, nome + "\0")).Length);
    }

    [Fact]
    public async Task Tirado_do_avulso_nao_o_acha_nem_pede_e_avulso_cancelado_some_das_solicitacoes()
    {
        var organizador = await NovoJogador();
        var tirado = await NovoJogadorCompleto();
        var pedindo = await NovoJogadorCompleto();
        var avulso = await CriarAvulso(organizador, "Racha solto");
        await Enviar(HttpMethod.Post, $"/jogos/{avulso.Id}/jogadores", organizador, new JogadorRequisicao(tirado.Id));
        await Enviar(HttpMethod.Delete, $"/jogos/{avulso.Id}/jogadores/{tirado.Id}", organizador);

        Assert.Empty(await Buscar(tirado, avulso.CodigoConvite!));
        Assert.Equal(HttpStatusCode.NotFound,
            (await Enviar(HttpMethod.Post, "/solicitacoes", tirado, new SolicitacaoRequisicao(TipoDeJogo.Avulso, avulso.Id))).StatusCode);

        await Pedir(pedindo, TipoDeJogo.Avulso, avulso.Id);
        var pedido = Assert.Single(await Pendentes(organizador)).Id;
        await Enviar(HttpMethod.Post, $"/jogos/{avulso.Id}/cancelar", organizador);
        Assert.Empty(await Pendentes(organizador));
        Assert.Equal(HttpStatusCode.Conflict, await Responder(organizador, pedido, "aceitar"));
    }

    [Fact]
    public async Task Quem_deixou_de_ser_admin_nao_ve_nem_responde()
    {
        var organizador = await NovoJogador();
        var admin = await NovoJogador();
        var eu = await NovoJogadorCompleto();
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Sunday)));
        await EntrarNoMensal(mensal.Id, admin);
        await Administradores([admin.Id]);
        await Pedir(eu, TipoDeJogo.Mensal, mensal.Id);
        var pedido = Assert.Single(await Pendentes(admin)).Id;

        await Administradores([]);

        Assert.Empty(await Pendentes(admin));
        Assert.Equal(HttpStatusCode.NotFound, await Responder(admin, pedido, "aceitar"));

        Task Administradores(Guid[] ids) =>
            Ler<MembroDoMensal[]>(HttpMethod.Put, $"/mensais/{mensal.Id}/administradores", organizador, new AdministradoresRequisicao(ids));
    }

    private Task<JogoResposta> CriarAvulso(JogadorDeTeste organizador, string nome) =>
        Ler<JogoResposta>(HttpMethod.Post, "/jogos", organizador, new AvulsoRequisicao(null, Dados(Proximo(DayOfWeek.Friday), nome: nome)), HttpStatusCode.Created);

    private Task<PeladaEncontrada[]> Buscar(JogadorDeTeste quem, string termo) =>
        Ler<PeladaEncontrada[]>(HttpMethod.Get, $"/peladas?busca={Uri.EscapeDataString(termo)}", quem);

    private Task<SolicitacaoResposta[]> Pendentes(JogadorDeTeste quem) => Ler<SolicitacaoResposta[]>(HttpMethod.Get, "/solicitacoes", quem);

    private async Task Pedir(JogadorDeTeste quem, TipoDeJogo tipo, Guid peladaId) =>
        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(HttpMethod.Post, "/solicitacoes", quem, new SolicitacaoRequisicao(tipo, peladaId))).StatusCode);

    private async Task<HttpStatusCode> Responder(JogadorDeTeste admin, Guid id, string resposta) =>
        (await Enviar(HttpMethod.Post, $"/solicitacoes/{id}/{resposta}", admin)).StatusCode;
}

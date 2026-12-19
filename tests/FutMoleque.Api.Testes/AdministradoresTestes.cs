using System.Net;
using System.Net.Http.Json;
using FutMoleque.Api.Funcionalidades.Jogos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Testes;

/// <summary>Administradores, adicionar e remover jogador (Issue #56), antes do jogo começar.</summary>
public class AdministradoresTestes(FabricaDaApi fabrica) : TestesDeJogos(fabrica)
{
    private Task<HttpResponseMessage> DefinirAdmins(string rota, JogadorDeTeste quem, params Guid[] ids) =>
        Enviar(HttpMethod.Put, $"{rota}/administradores", quem, new AdministradoresRequisicao(ids));

    private async Task<MensalResposta> MensalComMembros(JogadorDeTeste organizador, params JogadorDeTeste[] mensalistas)
    {
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Sunday)));
        foreach (var mensalista in mensalistas)
            await Ler<ConviteAceito>(HttpMethod.Post, $"/convites/{mensal.CodigoConvite}/entrar", mensalista);
        return mensal;
    }

    private static async Task AssertCampo(HttpResponseMessage resposta, string campo)
    {
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<ValidationProblemDetails>(Cancelamento);
        Assert.Contains(campo, problema!.Errors.Keys);
    }

    [Fact]
    public async Task Administrador_do_mensal_faz_o_que_o_organizador_faz_e_vale_no_avulso_do_mensal()
    {
        var organizador = await NovoJogador();
        var admin = await NovoJogador();
        var mensalista = await NovoJogador();
        var mensal = await MensalComMembros(organizador, admin, mensalista);
        var rota = $"/mensais/{mensal.Id}";

        var membros = await Ler<MembroDoMensal[]>(await DefinirAdmins(rota, organizador, admin.Id));

        Assert.Equal([organizador.Id, admin.Id, mensalista.Id], membros.Select(m => m.Id));
        Assert.Equal([PapelNoMensal.Organizador, PapelNoMensal.Administrador, PapelNoMensal.Mensalista], membros.Select(m => m.Papel));
        Assert.Equal(membros, await Ler<MembroDoMensal[]>(HttpMethod.Get, $"{rota}/membros", mensalista));
        var visto = await Ler<MensalResposta>(HttpMethod.Get, rota, admin);
        Assert.Equal((PapelNoMensal.Administrador, true), (visto.MeuPapel, visto.SouAdministrador));
        Assert.NotNull(visto.CodigoConvite);
        var doMensalista = await Ler<MensalResposta>(HttpMethod.Get, rota, mensalista);
        Assert.Equal((false, null), (doMensalista.SouAdministrador, doMensalista.CodigoConvite));

        await Ler<MensalResposta>(HttpMethod.Put, rota, admin, CorpoDoMensal(Dados(Proximo(DayOfWeek.Sunday), vagas: 16)));
        await Ler<CodigoDeConvite>(HttpMethod.Post, $"{rota}/convite", admin);
        var avulso = await Ler<JogoResposta>(HttpMethod.Post, "/jogos", admin,
            new AvulsoRequisicao(mensal.Id, Dados(Proximo(DayOfWeek.Thursday), "21:00", 60)), HttpStatusCode.Created);
        var ajustado = await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{avulso.Id}/jogadores/{mensalista.Id}/presenca", admin,
            new PresencaRequisicao(RespostaDePresenca.Vou));

        Assert.Equal((false, true), (ajustado.SouOrganizador, ajustado.SouAdministrador));
        Assert.Null(ajustado.CodigoConvite); // o avulso do mensal usa o convite do mensal
        Assert.Equal([true, true, false], ajustado.Jogadores.OrderBy(j => j.Id == organizador.Id ? 0 : j.Id == admin.Id ? 1 : 2).Select(j => j.Administrador));
        Assert.Equal(OrigemNoJogo.Mensalista, ajustado.Jogadores.Single(j => j.Id == admin.Id).Origem);
        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(HttpMethod.Post, $"/jogos/{avulso.Id}/cancelar", admin)).StatusCode);
    }

    [Fact]
    public async Task Mensalista_comum_recebe_403_e_quem_nao_e_do_mensal_404()
    {
        var organizador = await NovoJogador();
        var mensalista = await NovoJogador();
        var estranho = await NovoJogador();
        var novato = await NovoJogadorCompleto();
        var mensal = await MensalComMembros(organizador, mensalista);
        var rota = $"/mensais/{mensal.Id}";
        var jogoId = (await JogosDoMensal(organizador, mensal.Id))[0].Id;

        Assert.Equal(HttpStatusCode.Forbidden, (await DefinirAdmins(rota, mensalista, mensalista.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Enviar(HttpMethod.Put, rota, mensalista, CorpoDoMensal(Dados(Proximo(DayOfWeek.Sunday))))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Enviar(HttpMethod.Post, $"{rota}/membros", mensalista, new JogadorRequisicao(novato.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Enviar(HttpMethod.Delete, $"{rota}/membros/{organizador.Id}", mensalista)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Enviar(HttpMethod.Post, $"/jogos/{jogoId}/jogadores", mensalista, new JogadorRequisicao(novato.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Enviar(HttpMethod.Delete, $"/jogos/{jogoId}/jogadores/{organizador.Id}", mensalista)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await DefinirAdmins(rota, estranho, estranho.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Post, $"/jogos/{jogoId}/jogadores", estranho, new JogadorRequisicao(novato.Id))).StatusCode);
    }

    [Fact]
    public async Task Organizador_segue_organizador_e_admin_tira_outro_admin()
    {
        var organizador = await NovoJogador();
        var primeiro = await NovoJogador();
        var segundo = await NovoJogador();
        var estranho = await NovoJogador();
        var mensal = await MensalComMembros(organizador, primeiro, segundo);
        var rota = $"/mensais/{mensal.Id}";
        await Ler<MembroDoMensal[]>(await DefinirAdmins(rota, organizador, primeiro.Id, segundo.Id));

        var semOSegundo = await Ler<MembroDoMensal[]>(await DefinirAdmins(rota, primeiro, primeiro.Id));
        var semNinguem = await Ler<MembroDoMensal[]>(await DefinirAdmins(rota, primeiro, organizador.Id));

        Assert.Equal(PapelNoMensal.Mensalista, semOSegundo.Single(m => m.Id == segundo.Id).Papel);
        Assert.Equal([PapelNoMensal.Organizador, PapelNoMensal.Mensalista, PapelNoMensal.Mensalista], semNinguem.Select(m => m.Papel));
        Assert.Equal(HttpStatusCode.Forbidden, (await DefinirAdmins(rota, primeiro, primeiro.Id)).StatusCode);
        await AssertCampo(await DefinirAdmins(rota, organizador, estranho.Id), nameof(AdministradoresRequisicao.UsuarioIds));
        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Delete, $"{rota}/membros/{organizador.Id}", organizador)).StatusCode);
        var jogoId = (await JogosDoMensal(organizador, mensal.Id))[0].Id;
        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Delete, $"/jogos/{jogoId}/jogadores/{organizador.Id}", organizador)).StatusCode);
    }

    [Fact]
    public async Task Admin_adiciona_e_remove_do_mensal_e_dos_jogos_que_nao_comecaram()
    {
        var organizador = await NovoJogador();
        var admin = await NovoJogador();
        var novato = await NovoJogadorCompleto();
        var semCadastro = await NovoJogador();
        var mensal = await MensalComMembros(organizador, admin);
        var rota = $"/mensais/{mensal.Id}";
        await Ler<MembroDoMensal[]>(await DefinirAdmins(rota, organizador, admin.Id));

        var membros = await Ler<MembroDoMensal[]>(HttpMethod.Post, $"{rota}/membros", admin, new JogadorRequisicao(novato.Id));
        await Ler<MembroDoMensal[]>(HttpMethod.Post, $"{rota}/membros", admin, new JogadorRequisicao(novato.Id));

        Assert.Equal((novato.Id, PapelNoMensal.Mensalista), (membros[^1].Id, membros[^1].Papel));
        Assert.Equal(3, (await Ler<MembroDoMensal[]>(HttpMethod.Get, $"{rota}/membros", novato)).Length);
        var jogos = await JogosDoMensal(novato, mensal.Id);
        Assert.Equal(4, jogos.Length);
        Assert.All(jogos, jogo => Assert.Equal(RespostaDePresenca.Pendente, jogo.MinhaPresenca!.Resposta));
        await AssertCampo(await Enviar(HttpMethod.Post, $"{rota}/membros", admin, new JogadorRequisicao(semCadastro.Id)), nameof(JogadorRequisicao.UsuarioId));
        await AssertCampo(await Enviar(HttpMethod.Post, $"{rota}/membros", admin, new JogadorRequisicao(Guid.NewGuid())), nameof(JogadorRequisicao.UsuarioId));

        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(HttpMethod.Delete, $"{rota}/membros/{novato.Id}", admin)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Get, rota, novato)).StatusCode);
        Assert.Empty(await JogosDoMensal(novato, mensal.Id));
        Assert.Equal(0, await Banco(db => db.Jogos.Where(j => j.MensalId == mensal.Id).SelectMany(j => j.Jogadores).CountAsync(j => j.UsuarioId == novato.Id, Cancelamento)));
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Delete, $"{rota}/membros/{novato.Id}", admin)).StatusCode);
    }

    [Fact]
    public async Task Admins_do_avulso_solto_e_o_jogo_do_mensal_usa_os_do_mensal()
    {
        var organizador = await NovoJogador();
        var amigo = await NovoJogador();
        var outro = await NovoJogador();
        var estranho = await NovoJogador();
        var avulso = await Ler<JogoResposta>(HttpMethod.Post, "/jogos", organizador,
            new AvulsoRequisicao(null, Dados(Proximo(DayOfWeek.Wednesday), "20:00", 60)), HttpStatusCode.Created);
        foreach (var jogador in new[] { amigo, outro })
            await Ler<ConviteAceito>(HttpMethod.Post, $"/convites/{avulso.CodigoConvite}/entrar", jogador);
        var rota = $"/jogos/{avulso.Id}";

        var definido = await Ler<JogoResposta>(await DefinirAdmins(rota, organizador, amigo.Id));

        Assert.Equal([true, true, false], definido.Jogadores.OrderBy(j => j.Id == organizador.Id ? 0 : j.Id == amigo.Id ? 1 : 2).Select(j => j.Administrador));
        var visto = await Ler<JogoResposta>(HttpMethod.Get, rota, amigo);
        Assert.Equal((false, true), (visto.SouOrganizador, visto.SouAdministrador));
        Assert.NotNull(visto.CodigoConvite);
        Assert.Null((await Ler<JogoResposta>(HttpMethod.Get, rota, outro)).CodigoConvite);
        await Ler<CodigoDeConvite>(HttpMethod.Post, $"{rota}/convite", amigo);
        Assert.Equal(HttpStatusCode.Forbidden, (await DefinirAdmins(rota, outro, outro.Id)).StatusCode);
        await AssertCampo(await DefinirAdmins(rota, amigo, estranho.Id), nameof(AdministradoresRequisicao.UsuarioIds));
        var semAmigo = await Ler<JogoResposta>(await DefinirAdmins(rota, amigo, organizador.Id));
        Assert.False(semAmigo.SouAdministrador);
        Assert.True(semAmigo.Jogadores.Single(j => j.Id == organizador.Id).Administrador);

        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Sunday)));
        var doMensal = (await JogosDoMensal(organizador, mensal.Id))[0].Id;
        Assert.Equal(HttpStatusCode.Conflict, (await DefinirAdmins($"/jogos/{doMensal}", organizador, organizador.Id)).StatusCode);
    }

    [Fact]
    public async Task Adicionar_antes_do_inicio_segue_a_lotacao_e_remover_faz_a_espera_andar()
    {
        var organizador = await NovoJogador();
        var primeiro = await NovoJogadorCompleto();
        var segundo = await NovoJogadorCompleto();
        var semCadastro = await NovoJogador();
        var avulso = await Ler<JogoResposta>(HttpMethod.Post, "/jogos", organizador,
            new AvulsoRequisicao(null, Dados(Proximo(DayOfWeek.Tuesday), "19:00", 60, vagas: 2)), HttpStatusCode.Created);
        var rota = $"/jogos/{avulso.Id}";
        await Ler<JogoResposta>(HttpMethod.Put, $"{rota}/presenca", organizador, new PresencaRequisicao(RespostaDePresenca.Vou));

        var comPrimeiro = await Ler<JogoResposta>(HttpMethod.Post, $"{rota}/jogadores", organizador, new JogadorRequisicao(primeiro.Id));
        await Ler<JogoResposta>(HttpMethod.Post, $"{rota}/jogadores", organizador, new JogadorRequisicao(segundo.Id));
        var deNovo = await Ler<JogoResposta>(HttpMethod.Post, $"{rota}/jogadores", organizador, new JogadorRequisicao(segundo.Id));

        var adicionado = comPrimeiro.Jogadores.Single(j => j.Id == primeiro.Id);
        Assert.Equal((OrigemNoJogo.Convidado, RespostaDePresenca.Vou, (int?)null), (adicionado.Origem, adicionado.Resposta, adicionado.PosicaoNaEspera));
        Assert.Equal(1, deNovo.Jogadores.Single(j => j.Id == segundo.Id).PosicaoNaEspera);
        Assert.Equal(RespostaDePresenca.Vou, (await Ler<JogoResposta>(HttpMethod.Get, rota, primeiro)).MinhaPresenca!.Resposta);
        await AssertCampo(await Enviar(HttpMethod.Post, $"{rota}/jogadores", organizador, new JogadorRequisicao(semCadastro.Id)), nameof(JogadorRequisicao.UsuarioId));

        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(HttpMethod.Delete, $"{rota}/jogadores/{primeiro.Id}", organizador)).StatusCode);

        var depois = await Ler<JogoResposta>(HttpMethod.Get, rota, organizador);
        Assert.DoesNotContain(depois.Jogadores, j => j.Id == primeiro.Id);
        Assert.Null(depois.Jogadores.Single(j => j.Id == segundo.Id).PosicaoNaEspera);
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Get, rota, primeiro)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Delete, $"{rota}/jogadores/{primeiro.Id}", organizador)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Delete, $"{rota}/jogadores/{organizador.Id}", organizador)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(HttpMethod.Post, $"{rota}/cancelar", organizador)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Post, $"{rota}/jogadores", organizador, new JogadorRequisicao(primeiro.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Delete, $"{rota}/jogadores/{segundo.Id}", organizador)).StatusCode);
    }
}

/// <summary>Admins com o jogo rolando e depois do fim (relógio falso).</summary>
public class AdministradoresDuranteOJogoTestes(FabricaComRelogio fabrica) : TestesDeJogos(fabrica), IClassFixture<FabricaComRelogio>
{
    private readonly RelogioFalso relogio = fabrica.Relogio;

    private async Task<JogadorDeTeste[]> Andar(DateTimeOffset instante, params JogadorDeTeste[] jogadores)
    {
        relogio.Agora = instante;
        return await Task.WhenAll(jogadores.Select(TokenNovo));
    }

    [Fact]
    public async Task Com_o_jogo_rolando_o_admin_confirma_sem_limite_e_depois_do_fim_a_lista_congela()
    {
        relogio.Agora = DateTimeOffset.UtcNow;
        var organizador = await NovoJogador();
        var naEspera = await NovoJogador();
        var atrasado = await NovoJogadorCompleto();
        var avulso = await Ler<JogoResposta>(HttpMethod.Post, "/jogos", organizador,
            new AvulsoRequisicao(null, Dados(Proximo(DayOfWeek.Friday), "21:00", 60, vagas: 2)), HttpStatusCode.Created);
        var rota = $"/jogos/{avulso.Id}";
        await Banco(db => db.Jogos.Where(j => j.Id == avulso.Id).ExecuteUpdateAsync(j => j.SetProperty(x => x.Vagas, 1), Cancelamento));
        await Ler<ConviteAceito>(HttpMethod.Post, $"/convites/{avulso.CodigoConvite}/entrar", naEspera);
        await Ler<JogoResposta>(HttpMethod.Put, $"{rota}/presenca", organizador, new PresencaRequisicao(RespostaDePresenca.Vou));
        Assert.Equal(1, (await Ler<JogoResposta>(HttpMethod.Put, $"{rota}/presenca", naEspera, new PresencaRequisicao(RespostaDePresenca.Vou))).MinhaPresenca!.PosicaoNaEspera);

        var tokens = await Andar(avulso.Inicio.AddMinutes(10), organizador, naEspera);
        (organizador, naEspera) = (tokens[0], tokens[1]);
        await Ler<JogoResposta>(HttpMethod.Post, $"{rota}/jogadores", organizador, new JogadorRequisicao(atrasado.Id));
        var rolando = await Ler<JogoResposta>(HttpMethod.Put, $"{rota}/jogadores/{naEspera.Id}/presenca", organizador, new PresencaRequisicao(RespostaDePresenca.Vou));

        Assert.Equal(SituacaoDoJogo.EmAndamento, rolando.Situacao);
        Assert.All(rolando.Jogadores, j => Assert.Equal((RespostaDePresenca.Vou, (int?)null), (j.Resposta, j.PosicaoNaEspera)));
        Assert.Equal(3, rolando.Jogadores.Length);
        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(HttpMethod.Delete, $"{rota}/jogadores/{naEspera.Id}", organizador)).StatusCode);

        organizador = (await Andar(avulso.Fim, organizador))[0];
        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Post, $"{rota}/jogadores", organizador, new JogadorRequisicao(naEspera.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Delete, $"{rota}/jogadores/{atrasado.Id}", organizador)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Put, $"{rota}/jogadores/{atrasado.Id}/presenca", organizador, new PresencaRequisicao(RespostaDePresenca.NaoVou))).StatusCode);
        Assert.Equal(2, (await Ler<JogoResposta>(HttpMethod.Get, rota, organizador)).Jogadores.Length);
    }

    [Fact]
    public async Task Remover_do_mensal_tira_dos_jogos_futuros_e_nao_do_que_ja_comecou()
    {
        relogio.Agora = DateTimeOffset.UtcNow;
        var organizador = await NovoJogador();
        var mensalista = await NovoJogador();
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Sunday)));
        await Ler<ConviteAceito>(HttpMethod.Post, $"/convites/{mensal.CodigoConvite}/entrar", mensalista);
        var primeiro = (await JogosDoMensal(organizador, mensal.Id))[0];

        organizador = (await Andar(primeiro.Inicio.AddMinutes(5), organizador))[0];
        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(HttpMethod.Delete, $"/mensais/{mensal.Id}/membros/{mensalista.Id}", organizador)).StatusCode);

        var jogosDele = await Banco(db => db.Jogos.Where(j => j.MensalId == mensal.Id && j.Jogadores.Any(x => x.UsuarioId == mensalista.Id))
            .Select(j => j.Id).ToListAsync(Cancelamento));
        Assert.Equal([primeiro.Id], jogosDele);
    }
}

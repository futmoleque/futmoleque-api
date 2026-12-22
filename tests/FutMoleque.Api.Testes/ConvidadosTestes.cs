using System.Net;
using FutMoleque.Api.Funcionalidades.Jogos;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Testes;

/// <summary>Convidar vários para o jogo de uma vez (Issue #69): pendentes, tudo ou nada, só antes do início.</summary>
public class ConvidadosTestes(FabricaComRelogio fabrica) : TestesDaPartida(fabrica)
{
    private Task<HttpResponseMessage> Convidar(Guid jogoId, JogadorDeTeste quem, params Guid[] ids) =>
        Enviar(HttpMethod.Post, $"/jogos/{jogoId}/convidados", quem, new ConvidadosRequisicao(ids));

    [Fact]
    public async Task Entram_pendentes_e_quem_ja_esta_fica_como_esta()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        var (a, b) = (await NovoJogadorCompleto("Ana Souza"), await NovoJogadorCompleto("Beto Lima"));

        var resposta = await Ler<JogoResposta>(await Convidar(jogo.Id, confirmados[0], a.Id, b.Id, a.Id, confirmados[1].Id));

        Assert.Equal(4, resposta.Jogadores.Length);
        foreach (var (novo, nome) in new[] { (a, "Ana Souza"), (b, "Beto Lima") })
        {
            var linha = resposta.Jogadores.Single(j => j.Id == novo.Id);
            Assert.Equal((OrigemNoJogo.Convidado, RespostaDePresenca.Pendente, novo.Nome, nome), (linha.Origem, linha.Resposta, linha.Nome, linha.NomeCompleto));
        }
        Assert.Equal(RespostaDePresenca.Vou, resposta.Jogadores.Single(j => j.Id == confirmados[1].Id).Resposta);

        // O convidado vê o jogo e responde do lado dele.
        Assert.Contains(await Ler<JogoResumo[]>(HttpMethod.Get, "/jogos/proximos", a), j => j.Id == jogo.Id && !j.SouParticipante);
        await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/presenca", a, new PresencaRequisicao(RespostaDePresenca.Vou));
        var deNovo = await Ler<JogoResposta>(await Convidar(jogo.Id, confirmados[0], a.Id));
        Assert.Equal(RespostaDePresenca.Vou, deNovo.Jogadores.Single(j => j.Id == a.Id).Resposta);
    }

    [Fact]
    public async Task Tudo_ou_nada_quando_um_nao_existe_ou_nao_completou_o_cadastro()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(1);
        var completo = await NovoJogadorCompleto();
        var incompleto = await NovoJogador();

        foreach (var invalido in new[] { Guid.NewGuid(), incompleto.Id })
        {
            var resposta = await Convidar(jogo.Id, confirmados[0], completo.Id, invalido);
            Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
            Assert.Contains("UsuarioIds", await resposta.Content.ReadAsStringAsync(Cancelamento));
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await Convidar(jogo.Id, confirmados[0])).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Convidar(jogo.Id, confirmados[0], [.. Enumerable.Range(0, 21).Select(_ => Guid.NewGuid())])).StatusCode);

        Assert.Single((await Ler<JogoResposta>(HttpMethod.Get, $"/jogos/{jogo.Id}", confirmados[0])).Jogadores);
    }

    [Fact]
    public async Task Removido_volta_pendente()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(1);
        var tirado = await NovoJogadorCompleto();
        await Ler<JogoResposta>(HttpMethod.Post, $"/jogos/{jogo.Id}/jogadores", confirmados[0], new JogadorRequisicao(tirado.Id));
        Assert.Equal(HttpStatusCode.NoContent, await Status(HttpMethod.Delete, $"/jogos/{jogo.Id}/jogadores/{tirado.Id}", confirmados[0]));
        Assert.Equal(HttpStatusCode.NotFound, await Status(HttpMethod.Get, $"/jogos/{jogo.Id}", tirado));

        var resposta = await Ler<JogoResposta>(await Convidar(jogo.Id, confirmados[0], tirado.Id));

        Assert.Equal(RespostaDePresenca.Pendente, resposta.Jogadores.Single(j => j.Id == tirado.Id).Resposta);
        Assert.Equal(HttpStatusCode.OK, await Status(HttpMethod.Get, $"/jogos/{jogo.Id}", tirado));
    }

    [Fact]
    public async Task So_admin_e_so_antes_do_inicio()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        var (convidado, estranho) = (await NovoJogadorCompleto(), await NovoJogador());
        Assert.Equal(HttpStatusCode.Forbidden, (await Convidar(jogo.Id, confirmados[1], convidado.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Convidar(jogo.Id, estranho, convidado.Id)).StatusCode);

        var organizador = (await Andar(jogo.Inicio, confirmados[0]))[0];
        Assert.Equal(HttpStatusCode.Conflict, (await Convidar(jogo.Id, organizador, convidado.Id)).StatusCode);

        var (cancelado, donos) = await AvulsoComConfirmados(1);
        Assert.Equal(HttpStatusCode.NoContent, await Status(HttpMethod.Post, $"/jogos/{cancelado.Id}/cancelar", donos[0]));
        Assert.Equal(HttpStatusCode.Conflict, (await Convidar(cancelado.Id, donos[0], convidado.Id)).StatusCode);
    }

    [Fact]
    public async Task Fecha_a_solicitacao_pendente()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(1);
        var quemPediu = await NovoJogadorCompleto();
        Assert.Equal(HttpStatusCode.NoContent, await Status(HttpMethod.Post, "/solicitacoes", quemPediu, new SolicitacaoRequisicao(TipoDeJogo.Avulso, jogo.Id)));

        await Ler<JogoResposta>(await Convidar(jogo.Id, confirmados[0], quemPediu.Id));

        Assert.Equal(SituacaoDaSolicitacao.Aceita, await Banco(db => db.Solicitacoes.Where(s => s.JogoId == jogo.Id).Select(s => s.Situacao).SingleAsync(Cancelamento)));
    }

    [Fact]
    public async Task No_jogo_do_mensal_o_de_fora_e_convidado_e_a_resposta_traz_organizador_e_preco()
    {
        Relogio.Agora = DateTimeOffset.UtcNow;
        var organizador = await NovoJogador();
        var admin = await NovoJogadorCompleto();
        var deFora = await NovoJogadorCompleto();
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Friday), "21:00", 60), precoMensal: 80m);
        await Ler<MembroDoMensal[]>(HttpMethod.Post, $"/mensais/{mensal.Id}/membros", organizador, new JogadorRequisicao(admin.Id));
        await Ler<MembroDoMensal[]>(HttpMethod.Put, $"/mensais/{mensal.Id}/administradores", organizador, new AdministradoresRequisicao([admin.Id]));
        var jogo = (await JogosDoMensal(organizador, mensal.Id))[0];

        var resposta = await Ler<JogoResposta>(await Convidar(jogo.Id, admin, deFora.Id, admin.Id));

        Assert.Equal(OrigemNoJogo.Convidado, resposta.Jogadores.Single(j => j.Id == deFora.Id).Origem);
        Assert.Equal(OrigemNoJogo.Mensalista, resposta.Jogadores.Single(j => j.Id == admin.Id).Origem);
        var doConvidado = await Ler<JogoResposta>(HttpMethod.Get, $"/jogos/{jogo.Id}", deFora);
        Assert.Equal((new OrganizadorDoJogo(organizador.Id, organizador.Nome, 0), 80m), (doConvidado.Organizador, doConvidado.PrecoMensal!.Value));
        Assert.False((await JogosDoMensal(deFora, mensal.Id)).Single().SouAdministrador);
        Assert.All(await JogosDoMensal(admin, mensal.Id), j => Assert.True(j.SouAdministrador));

        var (avulso, donos) = await AvulsoComConfirmados(1);
        var solto = await Ler<JogoResposta>(HttpMethod.Get, $"/jogos/{avulso.Id}", donos[0]);
        Assert.Equal((donos[0].Id, (decimal?)null), (solto.Organizador.Id, solto.PrecoMensal));
    }
}

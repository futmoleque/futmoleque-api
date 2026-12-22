using System.Net;
using FutMoleque.Api.Funcionalidades.Jogos;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Testes;

/// <summary>Quem um admin tira de um jogo (Issue #56) some dele e só volta se um admin adicionar de novo.</summary>
public class RemovidoDoJogoTestes(FabricaDaApi fabrica) : TestesDeJogos(fabrica)
{
    private Task<HttpResponseMessage> Presenca(string rota, JogadorDeTeste quem, RespostaDePresenca resposta) =>
        Enviar(HttpMethod.Put, $"{rota}/presenca", quem, new PresencaRequisicao(resposta));

    private Task<DateTimeOffset?> RemovidoEm(Guid jogoId, Guid usuarioId) =>
        Banco(db => db.Jogos.Where(j => j.Id == jogoId).SelectMany(j => j.Jogadores)
            .Where(j => j.UsuarioId == usuarioId).Select(j => j.RemovidoEm).SingleAsync(Cancelamento));

    [Fact]
    public async Task Mensalista_tirado_de_um_jogo_do_mensal_some_dele_e_so_volta_pelo_admin()
    {
        var organizador = await NovoJogador();
        var tirado = await NovoJogadorCompleto();
        var esperando = await NovoJogador();
        var dados = Dados(Proximo(DayOfWeek.Sunday), vagas: 2);
        var mensal = await CriarMensal(organizador, dados);
        foreach (var jogador in new[] { tirado, esperando })
            await Ler<ConviteAceito>(HttpMethod.Post, $"/convites/{mensal.CodigoConvite}/entrar", jogador);
        var jogos = await JogosDoMensal(organizador, mensal.Id);
        var (alvo, outro) = (jogos[0].Id, jogos[1].Id);
        var rota = $"/jogos/{alvo}";
        foreach (var jogador in new[] { organizador, tirado, esperando })
            await Ler<JogoResposta>(await Presenca(rota, jogador, RespostaDePresenca.Vou));

        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(HttpMethod.Delete, $"{rota}/jogadores/{tirado.Id}", organizador)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Get, rota, tirado)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Presenca(rota, tirado, RespostaDePresenca.Vou)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Put, $"{rota}/jogadores/{tirado.Id}/presenca", organizador, new PresencaRequisicao(RespostaDePresenca.Vou))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Delete, $"{rota}/jogadores/{tirado.Id}", organizador)).StatusCode);
        var dele = await JogosDoMensal(tirado, mensal.Id);
        Assert.DoesNotContain(dele, j => j.Id == alvo);
        Assert.Contains(dele, j => j.Id == outro);
        Assert.Equal(HttpStatusCode.OK, (await Enviar(HttpMethod.Get, $"/jogos/{outro}", tirado)).StatusCode);
        Assert.Equal(outro, (await Ler<MensalResposta>(HttpMethod.Get, $"/mensais/{mensal.Id}", tirado)).ProximoJogo!.Id);
        Assert.Equal(outro, (await Ler<MensalResumo[]>(HttpMethod.Get, "/mensais", tirado)).Single(m => m.Id == mensal.Id).ProximoJogo!.Id);
        Assert.Equal(alvo, (await Ler<MensalResposta>(HttpMethod.Get, $"/mensais/{mensal.Id}", organizador)).ProximoJogo!.Id);

        var semEle = await Ler<JogoResposta>(HttpMethod.Get, rota, organizador);
        Assert.DoesNotContain(semEle.Jogadores, j => j.Id == tirado.Id);
        Assert.Equal((RespostaDePresenca.Vou, (int?)null), semEle.Jogadores.Where(j => j.Id == esperando.Id).Select(j => (j.Resposta, j.PosicaoNaEspera)).Single());
        Assert.Equal(2, (await JogosDoMensal(organizador, mensal.Id))[0].Confirmados);

        // Nada o coloca de volta sozinho: entrar pelo convite do mensal, editar o mensal e a geração dos jogos.
        await Ler<ConviteAceito>(HttpMethod.Post, $"/convites/{mensal.CodigoConvite}/entrar", tirado);
        var corpo = CorpoDoMensal(dados, 100m, Horario(DayOfWeek.Sunday, dados.HorarioInicio, mensal.Horarios[0].Id));
        await Ler<MensalResposta>(HttpMethod.Put, $"/mensais/{mensal.Id}", organizador, corpo);
        await JogosDoMensal(tirado, mensal.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Get, rota, tirado)).StatusCode);
        Assert.NotNull(await RemovidoEm(alvo, tirado.Id));

        var deVolta = await Ler<JogoResposta>(HttpMethod.Post, $"{rota}/jogadores", organizador, new JogadorRequisicao(tirado.Id));

        var ele = deVolta.Jogadores.Single(j => j.Id == tirado.Id);
        Assert.Equal((OrigemNoJogo.Mensalista, RespostaDePresenca.Vou, (int?)1), (ele.Origem, ele.Resposta, ele.PosicaoNaEspera));
        Assert.Equal(new MinhaPresenca(RespostaDePresenca.Vou, 1), (await Ler<JogoResposta>(HttpMethod.Get, rota, tirado)).MinhaPresenca);
        Assert.Null(await RemovidoEm(alvo, tirado.Id));
    }

    [Fact]
    public async Task Convidado_tirado_do_avulso_solto_nao_volta_pelo_convite()
    {
        var organizador = await NovoJogador();
        var tirado = await NovoJogadorCompleto();
        var avulso = await Ler<JogoResposta>(HttpMethod.Post, "/jogos", organizador,
            new AvulsoRequisicao(null, Dados(Proximo(DayOfWeek.Thursday), "20:00", 60)), HttpStatusCode.Created);
        var rota = $"/jogos/{avulso.Id}";
        var convite = $"/convites/{avulso.CodigoConvite}";
        await Ler<ConviteAceito>(HttpMethod.Post, $"{convite}/entrar", tirado);
        await Ler<JogoResposta>(await Presenca(rota, tirado, RespostaDePresenca.Vou));

        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(HttpMethod.Delete, $"{rota}/jogadores/{tirado.Id}", organizador)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Get, convite, tirado)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Post, $"{convite}/entrar", tirado)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Get, rota, tirado)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Presenca(rota, tirado, RespostaDePresenca.Vou)).StatusCode);
        Assert.DoesNotContain(await Ler<JogoResumo[]>(HttpMethod.Get, "/jogos/proximos", tirado), j => j.Id == avulso.Id);
        Assert.Equal(1, (await Ler<ConviteResposta>(HttpMethod.Get, convite, organizador)).Participantes);

        var deVolta = await Ler<JogoResposta>(HttpMethod.Post, $"{rota}/jogadores", organizador, new JogadorRequisicao(tirado.Id));

        Assert.Equal(RespostaDePresenca.Vou, deVolta.Jogadores.Single(j => j.Id == tirado.Id).Resposta);
        Assert.True((await Ler<ConviteResposta>(HttpMethod.Get, convite, tirado)).JaParticipo);
        Assert.Contains(await Ler<JogoResumo[]>(HttpMethod.Get, "/jogos/proximos", tirado), j => j.Id == avulso.Id);
    }
}

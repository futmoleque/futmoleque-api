using System.Net;
using System.Net.Http.Json;
using FutMoleque.Api.Funcionalidades.Jogos;
using Microsoft.AspNetCore.Mvc;

namespace FutMoleque.Api.Testes;

/// <summary>Avaliação da partida (Issue #58): fases pelo relógio, notas, encerrar e publicar.</summary>
public class AvaliacaoTestes(FabricaComRelogio fabrica) : TestesDaPartida(fabrica)
{
    [Fact]
    public async Task Fases_aguardando_ate_o_fim_aberta_por_24_h_e_publicada_sozinha_depois()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        var rota = $"/jogos/{jogo.Id}";

        var antes = await VerAvaliacao(jogo, confirmados[0]);
        Assert.Equal((FaseDaAvaliacao.Aguardando, (DateTimeOffset?)null, (DateTimeOffset?)null), (antes.Fase, antes.TerminaEm, antes.PublicadaEm));
        Assert.True(antes.SouParticipante);
        Assert.Equal(HttpStatusCode.Conflict, (await EnviarAvaliacao(jogo, confirmados[0], (confirmados[1], 4))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Get, $"{rota}/resultado", confirmados[0]));

        confirmados = await NaVotacao(jogo.Id, jogo.Fim, confirmados);
        var aberta = await VerAvaliacao(jogo, confirmados[1]);
        Assert.Equal((FaseDaAvaliacao.Aberta, jogo.Fim.AddHours(24), (DateTimeOffset?)null), (aberta.Fase, aberta.TerminaEm!.Value, aberta.PublicadaEm));
        Assert.Equal(aberta.Fase, (await Ler<JogoResposta>(HttpMethod.Get, rota, confirmados[1])).Avaliacao.Fase);
        await Avaliar(jogo, confirmados[1], (confirmados[0], 5));

        confirmados = await NaVotacao(jogo.Id, jogo.Fim.AddHours(24).AddSeconds(-1), confirmados);
        Assert.Equal(FaseDaAvaliacao.Aberta, (await VerAvaliacao(jogo, confirmados[0])).Fase);
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Get, $"{rota}/resultado", confirmados[0]));

        confirmados = await NaVotacao(jogo.Id, jogo.Fim.AddHours(24), confirmados);
        var publicada = (await Ler<JogoResposta>(HttpMethod.Get, rota, confirmados[1])).Avaliacao;
        Assert.Equal(new AvaliacaoDoJogo(FaseDaAvaliacao.Publicada, jogo.Fim, jogo.Fim.AddHours(24), jogo.Fim.AddHours(24)), publicada);
        var resultado = await Ler<ResultadoResposta>(HttpMethod.Get, $"{rota}/resultado", confirmados[1]);
        Assert.Equal(jogo.Fim.AddHours(24), resultado.PublicadaEm);
        Assert.Equal(4.3m, resultado.Destaques.MelhorDaPartida!.Valor); // 6,0 - 1,75: não votou
        Assert.Equal(HttpStatusCode.Conflict, (await EnviarAvaliacao(jogo, confirmados[0], (confirmados[1], 4))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Put, $"{rota}/estatisticas/{confirmados[1].Id}", confirmados[0], Numeros(1)));
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Post, $"{rota}/ranking/publicar", confirmados[0]));
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Post, $"{rota}/avaliacao/encerrar", confirmados[0]));
    }

    [Fact]
    public async Task Partida_encerrada_conta_o_prazo_do_encerramento()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        var encerradoEm = jogo.Inicio.AddMinutes(20);
        confirmados = await Andar(encerradoEm, confirmados);
        await Ler<JogoResposta>(HttpMethod.Post, $"/jogos/{jogo.Id}/encerrar", confirmados[0]);

        var lancamento = await VerAvaliacao(jogo, confirmados[1]);
        Assert.Equal((FaseDaAvaliacao.Lancamento, encerradoEm.AddMinutes(90)), (lancamento.Fase, lancamento.VotacaoAbreEm));

        confirmados = await NaVotacao(jogo.Id, encerradoEm, confirmados);
        var aberta = await VerAvaliacao(jogo, confirmados[1]);
        Assert.Equal((FaseDaAvaliacao.Aberta, encerradoEm.AddHours(24)), (aberta.Fase, aberta.TerminaEm!.Value));

        confirmados = await Andar(encerradoEm.AddHours(24), confirmados);
        var publicada = await VerAvaliacao(jogo, confirmados[1]);
        Assert.Equal((FaseDaAvaliacao.Publicada, encerradoEm.AddHours(24)), (publicada.Fase, publicada.PublicadaEm!.Value));
    }

    [Fact]
    public async Task Admin_encerra_a_avaliacao_e_segue_com_as_estatisticas()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        var (organizador, jogador) = (confirmados[0], confirmados[1]);
        var estranho = await NovoJogador();
        var rota = $"/jogos/{jogo.Id}/avaliacao/encerrar";
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Post, rota, organizador));

        var tokens = await NaVotacao(jogo.Id, jogo.Fim.AddMinutes(30), organizador, jogador, estranho);
        (organizador, jogador, estranho) = (tokens[0], tokens[1], tokens[2]);
        Assert.Equal(HttpStatusCode.Forbidden, await Status(HttpMethod.Post, rota, jogador));
        Assert.Equal(HttpStatusCode.NotFound, await Status(HttpMethod.Post, rota, estranho));
        await Avaliar(jogo, organizador, (jogador, 4));
        await Avaliar(jogo, jogador, (organizador, 4));
        var encerrada = await Ler<AvaliacaoResposta>(HttpMethod.Post, rota, organizador);

        Assert.Equal((FaseDaAvaliacao.Encerrada, jogo.Fim.AddHours(24), (DateTimeOffset?)null), (encerrada.Fase, encerrada.TerminaEm!.Value, encerrada.PublicadaEm));
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Post, rota, organizador));
        Assert.Equal(HttpStatusCode.Conflict, (await EnviarAvaliacao(jogo, jogador, (organizador, 3))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Get, $"/jogos/{jogo.Id}/resultado", jogador));
        var sumula = await Ler<EstatisticaDoJogador[]>(HttpMethod.Put, $"/jogos/{jogo.Id}/estatisticas/{jogador.Id}", organizador, Numeros(3));
        Assert.Equal(3, sumula.Single(l => l.UsuarioId == jogador.Id).Gols);
    }

    [Fact]
    public async Task Admin_publica_depois_do_fim_e_tudo_trava()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        var (organizador, jogador) = (confirmados[0], confirmados[1]);
        var rota = $"/jogos/{jogo.Id}";
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Post, $"{rota}/ranking/publicar", organizador));

        var agora = jogo.Fim.AddHours(2);
        var tokens = await NaVotacao(jogo.Id, agora, organizador, jogador);
        (organizador, jogador) = (tokens[0], tokens[1]);
        Assert.Equal(HttpStatusCode.Forbidden, await Status(HttpMethod.Post, $"{rota}/ranking/publicar", jogador));
        var resultado = await Publicar(jogo.Id, organizador);

        Assert.Equal(agora, resultado.PublicadaEm);
        Assert.Equal(new AvaliacaoDoJogo(FaseDaAvaliacao.Publicada, jogo.Fim, jogo.Fim.AddHours(24), agora), (await Ler<JogoResposta>(HttpMethod.Get, rota, jogador)).Avaliacao);
        Assert.Equal(resultado, await Ler<ResultadoResposta>(HttpMethod.Get, $"{rota}/resultado", organizador), new ResultadoIgual());
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Post, $"{rota}/ranking/publicar", organizador));
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Post, $"{rota}/avaliacao/encerrar", organizador));
        Assert.Equal(HttpStatusCode.Conflict, (await EnviarAvaliacao(jogo, jogador, (organizador, 3))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Put, $"{rota}/estatisticas/{jogador.Id}", organizador, Numeros(1)));
    }

    [Fact]
    public async Task Jogo_cancelado_nao_abre_a_avaliacao()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        Assert.Equal(HttpStatusCode.NoContent, await Status(HttpMethod.Post, $"/jogos/{jogo.Id}/cancelar", confirmados[0]));

        confirmados = await NaVotacao(jogo.Id, jogo.Fim.AddHours(1), confirmados);

        Assert.Equal(FaseDaAvaliacao.Aguardando, (await VerAvaliacao(jogo, confirmados[0])).Fase);
        Assert.Equal(HttpStatusCode.Conflict, (await EnviarAvaliacao(jogo, confirmados[1], (confirmados[0], 4))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Post, $"/jogos/{jogo.Id}/ranking/publicar", confirmados[0]));
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Post, $"/jogos/{jogo.Id}/avaliacao/encerrar", confirmados[0]));
    }

    [Fact]
    public async Task So_quem_jogou_avalia_e_recebe_nota()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2, vagas: 2);
        var naEspera = await Convidado(jogo, RespostaDePresenca.Vou);
        var naoVai = await Convidado(jogo, RespostaDePresenca.NaoVou);
        var pendente = await Convidado(jogo);
        var estranho = await NovoJogador();
        var (organizador, jogador) = (confirmados[0], confirmados[1]);

        var tokens = await NaVotacao(jogo.Id, jogo.Fim.AddMinutes(1), organizador, jogador, naEspera, naoVai, pendente, estranho);
        (organizador, jogador, naEspera, naoVai, pendente, estranho) = (tokens[0], tokens[1], tokens[2], tokens[3], tokens[4], tokens[5]);
        Assert.Equal(HttpStatusCode.Forbidden, (await EnviarAvaliacao(jogo, naEspera, (organizador, 4))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await EnviarAvaliacao(jogo, naoVai, (organizador, 4))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await EnviarAvaliacao(jogo, pendente, (organizador, 4))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await EnviarAvaliacao(jogo, estranho, (organizador, 4))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, await Status(HttpMethod.Get, $"/jogos/{jogo.Id}/avaliacao", estranho));

        var vistaDeFora = await VerAvaliacao(jogo, naoVai);
        Assert.False(vistaDeFora.SouParticipante);
        Assert.Null(vistaDeFora.MinhasEstatisticas);
        Assert.Empty(vistaDeFora.MinhasNotas);
        Assert.Equal(new[] { jogador.Id, organizador.Id }.Order(), vistaDeFora.Participantes.Select(p => p.UsuarioId).Order());

        await AssertErroNaNota(await EnviarAvaliacao(jogo, jogador, (jogador, 4)), "Notas[0].UsuarioId");
        await AssertErroNaNota(await EnviarAvaliacao(jogo, jogador, (organizador, 4), (naEspera, 3)), "Notas[1].UsuarioId");
        await AssertErroNaNota(await EnviarAvaliacao(jogo, jogador, (organizador, 4), (organizador, 3)), "Notas[1].UsuarioId");
        await AssertErroNaNota(await EnviarAvaliacao(jogo, jogador, (organizador, 0)), "Estrelas");
        await AssertErroNaNota(await EnviarAvaliacao(jogo, jogador, (organizador, 6)), "Estrelas");
        await AssertErroNaNota(await Enviar(HttpMethod.Put, $"/jogos/{jogo.Id}/avaliacao", jogador, Corpo(Numeros(gols: 31))), "Gols");
        Assert.Empty((await VerAvaliacao(jogo, jogador)).MinhasNotas); // nada foi gravado
    }

    [Fact]
    public async Task Reenviar_substitui_as_notas_mandadas_e_so_avaliou_quem_deu_nota_a_todos()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(3);
        confirmados = await NaVotacao(jogo.Id, jogo.Fim.AddMinutes(5), confirmados);
        var (a, b, c) = (confirmados[0], confirmados[1], confirmados[2]);

        var parcial = await Ler<AvaliacaoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/avaliacao", a, Corpo(Numeros(gols: 2, desarmes: 1), (b, 3)));
        Assert.False(parcial.JaAvaliei);
        Assert.Equal([new MinhaNota(b.Id, 3)], parcial.MinhasNotas);
        Assert.Equal(new Estatisticas(2, 0, 0, 1), parcial.MinhasEstatisticas);
        Assert.Equal(0, parcial.Avaliacoes);
        Assert.Equal(3, parcial.QuemNaoAvaliou.Length);
        Assert.False((await Ler<EstatisticaDoJogador[]>(HttpMethod.Get, $"/jogos/{jogo.Id}/estatisticas", b)).Single(l => l.UsuarioId == a.Id).Avaliou);

        var completa = await Avaliar(jogo, a, (b, 5), (c, 2));
        Assert.True(completa.JaAvaliei);
        Assert.Equal([new MinhaNota(b.Id, 5), new MinhaNota(c.Id, 2)], completa.MinhasNotas.OrderByDescending(n => n.Estrelas));
        Assert.Equal(new Estatisticas(0, 0, 0, 0), completa.MinhasEstatisticas); // vale a última gravação
        Assert.Equal((1, true, true), (completa.Avaliacoes, completa.Participantes.Single(p => p.UsuarioId == a.Id).Avaliou, completa.Participantes.Single(p => p.UsuarioId == a.Id).SouEu));
        Assert.DoesNotContain(a.Nome, completa.QuemNaoAvaliou);
        Assert.Equal(new[] { b.Nome, c.Nome }.Order(StringComparer.CurrentCultureIgnoreCase), completa.QuemNaoAvaliou);

        var soUma = await Avaliar(jogo, a, (c, 4));
        Assert.Equal([new MinhaNota(b.Id, 5), new MinhaNota(c.Id, 4)], soUma.MinhasNotas.OrderByDescending(n => n.Estrelas));
        Assert.True(soUma.JaAvaliei);

        var sumula = await Ler<EstatisticaDoJogador[]>(HttpMethod.Get, $"/jogos/{jogo.Id}/estatisticas", c);
        Assert.Equal([true, false, false], new[] { a, b, c }.Select(j => sumula.Single(l => l.UsuarioId == j.Id).Avaliou));
        Assert.False((await VerAvaliacao(jogo, b)).JaAvaliei);
        Assert.Empty((await VerAvaliacao(jogo, b)).MinhasNotas);
    }

    [Fact]
    public async Task Meia_estrela_volta_como_foi_dada_e_entra_na_media()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(3);
        var (a, b, c) = await NaVotacao(jogo.Id, jogo.Fim, confirmados) is [var x, var y, var z] ? (x, y, z) : default;

        var minhas = (await Avaliar(jogo, a, (b, 3.5m), (c, 0.5m))).MinhasNotas;
        Assert.Equal([new MinhaNota(b.Id, 3.5m), new MinhaNota(c.Id, 0.5m)], minhas.OrderByDescending(n => n.Estrelas));
        await Avaliar(jogo, b, (a, 5), (c, 0.5m));
        await Avaliar(jogo, c, (b, 4), (a, 5));

        // b: (3,5 + 4) / 2 x 1,2 = 4,5; c: 0,5 x 1,2 = 0,6, que sobe para o piso.
        var notas = (await Publicar(jogo.Id, a)).Rankings.Nota.ToDictionary(l => l.UsuarioId, l => l.Valor);
        Assert.Equal((6m, 4.5m, 1m), (notas[a.Id], notas[b.Id], notas[c.Id]));
    }

    [Fact]
    public async Task Participante_sozinho_avalia_so_mandando_as_estatisticas()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(1);
        var organizador = (await NaVotacao(jogo.Id, jogo.Fim, confirmados))[0];

        Assert.False((await VerAvaliacao(jogo, organizador)).JaAvaliei);
        var avaliacao = await Avaliar(jogo, organizador);

        Assert.Equal((true, 1), (avaliacao.JaAvaliei, avaliacao.Avaliacoes));
        Assert.Empty(avaliacao.QuemNaoAvaliou);
    }

    [Fact]
    public async Task Proximas_peladas_mostram_a_avaliacao_a_quem_jogou_ate_publicar()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        var naoVai = await Convidado(jogo, RespostaDePresenca.NaoVou);
        var tokens = await NaVotacao(jogo.Id, jogo.Fim.AddHours(1), confirmados[0], confirmados[1], naoVai);
        var (organizador, jogador) = (tokens[0], tokens[1]);
        naoVai = tokens[2];

        var cartao = await Cartao(jogador);
        Assert.Equal((FaseDaAvaliacao.Aberta, jogo.Fim.AddHours(24), false), (cartao!.Avaliacao.Fase, cartao.Avaliacao.TerminaEm!.Value, cartao.JaAvaliei));
        Assert.Null(await Cartao(naoVai));

        await Avaliar(jogo, jogador, (organizador, 4));
        Assert.True((await Cartao(jogador))!.JaAvaliei);
        Assert.False((await Cartao(organizador))!.JaAvaliei);

        await Finalizar(jogo.Id, organizador);
        Assert.Equal((FaseDaAvaliacao.Encerrada, true), ((await Cartao(jogador))!.Avaliacao.Fase, (await Cartao(jogador))!.JaAvaliei));
        Assert.Equal(FaseDaAvaliacao.Encerrada, (await Cartao(organizador))!.Avaliacao.Fase);
        Assert.Null(await Cartao(naoVai));

        // Encerrada, o ranking sai sozinho no prazo e o cartão passa a ser o do resultado.
        jogador = (await NaVotacao(jogo.Id, jogo.Fim.AddHours(24), jogador))[0];
        Assert.Equal(FaseDaAvaliacao.Publicada, (await Cartao(jogador))!.Avaliacao.Fase);
    }

    [Fact]
    public async Task Admin_que_nao_jogou_ve_o_jogo_em_avaliacao_mas_nao_o_resultado_nas_proximas()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        var adminDeFora = await Convidado(jogo, RespostaDePresenca.NaoVou);
        await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/administradores", confirmados[0], new AdministradoresRequisicao([adminDeFora.Id]));
        var tokens = await NaVotacao(jogo.Id, jogo.Fim.AddHours(1), adminDeFora, confirmados[1]);
        (adminDeFora, var jogador) = (tokens[0], tokens[1]);

        var doAdmin = await Cartao(adminDeFora);
        Assert.Equal((FaseDaAvaliacao.Aberta, true, false), (doAdmin!.Avaliacao.Fase, doAdmin.SouAdministrador, doAdmin.SouParticipante));
        var doJogador = await Cartao(jogador);
        Assert.Equal((false, true), (doJogador!.SouAdministrador, doJogador.SouParticipante));

        await Finalizar(jogo.Id, adminDeFora);
        Assert.Equal(FaseDaAvaliacao.Encerrada, (await Cartao(adminDeFora))!.Avaliacao.Fase);
        await Publicar(jogo.Id, adminDeFora);
        Assert.Null(await Cartao(adminDeFora));
        Assert.NotNull(await Cartao(jogador));
    }

    [Fact]
    public async Task Admin_do_mensal_que_nao_jogou_ve_o_jogo_em_avaliacao_so_se_alguem_jogou()
    {
        Relogio.Agora = DateTimeOffset.UtcNow;
        var organizador = await NovoJogador();
        var mensalista = await NovoJogador();
        var outro = await NovoJogador();
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Friday), "21:00", 60));
        foreach (var membro in new[] { mensalista, outro })
            await Ler<ConviteAceito>(HttpMethod.Post, $"/convites/{mensal.CodigoConvite}/entrar", membro);
        var jogos = await JogosDoMensal(organizador, mensal.Id);
        await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{jogos[0].Id}/presenca", mensalista, new PresencaRequisicao(RespostaDePresenca.Vou));

        var tokens = await NaVotacao(jogos[0].Id, jogos[0].Fim.AddHours(1), organizador, mensalista, outro);
        Assert.True((await Cartao(tokens[0]))!.SouAdministrador);
        Assert.NotNull(await Cartao(tokens[1]));
        Assert.Null(await Cartao(tokens[2]));

        organizador = (await NaVotacao(jogos[1].Id, jogos[1].Fim.AddHours(1), organizador))[0]; // no segundo ninguém confirmou
        Assert.Null(await Cartao(organizador));
    }

    [Fact]
    public async Task Ranking_que_saiu_sozinho_fica_nas_proximas_peladas_por_24_h()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        var jogador = (await NaVotacao(jogo.Id, jogo.Fim.AddHours(24).AddMinutes(-1), confirmados[1]))[0];
        Assert.Equal(FaseDaAvaliacao.Aberta, (await Cartao(jogador))!.Avaliacao.Fase);

        jogador = (await NaVotacao(jogo.Id, jogo.Fim.AddHours(24), jogador))[0];
        var cartao = await Cartao(jogador);
        Assert.Equal((FaseDaAvaliacao.Publicada, jogo.Fim.AddHours(24)), (cartao!.Avaliacao.Fase, cartao.Avaliacao.PublicadaEm!.Value));

        jogador = (await NaVotacao(jogo.Id, jogo.Fim.AddHours(48).AddMinutes(-1), jogador))[0];
        Assert.NotNull(await Cartao(jogador));
        jogador = (await NaVotacao(jogo.Id, jogo.Fim.AddHours(48), jogador))[0];
        Assert.Null(await Cartao(jogador));
    }

    [Fact]
    public async Task Ranking_publicado_por_admin_fica_nas_proximas_peladas_por_24_h_so_para_quem_jogou()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(3);
        var naoVai = await Convidado(jogo, RespostaDePresenca.NaoVou);
        var tirado = confirmados[2];
        Assert.Equal(HttpStatusCode.NoContent, await Status(HttpMethod.Delete, $"/jogos/{jogo.Id}/jogadores/{tirado.Id}", confirmados[0]));

        var tokens = await NaVotacao(jogo.Id, jogo.Fim.AddHours(2), confirmados[0], confirmados[1], naoVai, tirado);
        var (organizador, jogador) = (tokens[0], tokens[1]);
        await Publicar(jogo.Id, organizador);
        var publicadoEm = Relogio.Agora;

        var cartao = await Cartao(jogador);
        Assert.Equal(FaseDaAvaliacao.Publicada, cartao!.Avaliacao.Fase);
        Assert.Equal(publicadoEm, cartao.Avaliacao.PublicadaEm!.Value);
        Assert.NotNull(await Cartao(organizador));
        Assert.Null(await Cartao(tokens[2]));
        Assert.Null(await Cartao(tokens[3]));

        jogador = (await Andar(publicadoEm.AddHours(24).AddMinutes(-1), jogador))[0];
        Assert.NotNull(await Cartao(jogador));
        jogador = (await Andar(publicadoEm.AddHours(24), jogador))[0];
        Assert.Null(await Cartao(jogador));
    }

    [Fact]
    public async Task Proximas_peladas_trazem_os_resultados_depois_das_agendadas()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        var depois = await Ler<JogoResposta>(HttpMethod.Post, "/jogos", confirmados[0],
            new AvulsoRequisicao(null, Dados(Proximo(DayOfWeek.Friday, 2), "21:00", 60)), HttpStatusCode.Created);
        await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{depois.Id}/presenca", confirmados[0], new PresencaRequisicao(RespostaDePresenca.Vou));

        var organizador = (await NaVotacao(jogo.Id, jogo.Fim.AddHours(1), confirmados[0]))[0];
        await Publicar(jogo.Id, organizador);

        var proximos = await Ler<JogoResumo[]>(HttpMethod.Get, "/jogos/proximos", organizador);
        Assert.Equal([depois.Id, jogo.Id], proximos.Select(j => j.Id));
    }

    /// <summary>O cartão "Avalie até ..." nas próximas peladas (o jogo já terminou).</summary>
    private async Task<JogoResumo?> Cartao(JogadorDeTeste quem) =>
        (await Ler<JogoResumo[]>(HttpMethod.Get, "/jogos/proximos", quem)).SingleOrDefault(j => j.Situacao == SituacaoDoJogo.Finalizado);

    private static async Task AssertErroNaNota(HttpResponseMessage resposta, string campo)
    {
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<ValidationProblemDetails>(Cancelamento);
        Assert.Contains(problema!.Errors.Keys, chave => chave.EndsWith(campo, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>O resultado com os arrays comparados pelo conteúdo.</summary>
    private sealed class ResultadoIgual : IEqualityComparer<ResultadoResposta>
    {
        public bool Equals(ResultadoResposta? x, ResultadoResposta? y) =>
            System.Text.Json.JsonSerializer.Serialize(x) == System.Text.Json.JsonSerializer.Serialize(y);

        public int GetHashCode(ResultadoResposta obj) => 0;
    }
}

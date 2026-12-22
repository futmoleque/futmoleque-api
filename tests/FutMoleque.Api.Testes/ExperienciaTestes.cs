using System.Net;
using FutMoleque.Api.Funcionalidades.Jogos;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Testes;

/// <summary>Experiência do jogo e avaliações do organizador (Issue #70), com o sigilo de quem escreveu.</summary>
public class ExperienciaTestes(FabricaComRelogio fabrica) : TestesDaPartida(fabrica)
{
    private Task<HttpResponseMessage> Enviar(JogoResposta jogo, JogadorDeTeste quem, bool? positiva, string? comentario = null) =>
        Enviar(HttpMethod.Put, $"/jogos/{jogo.Id}/avaliacao", quem, Corpo(Numeros()) with { Experiencia = new ExperienciaRequisicao(positiva, comentario) });

    private Task<AvaliacoesDoOrganizador> DoOrganizador(JogoResposta jogo, JogadorDeTeste quem) =>
        Ler<AvaliacoesDoOrganizador>(HttpMethod.Get, $"/jogos/{jogo.Id}/organizador/avaliacoes", quem);

    [Fact]
    public async Task Experiencia_e_opcional_fica_sem_reenviar_e_a_nova_substitui()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        var jogador = (await Andar(jogo.Fim.AddMinutes(5), confirmados))[1];
        Assert.Null((await Avaliar(jogo, jogador)).MinhaExperiencia);

        Assert.Equal(new MinhaExperiencia(true, "Muito bom"), (await Ler<AvaliacaoResposta>(await Enviar(jogo, jogador, true, "  Muito bom "))).MinhaExperiencia);
        Assert.Equal(new MinhaExperiencia(true, "Muito bom"), (await Avaliar(jogo, jogador)).MinhaExperiencia);
        Assert.Equal(new MinhaExperiencia(false, null), (await Ler<AvaliacaoResposta>(await Enviar(jogo, jogador, false, "  "))).MinhaExperiencia);
        Assert.Equal(new MinhaExperiencia(false, null), (await VerAvaliacao(jogo, jogador)).MinhaExperiencia);
    }

    [Fact]
    public async Task Organizador_nao_avalia_a_si_mesmo_e_comentario_vai_ate_280()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        confirmados = await Andar(jogo.Fim.AddMinutes(5), confirmados);

        var doOrganizador = await Enviar(jogo, confirmados[0], true);
        Assert.Equal(HttpStatusCode.BadRequest, doOrganizador.StatusCode);
        Assert.Contains("\"Experiencia\"", await doOrganizador.Content.ReadAsStringAsync(Cancelamento));
        Assert.Equal(HttpStatusCode.BadRequest, (await Enviar(jogo, confirmados[1], true, new string('a', 281))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Enviar(jogo, confirmados[1], null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Enviar(jogo, confirmados[1], true, new string('a', 280))).StatusCode);
    }

    [Fact]
    public async Task Avaliacoes_do_organizador_so_de_jogos_publicados_e_sem_o_autor()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(4);
        var (estranho, outroOrganizador) = (await NovoJogador(), await NovoJogador());
        var segundo = await Ler<JogoResposta>(HttpMethod.Post, "/jogos", confirmados[0],
            new AvulsoRequisicao(null, Dados(Proximo(DayOfWeek.Friday, 1), "23:30", 60, nome: "Segundo jogo")), HttpStatusCode.Created);
        await Ler<ConviteAceito>(HttpMethod.Post, $"/convites/{segundo.CodigoConvite}/entrar", confirmados[1]);
        await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{segundo.Id}/presenca", confirmados[1], new PresencaRequisicao(RespostaDePresenca.Vou));

        var tokens = await Andar(jogo.Fim.AddMinutes(5), [.. confirmados, estranho]);
        var (organizador, a, b, c) = (tokens[0], tokens[1], tokens[2], tokens[3]);
        await Ler<AvaliacaoResposta>(await Enviar(jogo, a, true, "Campo ótimo"));
        await Ler<AvaliacaoResposta>(await Enviar(jogo, b, false, "Atrasou"));
        await Ler<AvaliacaoResposta>(await Enviar(jogo, c, true));

        // Antes de publicar, nada aparece, nem a contagem, nem a experiência dos outros na avaliação.
        var antes = await DoOrganizador(jogo, organizador);
        Assert.Equal((organizador.Nome, 0, 0, 0), (antes.Nome, antes.Positivas, antes.Negativas, antes.Comentarios.Length));
        Assert.Null((await VerAvaliacao(jogo, organizador)).MinhaExperiencia);
        Assert.Equal(0, (await Ler<JogoResposta>(HttpMethod.Get, $"/jogos/{jogo.Id}", a)).Organizador.Avaliacoes);
        Assert.Equal(HttpStatusCode.NotFound, await Status(HttpMethod.Get, $"/jogos/{jogo.Id}/organizador/avaliacoes", tokens[4]));

        await Ler<ResultadoResposta>(HttpMethod.Post, $"/jogos/{jogo.Id}/ranking/publicar", organizador);
        var depois = await DoOrganizador(jogo, b);
        Assert.Equal((2, 1), (depois.Positivas, depois.Negativas));
        var dia = DateOnly.FromDateTime(jogo.Inicio.DateTime);
        Assert.Equal(
            [new ComentarioDoOrganizador(false, "Atrasou", jogo.Dados.Nome, dia), new ComentarioDoOrganizador(true, "Campo ótimo", jogo.Dados.Nome, dia)],
            depois.Comentarios);
        Assert.Equal(3, (await Ler<JogoResposta>(HttpMethod.Get, $"/jogos/{jogo.Id}", a)).Organizador.Avaliacoes);

        // O JSON cru não traz o autor: nem id, nem apelido, nem nome.
        foreach (var quem in new[] { organizador, b })
        {
            var cru = await (await Enviar(HttpMethod.Get, $"/jogos/{jogo.Id}/organizador/avaliacoes", quem)).Content.ReadAsStringAsync(Cancelamento);
            Assert.All(new[] { a, b, c }, autor => { Assert.DoesNotContain(autor.Id.ToString(), cru); Assert.DoesNotContain(autor.Nome, cru); });
            Assert.DoesNotContain("Jogador de Teste", cru);
        }

        // O segundo jogo do mesmo organizador (23:30, vira a meia-noite) sai sozinho em 24 h e vem primeiro, com o dia do início.
        var daSegunda = (await Andar(segundo.Fim.AddMinutes(5), a))[0];
        await Ler<AvaliacaoResposta>(await Enviar(segundo, daSegunda, true, "De novo"));
        daSegunda = (await Andar(segundo.Fim.AddHours(24), daSegunda))[0];
        var todas = await DoOrganizador(segundo, daSegunda);
        Assert.Equal((3, 1), (todas.Positivas, todas.Negativas));
        Assert.Equal(new ComentarioDoOrganizador(true, "De novo", "Segundo jogo", Proximo(DayOfWeek.Friday, 1)), todas.Comentarios[0]);

        // Um jogo de outro organizador não mistura.
        Relogio.Agora = DateTimeOffset.UtcNow;
        var alheio = await Ler<JogoResposta>(HttpMethod.Post, "/jogos", outroOrganizador, new AvulsoRequisicao(null, Dados(Proximo(DayOfWeek.Friday))), HttpStatusCode.Created);
        Assert.Equal(0, alheio.Organizador.Avaliacoes);
    }

    [Fact]
    public async Task No_mensal_quem_recebe_e_o_organizador_do_mensal()
    {
        Relogio.Agora = DateTimeOffset.UtcNow;
        var organizador = await NovoJogador();
        var admin = await NovoJogador();
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Friday), "21:00", 60));
        await Ler<ConviteAceito>(HttpMethod.Post, $"/convites/{mensal.CodigoConvite}/entrar", admin);
        await Ler<MembroDoMensal[]>(HttpMethod.Put, $"/mensais/{mensal.Id}/administradores", organizador, new AdministradoresRequisicao([admin.Id]));
        var resumo = (await JogosDoMensal(admin, mensal.Id))[0];
        foreach (var quem in new[] { organizador, admin })
            await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{resumo.Id}/presenca", quem, new PresencaRequisicao(RespostaDePresenca.Vou));
        var jogo = await Ler<JogoResposta>(HttpMethod.Get, $"/jogos/{resumo.Id}", admin);

        var tokens = await Andar(jogo.Fim.AddMinutes(5), organizador, admin);
        Assert.Equal(HttpStatusCode.BadRequest, (await Enviar(jogo, tokens[0], true)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Enviar(jogo, tokens[1], true, "Boa")).StatusCode); // administrador pode
        await Ler<ResultadoResposta>(HttpMethod.Post, $"/jogos/{jogo.Id}/ranking/publicar", tokens[0]);

        var recebidas = await DoOrganizador(jogo, tokens[1]);
        Assert.Equal((organizador.Nome, 1), (recebidas.Nome, recebidas.Positivas));
    }

    [Fact]
    public async Task Nao_fui_sai_dos_participantes_apaga_as_notas_e_nao_anda_a_espera()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(3, vagas: 3);
        var naEspera = await Convidado(jogo, RespostaDePresenca.Vou);
        var estranho = await NovoJogador();
        var rota = $"/jogos/{jogo.Id}/avaliacao/nao-fui";
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Post, rota, confirmados[2])); // antes do fim

        var tokens = await Andar(jogo.Fim.AddMinutes(5), [.. confirmados, naEspera, estranho]);
        var (organizador, a, faltou) = (tokens[0], tokens[1], tokens[2]);
        Assert.Equal(HttpStatusCode.Forbidden, await Status(HttpMethod.Post, rota, tokens[3]));
        Assert.Equal(HttpStatusCode.NotFound, await Status(HttpMethod.Post, rota, tokens[4]));

        await Avaliar(jogo, organizador, (a, 3), (faltou, 1));
        await Avaliar(jogo, faltou, (organizador, 1), (a, 1));
        await Ler<AvaliacaoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/avaliacao", faltou, Corpo(Numeros(gols: 9)) with { Experiencia = new(false, "Ruim") });

        var resposta = await Ler<AvaliacaoResposta>(HttpMethod.Post, rota, faltou);

        Assert.False(resposta.SouParticipante);
        Assert.False(resposta.JaAvaliei);
        Assert.Null(resposta.MinhasEstatisticas);
        Assert.Null(resposta.MinhaExperiencia);
        Assert.Empty(resposta.MinhasNotas);
        Assert.Equal(2, resposta.Participantes.Length);
        Assert.Equal(1, resposta.Avaliacoes); // o organizador segue tendo avaliado todos

        var depois = await Ler<JogoResposta>(HttpMethod.Get, $"/jogos/{jogo.Id}", organizador);
        Assert.Equal(RespostaDePresenca.NaoVou, depois.Jogadores.Single(j => j.Id == faltou.Id).Resposta);
        Assert.Equal(1, depois.Jogadores.Single(j => j.Id == naEspera.Id).PosicaoNaEspera);
        Assert.Equal([a.Id], (await VerAvaliacao(jogo, organizador)).MinhasNotas.Select(n => n.UsuarioId));
        Assert.Equal((0, 0, 0, 0), await Banco(async db => (
            await db.NotasDosJogos.CountAsync(n => n.JogoId == jogo.Id && (n.AvaliadorId == faltou.Id || n.AvaliadoId == faltou.Id), Cancelamento),
            await db.EstatisticasDosJogos.CountAsync(e => e.JogoId == jogo.Id && e.UsuarioId == faltou.Id, Cancelamento),
            await db.ExperienciasDosJogos.CountAsync(e => e.JogoId == jogo.Id && e.UsuarioId == faltou.Id, Cancelamento),
            await db.AvaliacoesEnviadas.CountAsync(e => e.JogoId == jogo.Id && e.UsuarioId == faltou.Id, Cancelamento))));

        // Sem volta, e ninguém mais dá nota a ele.
        Assert.Equal(HttpStatusCode.Forbidden, await Status(HttpMethod.Post, rota, faltou));
        Assert.Equal(HttpStatusCode.Forbidden, (await EnviarAvaliacao(jogo, faltou, (a, 5))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await EnviarAvaliacao(jogo, a, (faltou, 5))).StatusCode);

        var resultado = await Ler<ResultadoResposta>(HttpMethod.Post, $"/jogos/{jogo.Id}/ranking/publicar", organizador);
        Assert.Equal((2, 1), (resultado.Participantes, resultado.NaoForam));
        Assert.Equal([(a.Id, 6.0m)], resultado.Rankings.Nota.Select(l => (l.UsuarioId, l.Valor))); // a nota 1 de quem faltou não conta
        Assert.All(resultado.Rankings.Gols, l => Assert.Equal(0, l.Valor));
    }

    [Fact]
    public async Task Nao_fui_so_com_a_avaliacao_aberta()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        confirmados = await Andar(jogo.Fim.AddMinutes(5), confirmados);
        await Ler<AvaliacaoResposta>(HttpMethod.Post, $"/jogos/{jogo.Id}/avaliacao/encerrar", confirmados[0]);

        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Post, $"/jogos/{jogo.Id}/avaliacao/nao-fui", confirmados[1]));
    }

    [Fact]
    public async Task Nao_fui_ao_mesmo_tempo_que_outro_reenvia_a_nota_nao_da_erro_500()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(3);
        confirmados = await Andar(jogo.Fim.AddMinutes(5), confirmados);
        await Avaliar(jogo, confirmados[0], (confirmados[1], 3), (confirmados[2], 1));

        var respostas = await Task.WhenAll(
            Enviar(HttpMethod.Post, $"/jogos/{jogo.Id}/avaliacao/nao-fui", confirmados[2]),
            Enviar(HttpMethod.Post, $"/jogos/{jogo.Id}/avaliacao/nao-fui", confirmados[2]),
            EnviarAvaliacao(jogo, confirmados[0], (confirmados[1], 4), (confirmados[2], 5)),
            EnviarAvaliacao(jogo, confirmados[1], (confirmados[0], 4), (confirmados[2], 5)));

        Assert.All(respostas, r => Assert.True((int)r.StatusCode < 500, $"{r.StatusCode}"));
        Assert.Contains(respostas.Take(2), r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(2, (await VerAvaliacao(jogo, confirmados[0])).Participantes.Length);
    }
}

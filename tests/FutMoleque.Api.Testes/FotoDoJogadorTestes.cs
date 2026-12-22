using System.Net;
using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Funcionalidades.Jogos;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Testes;

/// <summary>Foto dos outros jogadores (Issue #69): só para quem divide jogo ou mensal; para os outros, 404.</summary>
public class FotoDoJogadorTestes(FabricaComRelogio fabrica) : TestesDaPartida(fabrica)
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
    private static readonly DateTimeOffset EnviadaEm = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private Task ComFoto(JogadorDeTeste jogador) => Banco(async db =>
    {
        db.Add(new FotoDoUsuario { UsuarioId = jogador.Id, Conteudo = Png, Tipo = "image/png" });
        (await db.Users.SingleAsync(u => u.Id == jogador.Id, Cancelamento)).FotoAtualizadaEm = EnviadaEm;
        await db.SaveChangesAsync(Cancelamento);
    });

    private Task<HttpStatusCode> VerFoto(JogadorDeTeste de, JogadorDeTeste quem) => Status(HttpMethod.Get, $"/jogadores/{de.Id}/foto", quem);

    [Fact]
    public async Task Quem_divide_jogo_ve_os_bytes_e_o_estranho_recebe_404()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        var (dono, colega) = (confirmados[0], confirmados[1]);
        var estranho = await NovoJogador();
        await ComFoto(dono);

        var resposta = await Enviar(HttpMethod.Get, $"/jogadores/{dono.Id}/foto", colega);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(Png, await resposta.Content.ReadAsByteArrayAsync(Cancelamento));
        Assert.Equal("image/png", resposta.Content.Headers.ContentType!.MediaType);
        Assert.True(resposta.Headers.CacheControl!.Private && resposta.Headers.CacheControl.NoCache);
        Assert.Equal(HttpStatusCode.OK, await VerFoto(dono, dono));
        Assert.Equal(HttpStatusCode.NotFound, await VerFoto(dono, estranho));
        Assert.Equal(HttpStatusCode.NotFound, await VerFoto(colega, dono)); // sem foto

        // Quem um admin tirou do jogo deixa de ver, e ninguém vê mais a dele.
        await ComFoto(colega);
        Assert.Equal(HttpStatusCode.OK, await VerFoto(colega, dono));
        Assert.Equal(HttpStatusCode.NoContent, await Status(HttpMethod.Delete, $"/jogos/{jogo.Id}/jogadores/{colega.Id}", dono));
        Assert.Equal(HttpStatusCode.NotFound, await VerFoto(dono, colega));
        Assert.Equal(HttpStatusCode.NotFound, await VerFoto(colega, dono));
    }

    [Fact]
    public async Task Quem_divide_mensal_ve_e_o_mensalista_ve_o_convidado_do_jogo()
    {
        Relogio.Agora = DateTimeOffset.UtcNow;
        var organizador = await NovoJogador();
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Friday), "21:00", 60));
        var jogo = (await JogosDoMensal(organizador, mensal.Id))[0];
        var mensalista = await NovoJogador();
        await EntrarNoMensal(mensal.Id, mensalista); // só no mensal, sem linha nos jogos
        var convidado = await NovoJogadorCompleto();
        await ComFoto(organizador);
        await ComFoto(convidado);
        Assert.Equal(HttpStatusCode.OK, await VerFoto(organizador, mensalista));
        Assert.Equal(HttpStatusCode.NotFound, await VerFoto(organizador, convidado));

        await Ler<JogoResposta>(HttpMethod.Post, $"/jogos/{jogo.Id}/convidados", organizador, new ConvidadosRequisicao([convidado.Id]));

        Assert.Equal(HttpStatusCode.OK, await VerFoto(organizador, convidado));
        Assert.Equal(HttpStatusCode.OK, await VerFoto(convidado, mensalista));
        var membros = await Ler<MembroDoMensal[]>(HttpMethod.Get, $"/mensais/{mensal.Id}/membros", mensalista);
        Assert.Equal([("Jogador de Teste", EnviadaEm), ("Jogador de Teste", null)], membros.Select(m => (m.NomeCompleto, m.FotoAtualizadaEm)));
    }

    [Fact]
    public async Task Nome_completo_e_foto_vem_em_todas_as_respostas_com_jogador()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        await ComFoto(confirmados[1]);
        confirmados = await Andar(jogo.Fim.AddMinutes(5), confirmados);
        var (organizador, jogador) = (confirmados[0], confirmados[1]);
        var rota = $"/jogos/{jogo.Id}";
        var esperado = ("Jogador de Teste", (DateTimeOffset?)EnviadaEm);

        var linha = (await Ler<JogoResposta>(HttpMethod.Get, rota, organizador)).Jogadores.Single(j => j.Id == jogador.Id);
        Assert.Equal(esperado, (linha.NomeCompleto, linha.FotoAtualizadaEm));
        var sumula = (await Ler<EstatisticaDoJogador[]>(HttpMethod.Get, $"{rota}/estatisticas", organizador)).Single(j => j.UsuarioId == jogador.Id);
        Assert.Equal(esperado, (sumula.NomeCompleto, sumula.FotoAtualizadaEm));
        var avaliacao = await Avaliar(jogo, organizador, (jogador, 5));
        var participante = avaliacao.Participantes.Single(p => p.UsuarioId == jogador.Id);
        Assert.Equal(esperado, (participante.NomeCompleto, participante.FotoAtualizadaEm));
        var resultado = await Ler<ResultadoResposta>(HttpMethod.Post, $"{rota}/ranking/publicar", organizador);
        Assert.Equal(esperado, (resultado.Rankings.Nota[0].NomeCompleto, resultado.Rankings.Nota[0].FotoAtualizadaEm));
        var melhor = resultado.Destaques.MelhorDaPartida!;
        Assert.Equal((esperado.Item1, esperado.Item2, Posicao.MEI), (melhor.NomeCompleto, melhor.FotoAtualizadaEm, melhor.PosicaoEmCampo!.Value));
    }
}

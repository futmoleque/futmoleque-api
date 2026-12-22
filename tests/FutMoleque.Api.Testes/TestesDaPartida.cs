using System.Net;
using FutMoleque.Api.Funcionalidades.Jogos;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Testes;

/// <summary>Base dos testes da avaliação e do resultado (Issue #58): avulso com confirmados e o relógio falso.</summary>
public abstract class TestesDaPartida(FabricaComRelogio fabrica) : TestesDeJogos(fabrica), IClassFixture<FabricaComRelogio>
{
    protected readonly RelogioFalso Relogio = fabrica.Relogio;

    /// <summary>
    /// Avulso (sexta, 21:00, 60 min) com a quantidade pedida de confirmados; o primeiro é o organizador. O relógio fica em
    /// agora (antes do jogo).
    /// </summary>
    protected async Task<(JogoResposta Jogo, JogadorDeTeste[] Confirmados)> AvulsoComConfirmados(int quantos, int vagas = 14)
    {
        Relogio.Agora = DateTimeOffset.UtcNow;
        var organizador = await NovoJogador();
        var jogo = await Ler<JogoResposta>(HttpMethod.Post, "/jogos", organizador,
            new AvulsoRequisicao(null, Dados(Proximo(DayOfWeek.Friday), "21:00", 60, vagas)), HttpStatusCode.Created);
        await Responder(jogo, organizador, RespostaDePresenca.Vou);
        var confirmados = new List<JogadorDeTeste> { organizador };
        for (var i = 1; i < quantos; i++)
            confirmados.Add(await Convidado(jogo, RespostaDePresenca.Vou));
        return (jogo, [.. confirmados]);
    }

    /// <summary>Entra no avulso pelo convite e responde (sem resposta: fica pendente).</summary>
    protected async Task<JogadorDeTeste> Convidado(JogoResposta jogo, RespostaDePresenca? resposta = null)
    {
        var jogador = await NovoJogador();
        await Ler<ConviteAceito>(HttpMethod.Post, $"/convites/{jogo.CodigoConvite}/entrar", jogador);
        if (resposta is { } escolhida)
            await Responder(jogo, jogador, escolhida);
        return jogador;
    }

    private Task<JogoResposta> Responder(JogoResposta jogo, JogadorDeTeste jogador, RespostaDePresenca resposta) =>
        Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/presenca", jogador, new PresencaRequisicao(resposta));

    /// <summary>Acerta o relógio e devolve os jogadores com tokens emitidos nessa hora (o JWT vale 1 hora).</summary>
    protected async Task<JogadorDeTeste[]> Andar(DateTimeOffset instante, params JogadorDeTeste[] jogadores)
    {
        Relogio.Agora = instante;
        return await Task.WhenAll(jogadores.Select(TokenNovo));
    }

    /// <summary>
    /// Como o Andar, com as estatísticas já finalizadas no apito final: a votação abriu no fim do jogo. Para os testes que não são sobre o
    /// lançamento (esses ficam em LancamentoTestes).
    /// </summary>
    protected async Task<JogadorDeTeste[]> NaVotacao(Guid jogoId, DateTimeOffset instante, params JogadorDeTeste[] jogadores)
    {
        await Banco(db => db.Jogos.Where(j => j.Id == jogoId)
            .ExecuteUpdateAsync(j => j.SetProperty(x => x.VotacaoAbertaEm, x => x.EncerradoEm ?? x.Fim), Cancelamento));
        return await Andar(instante, jogadores);
    }

    /// <summary>Votação finalizada sem esperar que todos votem (a trava fica em LancamentoTestes); devolve o que a pessoa vê.</summary>
    protected async Task<AvaliacaoResposta> Finalizar(Guid jogoId, JogadorDeTeste quem)
    {
        await Banco(db => db.Jogos.Where(j => j.Id == jogoId && j.AvaliacaoEncerradaEm == null)
            .ExecuteUpdateAsync(j => j.SetProperty(x => x.AvaliacaoEncerradaEm, Relogio.Agora.ToUniversalTime()), Cancelamento));
        return await Ler<AvaliacaoResposta>(HttpMethod.Get, $"/jogos/{jogoId}/avaliacao", quem);
    }

    /// <summary>Um admin publica o ranking, com a votação finalizada antes se for preciso.</summary>
    protected async Task<ResultadoResposta> Publicar(Guid jogoId, JogadorDeTeste admin)
    {
        await Finalizar(jogoId, admin);
        return await Ler<ResultadoResposta>(HttpMethod.Post, $"/jogos/{jogoId}/ranking/publicar", admin);
    }

    protected static EstatisticasRequisicao Numeros(int gols = 0, int assistencias = 0, int defesas = 0, int desarmes = 0) =>
        new(gols, assistencias, defesas, desarmes);

    protected static AvaliacaoRequisicao Corpo(EstatisticasRequisicao estatisticas, params (JogadorDeTeste Avaliado, decimal Estrelas)[] notas) =>
        new(estatisticas, [.. notas.Select(n => new NotaRequisicao(n.Avaliado.Id, n.Estrelas))]);

    protected Task<HttpResponseMessage> EnviarAvaliacao(JogoResposta jogo, JogadorDeTeste quem, params (JogadorDeTeste Avaliado, decimal Estrelas)[] notas) =>
        Enviar(HttpMethod.Put, $"/jogos/{jogo.Id}/avaliacao", quem, Corpo(Numeros(), notas));

    protected Task<AvaliacaoResposta> Avaliar(JogoResposta jogo, JogadorDeTeste quem, params (JogadorDeTeste Avaliado, decimal Estrelas)[] notas) =>
        Ler<AvaliacaoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/avaliacao", quem, Corpo(Numeros(), notas));

    protected Task<AvaliacaoResposta> VerAvaliacao(JogoResposta jogo, JogadorDeTeste quem) =>
        Ler<AvaliacaoResposta>(HttpMethod.Get, $"/jogos/{jogo.Id}/avaliacao", quem);

    protected async Task<HttpStatusCode> Status(HttpMethod metodo, string rota, JogadorDeTeste quem, object? corpo = null) =>
        (await Enviar(metodo, rota, quem, corpo)).StatusCode;
}

using System.Net;
using FutMoleque.Api.Funcionalidades.Jogos;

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

    protected static EstatisticasRequisicao Numeros(int gols = 0, int assistencias = 0, int defesas = 0, int desarmes = 0) =>
        new(gols, assistencias, defesas, desarmes);

    protected static AvaliacaoRequisicao Corpo(EstatisticasRequisicao estatisticas, params (JogadorDeTeste Avaliado, int Estrelas)[] notas) =>
        new(estatisticas, [.. notas.Select(n => new NotaRequisicao(n.Avaliado.Id, n.Estrelas))]);

    protected Task<HttpResponseMessage> EnviarAvaliacao(JogoResposta jogo, JogadorDeTeste quem, params (JogadorDeTeste Avaliado, int Estrelas)[] notas) =>
        Enviar(HttpMethod.Put, $"/jogos/{jogo.Id}/avaliacao", quem, Corpo(Numeros(), notas));

    protected Task<AvaliacaoResposta> Avaliar(JogoResposta jogo, JogadorDeTeste quem, params (JogadorDeTeste Avaliado, int Estrelas)[] notas) =>
        Ler<AvaliacaoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/avaliacao", quem, Corpo(Numeros(), notas));

    protected Task<AvaliacaoResposta> VerAvaliacao(JogoResposta jogo, JogadorDeTeste quem) =>
        Ler<AvaliacaoResposta>(HttpMethod.Get, $"/jogos/{jogo.Id}/avaliacao", quem);

    protected async Task<HttpStatusCode> Status(HttpMethod metodo, string rota, JogadorDeTeste quem, object? corpo = null) =>
        (await Enviar(metodo, rota, quem, corpo)).StatusCode;
}

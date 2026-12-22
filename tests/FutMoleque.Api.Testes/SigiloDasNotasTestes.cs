using System.Net;
using System.Text.Json.Nodes;
using FutMoleque.Api.Funcionalidades.Jogos;

namespace FutMoleque.Api.Testes;

/// <summary>
/// Sigilo das notas (Issue #58): nenhuma rota devolve a nota que alguém deu a outro, nem para admin (participante ou não),
/// e antes da publicação nenhuma média aparece. Confere o JSON cru de cada resposta.
/// </summary>
public class SigiloDasNotasTestes(FabricaComRelogio fabrica) : TestesDaPartida(fabrica)
{
    private static readonly string[] CamposDeMedia = ["nota", "notas", "media", "valor", "rankings", "destaques"];

    [Fact]
    public async Task Nenhuma_rota_mostra_a_nota_dada_por_outro_nem_a_admin()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(4);
        var adminDeFora = await Convidado(jogo, RespostaDePresenca.NaoVou);
        await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/administradores", confirmados[0], new AdministradoresRequisicao([adminDeFora.Id]));
        var tokens = await NaVotacao(jogo.Id, jogo.Fim.AddMinutes(10), [.. confirmados, adminDeFora]);
        var (organizador, a, b, c) = (tokens[0], tokens[1], tokens[2], tokens[3]);
        adminDeFora = tokens[4];
        var rota = $"/jogos/{jogo.Id}";

        await Avaliar(jogo, a, (b, 5), (c, 1), (organizador, 3));
        await Avaliar(jogo, b, (a, 2));

        // Antes da publicação: tudo o que os dois admins (participante e de fora) e os outros jogadores veem.
        var antes = new List<(JogadorDeTeste Quem, string Corpo)>();
        foreach (var admin in new[] { organizador, adminDeFora })
        {
            antes.Add((admin, await Corpo(HttpMethod.Get, rota, admin)));
            antes.Add((admin, await Corpo(HttpMethod.Get, $"{rota}/avaliacao", admin)));
            antes.Add((admin, await Corpo(HttpMethod.Get, $"{rota}/estatisticas", admin)));
            antes.Add((admin, await Corpo(HttpMethod.Get, "/jogos/proximos", admin)));
        }
        antes.Add((organizador, await Corpo(HttpMethod.Put, $"{rota}/avaliacao", organizador, Corpo(Numeros(), (a, 4), (b, 4), (c, 4)))));
        Assert.Equal(HttpStatusCode.Forbidden, (await EnviarAvaliacao(jogo, adminDeFora, (a, 1))).StatusCode);
        antes.Add((b, await Corpo(HttpMethod.Get, $"{rota}/avaliacao", b)));
        antes.Add((c, await Corpo(HttpMethod.Get, $"{rota}/avaliacao", c)));
        await Finalizar(jogo.Id, adminDeFora);
        antes.Add((adminDeFora, await Corpo(HttpMethod.Get, $"{rota}/avaliacao", adminDeFora)));

        foreach (var (quem, corpo) in antes)
        {
            var chaves = Chaves(JsonNode.Parse(corpo));
            Assert.DoesNotContain(chaves, c => CamposDeMedia.Contains(c.Chave));
            Assert.All(chaves.Where(c => c.Chave == "estrelas"), c => Assert.EndsWith("minhasNotas[]", c.Caminho));
        }
        Assert.Equal([new MinhaNota(a.Id, 4), new MinhaNota(b.Id, 4), new MinhaNota(c.Id, 4)],
            (await VerAvaliacao(jogo, organizador)).MinhasNotas.OrderBy(n => n.UsuarioId == c.Id).ThenBy(n => n.UsuarioId == b.Id));
        Assert.Empty((await VerAvaliacao(jogo, adminDeFora)).MinhasNotas);
        Assert.Equal([new MinhaNota(a.Id, 2)], (await VerAvaliacao(jogo, b)).MinhasNotas);
        Assert.Empty((await VerAvaliacao(jogo, c)).MinhasNotas);
        Assert.Equal(3, (await VerAvaliacao(jogo, a)).MinhasNotas.Length);

        // Publicado: só as médias, nunca uma nota sozinha nem as notas dadas.
        var depois = new[]
        {
            await Corpo(HttpMethod.Post, $"{rota}/ranking/publicar", adminDeFora),
            await Corpo(HttpMethod.Get, $"{rota}/resultado", organizador),
            await Corpo(HttpMethod.Get, $"{rota}/resultado", adminDeFora),
            await Corpo(HttpMethod.Get, $"{rota}/avaliacao", adminDeFora),
        };
        foreach (var corpo in depois)
            Assert.All(Chaves(JsonNode.Parse(corpo)).Where(c => c.Chave == "estrelas"), c => Assert.EndsWith("minhasNotas[]", c.Caminho));
        Assert.DoesNotContain(Chaves(JsonNode.Parse(depois[1])), c => c.Chave is "estrelas" or "minhasNotas" or "notas");

        // Notas: a (2, 4) = 6,0; b (5, 4) = 9,0 - 1,75; c (1, 4) = 5,0 - 1,75; organizador (3) = 6,0. b e c não deram nota a todos.
        var resultado = await Ler<ResultadoResposta>(HttpMethod.Get, $"{rota}/resultado", b);
        Assert.Equal(7.3m, resultado.MeuResultado!.Nota);
        Assert.Equal(
            new Dictionary<Guid, decimal> { [a.Id] = 6.0m, [b.Id] = 7.3m, [c.Id] = 3.3m, [organizador.Id] = 6.0m },
            resultado.Rankings.Nota.ToDictionary(l => l.UsuarioId, l => l.Valor));
    }

    private async Task<string> Corpo(HttpMethod metodo, string rota, JogadorDeTeste quem, object? corpo = null)
    {
        var resposta = await Enviar(metodo, rota, quem, corpo);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return await resposta.Content.ReadAsStringAsync(Cancelamento);
    }

    /// <summary>Todas as chaves do JSON, com o caminho até o objeto onde estão (arrays como "[]").</summary>
    private static List<(string Caminho, string Chave)> Chaves(JsonNode? no, string caminho = "")
    {
        var chaves = new List<(string, string)>();
        switch (no)
        {
            case JsonObject objeto:
                foreach (var (chave, valor) in objeto)
                {
                    chaves.Add((caminho, chave));
                    chaves.AddRange(Chaves(valor, $"{caminho}.{chave}"));
                }
                break;
            case JsonArray lista:
                foreach (var item in lista)
                    chaves.AddRange(Chaves(item, $"{caminho}[]"));
                break;
        }
        return chaves;
    }
}

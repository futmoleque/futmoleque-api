using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FutMoleque.Api.Funcionalidades.Contas;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace FutMoleque.Api.Testes;

/// <summary>Contrato da partida (Issue #55): rotas protegidas, estatísticas de 0 a 30 e notas de 1 a 5 estrelas.</summary>
public class PartidaContratoTestes(FabricaDaApi fabrica) : IClassFixture<FabricaDaApi>
{
    private readonly HttpClient cliente = fabrica.CreateClient();
    private static readonly Guid Qualquer = Guid.NewGuid();
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("GET", "/jogadores?busca=joa")]
    [InlineData("PUT", "/mensais/{id}/administradores")]
    [InlineData("POST", "/mensais/{id}/membros")]
    [InlineData("DELETE", "/mensais/{id}/membros/{id}")]
    [InlineData("PUT", "/jogos/{id}/administradores")]
    [InlineData("POST", "/jogos/{id}/jogadores")]
    [InlineData("DELETE", "/jogos/{id}/jogadores/{id}")]
    [InlineData("GET", "/jogos/{id}/estatisticas")]
    [InlineData("PUT", "/jogos/{id}/estatisticas/{id}")]
    [InlineData("POST", "/jogos/{id}/encerrar")]
    [InlineData("GET", "/jogos/{id}/avaliacao")]
    [InlineData("PUT", "/jogos/{id}/avaliacao")]
    [InlineData("POST", "/jogos/{id}/avaliacao/encerrar")]
    [InlineData("POST", "/jogos/{id}/ranking/publicar")]
    [InlineData("GET", "/jogos/{id}/resultado")]
    [InlineData("POST", "/jogos/{id}/convidados")]
    [InlineData("GET", "/jogadores/{id}/foto")]
    [InlineData("POST", "/jogos/{id}/avaliacao/nao-fui")]
    [InlineData("GET", "/jogos/{id}/organizador/avaliacoes")]
    [InlineData("GET", "/mensais/{id}/ranking")]
    [InlineData("POST", "/jogos/{id}/sem-conta")]
    [InlineData("GET", "/jogos/{id}/sem-conta")]
    [InlineData("POST", "/jogos/{id}/times/sortear")]
    [InlineData("PUT", "/jogos/{id}/times")]
    public async Task Rotas_da_partida_exigem_login(string metodo, string rota)
    {
        var requisicao = new HttpRequestMessage(new HttpMethod(metodo), rota.Replace("{id}", Qualquer.ToString()));

        var resposta = await cliente.SendAsync(requisicao, Cancelamento);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(31)]
    public async Task Estatistica_fora_de_0_a_30_responde_400_por_campo(int valor)
    {
        var corpo = new { gols = valor, assistencias = valor, defesas = valor, desarmes = valor };

        var campos = await CamposComErro(await cliente.SendAsync(
            ComToken(HttpMethod.Put, $"/jogos/{Qualquer}/estatisticas/{Qualquer}", corpo), Cancelamento));

        foreach (var campo in new[] { "Gols", "Assistencias", "Defesas", "Desarmes" })
            Assert.Contains(campos, chave => chave.Equals(campo, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.4)]
    [InlineData(3.2)]
    [InlineData(3.55)]
    [InlineData(5.5)]
    public async Task Nota_fora_de_meia_a_5_ou_sem_ser_de_meia_em_meia_responde_400(double estrelas)
    {
        var corpo = new
        {
            estatisticas = new { gols = 0, assistencias = 0, defesas = 0, desarmes = 0 },
            notas = new[] { new { usuarioId = Qualquer, estrelas } },
        };

        var campos = await CamposComErro(await cliente.SendAsync(ComToken(HttpMethod.Put, $"/jogos/{Qualquer}/avaliacao", corpo), Cancelamento));

        Assert.Contains(campos, chave => chave.Equals("Notas[0].Estrelas", StringComparison.OrdinalIgnoreCase));
    }

    private static async Task<ICollection<string>> CamposComErro(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<ValidationProblemDetails>(Cancelamento);
        return problema!.Errors.Keys;
    }

    /// <summary>Token de um usuário que não está no banco: basta para conferir a validação do corpo.</summary>
    private HttpRequestMessage ComToken(HttpMethod metodo, string rota, object corpo)
    {
        var emissor = fabrica.Services.GetRequiredService<EmissorDeJwt>();
        var token = emissor.Emitir(new Usuario { Id = Guid.NewGuid(), Email = "partida@teste.com", Nome = "Partida" }).Token;
        var requisicao = new HttpRequestMessage(metodo, rota) { Content = JsonContent.Create(corpo) };
        requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return requisicao;
    }
}

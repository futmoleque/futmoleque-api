using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FutMoleque.Api.Funcionalidades.Contas;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace FutMoleque.Api.Testes;

/// <summary>Contrato de mensais, jogos e convites (Issue #41): rotas protegidas e validação dos dados do jogo.</summary>
public class JogosContratoTestes(FabricaDaApi fabrica) : IClassFixture<FabricaDaApi>
{
    private readonly HttpClient cliente = fabrica.CreateClient();
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("GET", "/mensais")]
    [InlineData("POST", "/mensais")]
    [InlineData("GET", "/jogos/proximos")]
    [InlineData("POST", "/jogos")]
    [InlineData("GET", "/convites/PDA-7K3Q")]
    public async Task Rotas_de_jogos_exigem_login(string metodo, string rota)
    {
        var resposta = await cliente.SendAsync(new HttpRequestMessage(new HttpMethod(metodo), rota), Cancelamento);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Campos_do_jogo_invalidos_respondem_400_por_campo()
    {
        var invalido = new
        {
            jogo = new
            {
                nome = "A", local = "", data = "2030-01-06", horarioInicio = "08:31", duracaoMinutos = 50,
                jogadoresPorLado = 12, piso = "society", genero = "misto", vagas = 1,
            },
        };

        var campos = await CamposComErro(await cliente.SendAsync(ComToken(HttpMethod.Post, "/mensais", invalido), Cancelamento));

        foreach (var campo in new[] { "Nome", "Local", "HorarioInicio", "DuracaoMinutos", "JogadoresPorLado", "Vagas" })
            Assert.Contains(campos, chave => chave.Equals($"Jogo.{campo}", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Dia_no_passado_e_faixa_de_idade_invertida_respondem_400()
    {
        var invalido = new
        {
            mensalId = (Guid?)null,
            jogo = new
            {
                nome = "Pelada", local = "Final 614", data = "2020-01-05", horarioInicio = "08:30", duracaoMinutos = 120,
                jogadoresPorLado = 6, piso = "society", genero = "masculino", vagas = 14, idadeMinima = 40, idadeMaxima = 20,
            },
        };

        var campos = await CamposComErro(await cliente.SendAsync(ComToken(HttpMethod.Post, "/jogos", invalido), Cancelamento));

        Assert.Contains(campos, chave => chave.Equals("Jogo.Data", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(campos, chave => chave.Equals("Jogo.IdadeMinima", StringComparison.OrdinalIgnoreCase));
    }

    private static async Task<ICollection<string>> CamposComErro(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<ValidationProblemDetails>(Cancelamento);
        return problema!.Errors.Keys;
    }

    [Fact]
    public async Task Rota_ainda_nao_implementada_responde_501()
    {
        var resposta = await cliente.SendAsync(ComToken(HttpMethod.Get, "/jogos/proximos"), Cancelamento);

        Assert.Equal(HttpStatusCode.NotImplemented, resposta.StatusCode);
    }

    /// <summary>Token de um usuário que não está no banco: basta para as rotas que ainda só validam.</summary>
    private HttpRequestMessage ComToken(HttpMethod metodo, string rota, object? corpo = null)
    {
        var emissor = fabrica.Services.GetRequiredService<EmissorDeJwt>();
        var token = emissor.Emitir(new Usuario { Id = Guid.NewGuid(), Email = "contrato@teste.com", Nome = "Contrato" }).Token;
        var requisicao = new HttpRequestMessage(metodo, rota) { Content = corpo is null ? null : JsonContent.Create(corpo) };
        requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return requisicao;
    }
}

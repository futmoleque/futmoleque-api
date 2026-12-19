using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FutMoleque.Api.Testes;

public class SegurancaTestes(FabricaDaApi fabrica) : IClassFixture<FabricaDaApi>
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Limite_de_tentativas_responde_429_com_retry_after()
    {
        using var limitada = fabrica.WithWebHostBuilder(b => b.UseSetting("Seguranca:TentativasPorMinuto", "2"));
        var cliente = limitada.CreateClient();
        var login = new { email = "ninguem@teste.com", senha = "senhaerrada1" };

        await cliente.PostAsJsonAsync("/contas/login", login, Cancelamento);
        await cliente.PostAsJsonAsync("/contas/login", login, Cancelamento);
        var terceira = await cliente.PostAsJsonAsync("/contas/recuperar-senha", new { email = login.email }, Cancelamento);

        Assert.Equal(HttpStatusCode.TooManyRequests, terceira.StatusCode);
        Assert.True(terceira.Headers.Contains("Retry-After"));
        Assert.Contains("Muitas tentativas", await terceira.Content.ReadAsStringAsync(Cancelamento));
    }

    [Fact]
    public async Task Rotas_que_nao_sao_de_conta_aberta_nao_tem_limite()
    {
        using var limitada = fabrica.WithWebHostBuilder(b => b.UseSetting("Seguranca:TentativasPorMinuto", "1"));
        var cliente = limitada.CreateClient();

        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/saude", Cancelamento)).StatusCode);
    }

    [Fact]
    public async Task Respostas_tem_cabecalhos_de_seguranca()
    {
        var resposta = await fabrica.CreateClient().GetAsync("/saude", Cancelamento);

        Assert.Equal("nosniff", resposta.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", resposta.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("no-referrer", resposta.Headers.GetValues("Referrer-Policy").Single());
    }

    [Fact]
    public async Task Em_producao_esconde_a_documentacao_e_manda_hsts_e_csp()
    {
        using var producao = fabrica.WithWebHostBuilder(b => b.UseEnvironment("Production"));
        var cliente = producao.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://api.futmoleque.test") });

        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync("/scalar", Cancelamento)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync("/openapi/v1.json", Cancelamento)).StatusCode);

        var saude = await cliente.GetAsync("/saude", Cancelamento);
        Assert.True(saude.Headers.Contains("Strict-Transport-Security"));
        Assert.Equal("default-src 'none'; frame-ancestors 'none'", saude.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task Em_producao_leva_http_para_https_menos_a_saude()
    {
        using var producao = fabrica.WithWebHostBuilder(b => b.UseEnvironment("Production"));
        var cliente = producao.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://api.futmoleque.test"),
            AllowAutoRedirect = false,
        });

        var estados = await cliente.GetAsync("/estados", Cancelamento);
        Assert.Equal(HttpStatusCode.TemporaryRedirect, estados.StatusCode);
        Assert.Equal("https://api.futmoleque.test/estados", estados.Headers.Location!.ToString());

        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/saude", Cancelamento)).StatusCode);
    }

    [Fact]
    public async Task Em_producao_respeita_o_https_informado_pelo_proxy()
    {
        using var producao = fabrica.WithWebHostBuilder(b => b.UseEnvironment("Production"));
        var cliente = producao.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://api.futmoleque.test"),
            AllowAutoRedirect = false,
        });
        using var pedido = new HttpRequestMessage(HttpMethod.Get, "/estados");
        pedido.Headers.Add("X-Forwarded-Proto", "https");
        pedido.Headers.Add("X-Forwarded-For", "203.0.113.7");

        var resposta = await cliente.SendAsync(pedido, Cancelamento);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }
}

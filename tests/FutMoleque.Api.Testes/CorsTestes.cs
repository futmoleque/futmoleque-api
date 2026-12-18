using System.Net;

namespace FutMoleque.Api.Testes;

public class CorsTestes(FabricaDaApi fabrica) : IClassFixture<FabricaDaApi>
{
    private readonly HttpClient cliente = fabrica.CreateClient();

    [Fact]
    public async Task Libera_a_origem_do_front()
    {
        var resposta = await cliente.SendAsync(PreFlight("http://localhost:5173"), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        Assert.Equal("http://localhost:5173", resposta.Headers.GetValues("Access-Control-Allow-Origin").Single());
    }

    [Fact]
    public async Task Recusa_outra_origem()
    {
        var resposta = await cliente.SendAsync(PreFlight("https://outro-site.com"), TestContext.Current.CancellationToken);

        Assert.False(resposta.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private static HttpRequestMessage PreFlight(string origem)
    {
        var pedido = new HttpRequestMessage(HttpMethod.Options, "/contas/login");
        pedido.Headers.Add("Origin", origem);
        pedido.Headers.Add("Access-Control-Request-Method", "POST");
        pedido.Headers.Add("Access-Control-Request-Headers", "content-type,authorization");
        return pedido;
    }
}

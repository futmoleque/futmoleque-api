using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FutMoleque.Api.Testes;

public class SaudeTestes(WebApplicationFactory<Program> fabrica) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient cliente = fabrica.CreateClient();

    [Fact]
    public async Task Saude_responde_ok()
    {
        var resposta = await cliente.GetAsync("/saude", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("Healthy", await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Documento_openapi_esta_publicado()
    {
        var resposta = await cliente.GetAsync("/openapi/v1.json", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    [Fact]
    public async Task Scalar_esta_publicado()
    {
        var resposta = await cliente.GetAsync("/scalar", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }
}

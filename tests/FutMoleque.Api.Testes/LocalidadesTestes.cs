using System.Net;
using System.Net.Http.Json;
using FutMoleque.Api.Funcionalidades.Localidades;

namespace FutMoleque.Api.Testes;

/// <summary>Estados e cidades do IBGE, carregados pela migração.</summary>
public class LocalidadesTestes(FabricaDaApi fabrica) : IClassFixture<FabricaDaApi>
{
    private readonly HttpClient cliente = fabrica.CreateClient();
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Lista_os_27_estados_em_ordem_alfabetica()
    {
        var estados = await cliente.GetFromJsonAsync<EstadoResposta[]>("/estados", Cancelamento);

        Assert.Equal(27, estados!.Length);
        Assert.Equal(new EstadoResposta("AC", "Acre"), estados[0]);
        Assert.Contains(new EstadoResposta("SP", "São Paulo"), estados);
    }

    [Fact]
    public async Task Lista_so_as_cidades_da_uf_com_o_id_do_ibge()
    {
        var cidades = await cliente.GetFromJsonAsync<CidadeResposta[]>("/estados/mg/cidades", Cancelamento);

        Assert.Equal(853, cidades!.Length);
        Assert.Contains(new CidadeResposta(3106200, "Belo Horizonte"), cidades);
        Assert.DoesNotContain(cidades, c => c.Id == 3550308);
        Assert.Equal(cidades.Select(c => c.Nome).Order(StringComparer.Create(System.Globalization.CultureInfo.InvariantCulture, System.Globalization.CompareOptions.IgnoreNonSpace | System.Globalization.CompareOptions.IgnoreCase)), cidades.Select(c => c.Nome));
    }

    [Fact]
    public async Task Todos_os_municipios_do_ibge_estao_no_banco()
    {
        var estados = await cliente.GetFromJsonAsync<EstadoResposta[]>("/estados", Cancelamento);
        var total = 0;
        foreach (var estado in estados!)
            total += (await cliente.GetFromJsonAsync<CidadeResposta[]>($"/estados/{estado.Uf}/cidades", Cancelamento))!.Length;

        Assert.Equal(5571, total);
    }

    [Fact]
    public async Task Uf_que_nao_existe_responde_404()
    {
        var resposta = await cliente.GetAsync("/estados/XX/cidades", Cancelamento);

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }
}

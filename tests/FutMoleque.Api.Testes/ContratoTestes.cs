using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace FutMoleque.Api.Testes;

/// <summary>
/// Garante que o OpenAPI gerado pela API é igual ao contrato versionado em contrato/openapi.json,
/// que o front usa para gerar o cliente. Mudou o contrato de propósito? Rode com ATUALIZAR_CONTRATO=1.
/// </summary>
public class ContratoTestes(FabricaDaApi fabrica) : IClassFixture<FabricaDaApi>
{
    [Fact]
    public async Task Openapi_gerado_e_igual_ao_contrato_versionado()
    {
        var cancelamento = TestContext.Current.CancellationToken;
        var gerado = await fabrica.CreateClient().GetStringAsync("/openapi/v1.json", cancelamento);
        var arquivo = CaminhoDoContrato();

        if (Environment.GetEnvironmentVariable("ATUALIZAR_CONTRATO") == "1")
        {
            var formatado = JsonNode.Parse(gerado)!.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
            await File.WriteAllTextAsync(arquivo, formatado + "\n", cancelamento);
            return;
        }

        var versionado = JsonNode.Parse(await File.ReadAllTextAsync(arquivo, cancelamento));
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(gerado), versionado),
            "O OpenAPI gerado mudou. Se foi de propósito, rode os testes com ATUALIZAR_CONTRATO=1 e versione contrato/openapi.json.");
    }

    private static string CaminhoDoContrato([CallerFilePath] string esteArquivo = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(esteArquivo)!, "..", "..", "contrato", "openapi.json"));
}

using System.Net.Http.Json;
using FutMoleque.Api.Infra.Banco;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FutMoleque.Api.Testes;

public class ProducaoTestes(FabricaDaApi fabrica) : IClassFixture<FabricaDaApi>
{
    [Fact]
    public void Url_do_neon_vira_conexao_do_npgsql()
    {
        var conexao = new NpgsqlConnectionStringBuilder(ConexaoDoBanco.Normalizar(
            "postgresql://dono:s%40nha@ep-x.us-east-1.aws.neon.tech/futmoleque?sslmode=require&channel_binding=require"));

        Assert.Equal("ep-x.us-east-1.aws.neon.tech", conexao.Host);
        Assert.Equal(5432, conexao.Port);
        Assert.Equal("futmoleque", conexao.Database);
        Assert.Equal("dono", conexao.Username);
        Assert.Equal("s@nha", conexao.Password);
        Assert.Equal(SslMode.Require, conexao.SslMode);
    }

    [Fact]
    public void Conexao_no_formato_do_npgsql_fica_como_esta()
    {
        const string conexao = "Host=localhost;Database=futmoleque";

        Assert.Equal(conexao, ConexaoDoBanco.Normalizar(conexao));
    }

    [Fact]
    public async Task Versao_responde_o_commit()
    {
        var versao = await fabrica.CreateClient().GetFromJsonAsync<Versao>("/versao", TestContext.Current.CancellationToken);

        Assert.Equal("local", versao!.Commit);
    }

    [Fact]
    public async Task Chaves_dos_links_de_email_ficam_no_banco()
    {
        using var escopo = fabrica.Services.CreateScope();
        escopo.ServiceProvider.GetRequiredService<IDataProtectionProvider>().CreateProtector("teste").Protect("x");

        var db = escopo.ServiceProvider.GetRequiredService<FutMolequeDb>();
        Assert.True(await db.DataProtectionKeys.AnyAsync(TestContext.Current.CancellationToken));
    }

    private sealed record Versao(string Commit);
}

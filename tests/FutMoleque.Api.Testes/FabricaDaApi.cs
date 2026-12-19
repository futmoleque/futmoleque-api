using FutMoleque.Api.Infra.Banco;
using FutMoleque.Api.Infra.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace FutMoleque.Api.Testes;

/// <summary>
/// Sobe a API em memória com um banco só de testes (recriado uma vez por execução),
/// uma chave JWT de teste e uma caixa de e-mail falsa.
/// O banco vem da variável TESTES_BANCO; sem ela, usa o Postgres local com a senha "postgres".
/// </summary>
public class FabricaDaApi : WebApplicationFactory<Program>
{
    public const string ChaveJwtDeTeste = "chave-de-teste-com-mais-de-32-caracteres";

    private static readonly Lock trava = new();
    private static bool bancoPronto;

    public CaixaDeEmailFalsa Emails { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var banco = Environment.GetEnvironmentVariable("TESTES_BANCO")
            ?? "Host=localhost;Username=postgres;Password=postgres;Database=futmoleque_testes";

        builder.UseEnvironment("Testes");
        builder.UseSetting("Jwt:Chave", ChaveJwtDeTeste);
        builder.UseSetting("ConnectionStrings:Banco", banco);
        // Os testes chamam as rotas de contas muitas vezes do mesmo "IP"; o limite tem testes próprios.
        builder.UseSetting("Seguranca:TentativasPorMinuto", "100000");
        builder.ConfigureServices(services => services.Replace(ServiceDescriptor.Singleton<IEnviadorDeEmail>(Emails)));
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        lock (trava)
        {
            if (!bancoPronto)
            {
                using var escopo = host.Services.CreateScope();
                var db = escopo.ServiceProvider.GetRequiredService<FutMolequeDb>();
                db.Database.EnsureDeleted();
                db.Database.Migrate();
                bancoPronto = true;
            }
        }
        return host;
    }
}

using FutMoleque.Api.Infra.Banco;
using FutMoleque.Api.Infra.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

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

        PrepararBanco(banco);
        builder.UseEnvironment("Testes");
        builder.UseSetting("Jwt:Chave", ChaveJwtDeTeste);
        builder.UseSetting("ConnectionStrings:Banco", banco);
        builder.UseSetting("Banco:MigrarAoSubir", "false");
        builder.ConfigureServices(services => services.Replace(ServiceDescriptor.Singleton<IEnviadorDeEmail>(Emails)));
    }

    /// <summary>
    /// Recria o banco antes de montar a API: ao subir (em outra thread), ela já grava a chave do Data Protection, que se
    /// perderia se o banco da execução anterior fosse apagado depois.
    /// </summary>
    private static void PrepararBanco(string banco)
    {
        lock (trava)
        {
            if (bancoPronto)
                return;
            using var db = new FutMolequeDb(new DbContextOptionsBuilder<FutMolequeDb>().UseNpgsql(banco).Options);
            db.Database.EnsureDeleted();
            db.Database.Migrate();
            bancoPronto = true;
        }
    }
}

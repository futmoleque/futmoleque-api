using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FutMoleque.Api.Testes;

/// <summary>Sobe a API em memória com uma chave JWT só de teste.</summary>
public class FabricaDaApi : WebApplicationFactory<Program>
{
    public const string ChaveJwtDeTeste = "chave-de-teste-com-mais-de-32-caracteres";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testes");
        builder.UseSetting("Jwt:Chave", ChaveJwtDeTeste);
    }
}

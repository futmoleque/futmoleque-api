using FutMoleque.Api.Funcionalidades.Contas;

namespace FutMoleque.Api.Infra;

public static class CorsDoFront
{
    /// <summary>Libera só a origem do front (Front:Url), com o JWT no cabeçalho Authorization (sem cookies) e o token renovado visível ao front.</summary>
    public static IServiceCollection AddCorsDoFront(this IServiceCollection services, IConfiguration configuracao)
    {
        var origem = configuracao["Front:Url"]?.TrimEnd('/')
            ?? throw new InvalidOperationException("Configure Front:Url.");

        return services.AddCors(opcoes => opcoes.AddDefaultPolicy(politica => politica
            .WithOrigins(origem)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders(RenovacaoDoToken.CabecalhoDoToken, RenovacaoDoToken.CabecalhoDaValidade)));
    }
}

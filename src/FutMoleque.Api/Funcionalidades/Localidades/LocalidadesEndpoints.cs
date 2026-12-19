using System.Globalization;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Localidades;

/// <summary>Estados e cidades do IBGE, carregados no banco pela migração (sem chamar o IBGE em tempo de execução).</summary>
public static class LocalidadesEndpoints
{
    /// <summary>Ordem alfabética sem diferenciar acento nem maiúscula ("Águas" junto de "Aguaí").</summary>
    private static readonly StringComparer OrdemAlfabetica =
        StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreCase);

    public static IEndpointRouteBuilder MapLocalidades(this IEndpointRouteBuilder app)
    {
        var estados = app.MapGroup("/estados").WithTags("Localidades");

        estados.MapGet("/", ListarEstados)
            .WithName("ListarEstados")
            .WithSummary("Os 27 estados (UF e nome), em ordem alfabética.")
            .Produces<EstadoResposta[]>();

        estados.MapGet("/{uf}/cidades", ListarCidades)
            .WithName("ListarCidades")
            .WithSummary("As cidades da UF (id do IBGE e nome), em ordem alfabética.")
            .Produces<CidadeResposta[]>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> ListarEstados(FutMolequeDb db)
    {
        var estados = await db.Estados.Select(e => new EstadoResposta(e.Uf, e.Nome)).ToListAsync();
        return TypedResults.Ok(estados.OrderBy(e => e.Nome, OrdemAlfabetica).ToArray());
    }

    private static async Task<IResult> ListarCidades(string uf, FutMolequeDb db)
    {
        var sigla = uf.ToUpperInvariant();
        if (!await db.Estados.AnyAsync(e => e.Uf == sigla))
            return TypedResults.Problem($"UF {sigla} não existe.", statusCode: StatusCodes.Status404NotFound);

        var cidades = await db.Cidades.Where(c => c.Estado.Uf == sigla).Select(c => new CidadeResposta(c.Id, c.Nome)).ToListAsync();
        return TypedResults.Ok(cidades.OrderBy(c => c.Nome, OrdemAlfabetica).ToArray());
    }
}

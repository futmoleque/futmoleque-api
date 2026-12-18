using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;

namespace FutMoleque.Api.Infra;

/// <summary>Documento OpenAPI estável (sem servers) e com o esquema Bearer (JWT) nas rotas protegidas.</summary>
public static class OpenApiConfiguracao
{
    private const string Bearer = "Bearer";

    public static IServiceCollection AddOpenApiDoFutMoleque(this IServiceCollection services) =>
        services.AddOpenApi(opcoes =>
        {
            // 3.1: a versão que as ferramentas do front (openapi-typescript) já leem.
            opcoes.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;

            opcoes.AddDocumentTransformer((documento, _, _) =>
            {
                documento.Info.Title = "FutMoleque API";
                documento.Servers = [];
                documento.Components ??= new OpenApiComponents();
                documento.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                documento.Components.SecuritySchemes[Bearer] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "Token devolvido por POST /contas/login.",
                };
                return Task.CompletedTask;
            });

            opcoes.AddOperationTransformer((operacao, contexto, _) =>
            {
                var protegida = contexto.Description.ActionDescriptor.EndpointMetadata.OfType<IAuthorizeData>().Any();
                if (protegida)
                {
                    operacao.Security ??= [];
                    operacao.Security.Add(new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference(Bearer, contexto.Document)] = [],
                    });
                }
                return Task.CompletedTask;
            });
        });
}

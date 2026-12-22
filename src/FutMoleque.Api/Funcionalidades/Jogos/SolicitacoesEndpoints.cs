namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>Busca de peladas e solicitações para entrar (Issue #65). A regra fica em BuscaDePeladas e Solicitacoes.</summary>
public static class SolicitacoesEndpoints
{
    public static IEndpointRouteBuilder MapSolicitacoes(this IEndpointRouteBuilder app)
    {
        app.MapGet("/peladas", BuscaDePeladas.Buscar)
            .RequireAuthorization()
            .WithTags("Solicitações")
            .WithName("BuscarPeladas")
            .WithSummary("Mensais e avulsos soltos pelo nome (3 letras ou mais) ou pelo código do convite. Até 10 de cada.")
            .Produces<PeladaEncontrada[]>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        var solicitacoes = app.MapGroup("/solicitacoes").WithTags("Solicitações").RequireAuthorization();

        solicitacoes.MapPost("/", Solicitacoes.Pedir)
            .AddEndpointFilter<RefazerSeMudou>()
            .WithName("PedirParaEntrar")
            .WithSummary("Pede para entrar; os admins respondem. Pedir de novo não duplica. 409 para quem já está na pelada.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        solicitacoes.MapGet("/", Solicitacoes.Listar)
            .WithName("ListarSolicitacoes")
            .WithSummary("As pendentes das peladas que eu administro. Respondida por um admin, some para todos.")
            .Produces<SolicitacaoResposta[]>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        solicitacoes.MapPost("/{id:guid}/aceitar", Solicitacoes.Aceitar)
            .AddEndpointFilter<RefazerSeMudou>()
            .WithName("AceitarSolicitacao")
            .WithSummary("Só admin. Entra como mensalista ou convidado do avulso. 409 se outro admin já respondeu.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        solicitacoes.MapPost("/{id:guid}/recusar", Solicitacoes.Recusar)
            .AddEndpointFilter<RefazerSeMudou>()
            .WithName("RecusarSolicitacao")
            .WithSummary("Só admin. 409 se outro admin já respondeu.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }
}

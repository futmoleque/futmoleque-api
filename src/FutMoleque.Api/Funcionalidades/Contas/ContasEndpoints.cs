namespace FutMoleque.Api.Funcionalidades.Contas;

/// <summary>Contrato das rotas de contas. As respostas de cada rota ficam declaradas aqui.</summary>
public static class ContasEndpoints
{
    public static IEndpointRouteBuilder MapContas(this IEndpointRouteBuilder app)
    {
        var contas = app.MapGroup("/contas").WithTags("Contas");

        contas.MapPost("/cadastro", (CadastroRequisicao requisicao) => NaoImplementado())
            .WithName("Cadastrar")
            .WithSummary("Cria a conta e envia o e-mail de confirmação do primeiro acesso.")
            .Produces<PerfilResposta>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

        contas.MapPost("/confirmar-email", (ConfirmarEmailRequisicao requisicao) => NaoImplementado())
            .WithName("ConfirmarEmail")
            .WithSummary("Confirma o e-mail com o token do link enviado no cadastro.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem();

        contas.MapPost("/reenviar-confirmacao", (ReenviarConfirmacaoRequisicao requisicao) => NaoImplementado())
            .WithName("ReenviarConfirmacao")
            .WithSummary("Reenvia o e-mail de confirmação. Responde 202 mesmo se o e-mail não existir.")
            .Produces(StatusCodes.Status202Accepted)
            .ProducesValidationProblem();

        contas.MapPost("/login", (LoginRequisicao requisicao) => NaoImplementado())
            .WithName("Entrar")
            .WithSummary("Entra com e-mail e senha e devolve o JWT. Bloqueado até confirmar o e-mail.")
            .Produces<LoginResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        contas.MapPost("/recuperar-senha", (RecuperarSenhaRequisicao requisicao) => NaoImplementado())
            .WithName("RecuperarSenha")
            .WithSummary("Envia o e-mail com o link para trocar a senha. Responde 202 mesmo se o e-mail não existir.")
            .Produces(StatusCodes.Status202Accepted)
            .ProducesValidationProblem();

        contas.MapPost("/redefinir-senha", (RedefinirSenhaRequisicao requisicao) => NaoImplementado())
            .WithName("RedefinirSenha")
            .WithSummary("Troca a senha com o token do link enviado por e-mail.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem();

        var perfil = contas.MapGroup("/perfil").RequireAuthorization();

        perfil.MapGet("/", () => NaoImplementado())
            .WithName("ObterPerfil")
            .WithSummary("Devolve o perfil de quem está logado.")
            .Produces<PerfilResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        perfil.MapPut("/", (AtualizarPerfilRequisicao requisicao) => NaoImplementado())
            .WithName("AtualizarPerfil")
            .WithSummary("Atualiza o nome de quem está logado.")
            .Produces<PerfilResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        return app;
    }

    private static IResult NaoImplementado() =>
        TypedResults.Problem("Contrato definido; a implementação vem na Issue #6.", statusCode: StatusCodes.Status501NotImplemented);
}

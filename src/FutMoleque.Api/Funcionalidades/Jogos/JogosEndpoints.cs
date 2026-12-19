namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Contrato das rotas de mensais, jogos e convites (Issue #41). As respostas ficam declaradas aqui;
/// até as Issues #42 a #44, as rotas validam o corpo e respondem 501.
/// Quem não é do mensal (ou convidado do avulso) recebe 404, para não revelar que ele existe.
/// </summary>
public static class JogosEndpoints
{
    public static IEndpointRouteBuilder MapJogos(this IEndpointRouteBuilder app)
    {
        MapMensais(app.MapGroup("/mensais").WithTags("Mensais").RequireAuthorization());
        MapJogosEPresenca(app.MapGroup("/jogos").WithTags("Jogos").RequireAuthorization());
        MapConvites(app.MapGroup("/convites").WithTags("Convites").RequireAuthorization());
        return app;
    }

    private static void MapMensais(RouteGroupBuilder mensais)
    {
        mensais.MapPost("/", (MensalRequisicao corpo) => NaoImplementado())
            .WithName("CriarMensal")
            .WithSummary("Cria o mensal; quem cria vira organizador e mensalista. Gera os jogos das próximas 4 semanas.")
            .Produces<MensalResposta>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        mensais.MapGet("/", () => NaoImplementado())
            .WithName("ListarMeusMensais")
            .WithSummary("Os mensais de quem está logado, com o próximo jogo de cada um.")
            .Produces<MensalResumo[]>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        mensais.MapGet("/{id:guid}", (Guid id) => NaoImplementado())
            .WithName("ObterMensal")
            .WithSummary("Página do mensal, com os próximos 4 jogos (gerados na hora, sem duplicar).")
            .Produces<MensalResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        mensais.MapPut("/{id:guid}", (Guid id, MensalRequisicao corpo) => NaoImplementado())
            .WithName("EditarMensal")
            .WithSummary("Só o organizador. Muda os jogos futuros ainda agendados.")
            .Produces<MensalResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        mensais.MapGet("/{id:guid}/membros", (Guid id) => NaoImplementado())
            .WithName("ListarMensalistas")
            .WithSummary("Os mensalistas, organizadores primeiro.")
            .Produces<MembroDoMensal[]>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        mensais.MapPost("/{id:guid}/convite", (Guid id) => NaoImplementado())
            .WithName("GerarConviteDoMensal")
            .WithSummary("Só o organizador. Gera um código novo; o anterior deixa de valer.")
            .Produces<CodigoDeConvite>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static void MapJogosEPresenca(RouteGroupBuilder jogos)
    {
        jogos.MapPost("/", (AvulsoRequisicao corpo) => NaoImplementado())
            .WithName("CriarAvulso")
            .WithSummary("Cria um avulso, solto ou de um mensal (só o organizador). 409 se cruzar o horário de um jogo do mensal.")
            .Produces<JogoResposta>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapGet("/proximos", () => NaoImplementado())
            .WithName("ListarProximosJogos")
            .WithSummary("Próximas peladas de quem está logado (mensais e avulsos agendados), por data.")
            .Produces<JogoResumo[]>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        jogos.MapGet("/{id:guid}", (Guid id) => NaoImplementado())
            .WithName("ObterJogo")
            .WithSummary("Página do jogo, com os jogadores convidados e a presença de cada um.")
            .Produces<JogoResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        jogos.MapPut("/{id:guid}", (Guid id, JogoRequisicao corpo) => NaoImplementado())
            .WithName("EditarJogo")
            .WithSummary("Só o organizador e só jogo agendado. 409 se o avulso cruzar o horário de um jogo do mensal.")
            .Produces<JogoResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapPost("/{id:guid}/cancelar", (Guid id) => NaoImplementado())
            .WithName("CancelarJogo")
            .WithSummary("Só o organizador. Cancelado não volta; no mensal, libera o horário para um avulso.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapPut("/{id:guid}/presenca", (Guid id, PresencaRequisicao corpo) => NaoImplementado())
            .WithName("ResponderPresenca")
            .WithSummary("Vou ou Não vou, até o início. Lotado, o Vou entra na lista de espera (mensalista na frente).")
            .Produces<JogoResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapPut("/{id:guid}/jogadores/{usuarioId:guid}/presenca", (Guid id, Guid usuarioId, PresencaRequisicao corpo) => NaoImplementado())
            .WithName("AjustarPresenca")
            .WithSummary("Só o organizador: ajusta a presença de um convidado.")
            .Produces<JogoResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapPost("/{id:guid}/convite", (Guid id) => NaoImplementado())
            .WithName("GerarConviteDoAvulso")
            .WithSummary("Só o organizador de um avulso solto (o do mensal usa o convite do mensal). Gera um código novo.")
            .Produces<CodigoDeConvite>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static void MapConvites(RouteGroupBuilder convites)
    {
        convites.MapGet("/{codigo}", (string codigo) => NaoImplementado())
            .WithName("ObterConvite")
            .WithSummary("Prévia do convite (mensal ou avulso solto). 404 para código que não existe ou foi trocado.")
            .Produces<ConviteResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        convites.MapPost("/{codigo}/entrar", (string codigo) => NaoImplementado())
            .WithName("EntrarPeloConvite")
            .WithSummary("Entra no mensal (vira mensalista) ou no avulso (vira convidado). Entrar de novo não duplica.")
            .Produces<ConviteAceito>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static IResult NaoImplementado() =>
        TypedResults.Problem(statusCode: StatusCodes.Status501NotImplemented, title: "Rota ainda não implementada (Issues #42 a #44).");
}

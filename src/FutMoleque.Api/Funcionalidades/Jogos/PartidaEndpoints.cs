namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Contrato da partida (Issue #55): busca de jogadores, administradores, adicionar e remover jogador, súmula, avaliação
/// e ranking. Implementadas nas Issues #56 (admins), #57 (súmula) e #58 (avaliação e ranking); até lá respondem 501.
/// Admin = organizador ou administrador. Quem não é do mensal ou do jogo recebe 404, para não revelar que ele existe.
/// </summary>
public static class PartidaEndpoints
{
    public static IEndpointRouteBuilder MapPartida(this IEndpointRouteBuilder app)
    {
        app.MapGet("/jogadores", (string? busca) => NaoImplementado())
            .RequireAuthorization()
            .WithTags("Jogadores")
            .WithName("BuscarJogadores")
            .WithSummary("Busca por apelido ou nome (3 letras ou mais; menos que isso, lista vazia), até 10, só cadastro completo.")
            .Produces<JogadorEncontrado[]>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        MapAdministracaoDoMensal(app.MapGroup("/mensais").WithTags("Mensais").RequireAuthorization());
        MapAdministracaoDoJogo(app.MapGroup("/jogos").WithTags("Jogos").RequireAuthorization());
        MapPartidaDoJogo(app.MapGroup("/jogos").WithTags("Partida").RequireAuthorization());
        return app;
    }

    private static void MapAdministracaoDoMensal(RouteGroupBuilder mensais)
    {
        mensais.MapPut("/{id:guid}/administradores", (Guid id, AdministradoresRequisicao corpo) => NaoImplementado())
            .WithName("DefinirAdministradoresDoMensal")
            .WithSummary("Só admin. Substitui os administradores (mensalistas); o organizador segue admin. Vale para todos os jogos do mensal.")
            .Produces<MembroDoMensal[]>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        mensais.MapPost("/{id:guid}/membros", (Guid id, JogadorRequisicao corpo) => NaoImplementado())
            .WithName("AdicionarMensalista")
            .WithSummary("Só admin. Adiciona como mensalista (entra nos jogos que ainda não começaram). Já membro: nada muda.")
            .Produces<MembroDoMensal[]>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        mensais.MapDelete("/{id:guid}/membros/{usuarioId:guid}", (Guid id, Guid usuarioId) => NaoImplementado())
            .WithName("RemoverMensalista")
            .WithSummary("Só admin. Tira do mensal e dos jogos que ainda não começaram. 409 para o organizador.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static void MapAdministracaoDoJogo(RouteGroupBuilder jogos)
    {
        jogos.MapPut("/{id:guid}/administradores", (Guid id, AdministradoresRequisicao corpo) => NaoImplementado())
            .WithName("DefinirAdministradoresDoJogo")
            .WithSummary("Só admin de avulso solto. Substitui os administradores (jogadores do avulso). 409 em jogo de mensal (use o do mensal).")
            .Produces<JogoResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapPost("/{id:guid}/jogadores", (Guid id, JogadorRequisicao corpo) => NaoImplementado())
            .WithName("AdicionarJogador")
            .WithSummary("Só admin. Antes do início entra confirmado (lotado: na espera); durante o jogo entra confirmado sem limite. 409 cancelado ou já terminou.")
            .Produces<JogoResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapDelete("/{id:guid}/jogadores/{usuarioId:guid}", (Guid id, Guid usuarioId) => NaoImplementado())
            .WithName("RemoverJogador")
            .WithSummary("Só admin, até o fim do jogo. 409 para o organizador, jogo cancelado ou que já terminou.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static void MapPartidaDoJogo(RouteGroupBuilder jogos)
    {
        jogos.MapGet("/{id:guid}/estatisticas", (Guid id) => NaoImplementado())
            .WithName("ObterSumula")
            .WithSummary("A súmula: cada confirmado com gols, assistências, defesas e desarmes (todos do jogo veem).")
            .Produces<EstatisticaDoJogador[]>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        jogos.MapPut("/{id:guid}/estatisticas/{usuarioId:guid}", (Guid id, Guid usuarioId, EstatisticasRequisicao corpo) => NaoImplementado())
            .WithName("LancarEstatisticas")
            .WithSummary("Só admin, do início do jogo até a publicação do ranking. Cada estatística de 0 a 30. Devolve a súmula.")
            .Produces<EstatisticaDoJogador[]>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapPost("/{id:guid}/encerrar", (Guid id) => NaoImplementado())
            .WithName("EncerrarPartida")
            .WithSummary("Só admin, com o jogo em andamento. O fim passa a ser agora e a avaliação abre. 409 se não está em andamento.")
            .Produces<JogoResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapGet("/{id:guid}/avaliacao", (Guid id) => NaoImplementado())
            .WithName("ObterAvaliacao")
            .WithSummary("Fase, prazo, participantes e quem avaliou. Só as notas que eu dei; nunca as dos outros, nem para admin.")
            .Produces<AvaliacaoResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        jogos.MapPut("/{id:guid}/avaliacao", (Guid id, AvaliacaoRequisicao corpo) => NaoImplementado())
            .WithName("Avaliar")
            .WithSummary("Só participante, com a avaliação aberta: as próprias estatísticas e notas de 1 a 5 estrelas aos outros. Pode reenviar.")
            .Produces<AvaliacaoResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapPost("/{id:guid}/avaliacao/encerrar", (Guid id) => NaoImplementado())
            .WithName("EncerrarAvaliacao")
            .WithSummary("Só admin, com a avaliação aberta. Ninguém mais manda notas; os admins seguem editando as estatísticas.")
            .Produces<AvaliacaoResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapPost("/{id:guid}/ranking/publicar", (Guid id) => NaoImplementado())
            .WithName("PublicarRanking")
            .WithSummary("Só admin, depois do fim do jogo. Fecha a avaliação e trava notas e estatísticas. 409 antes do fim ou já publicado.")
            .Produces<ResultadoResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapGet("/{id:guid}/resultado", (Guid id) => NaoImplementado())
            .WithName("ObterResultado")
            .WithSummary("Rankings, destaques e números da partida. 409 enquanto o ranking não saiu (sai sozinho 24 h depois do fim).")
            .Produces<ResultadoResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static IResult NaoImplementado() =>
        TypedResults.Problem(statusCode: StatusCodes.Status501NotImplemented, title: "Rota ainda não implementada (Issues #56 a #58).");
}

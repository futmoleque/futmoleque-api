using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Contrato das rotas de mensais, jogos e convites (Issue #41), implementadas nas Issues #42 a #44.
/// As respostas ficam declaradas aqui; a regra fica em Mensais, RotasDoJogo, Presencas, ProximasPeladas e Convites.
/// Quem não é do mensal (ou convidado do avulso) recebe 404, para não revelar que ele existe.
/// </summary>
public static class JogosEndpoints
{
    public static IEndpointRouteBuilder MapJogos(this IEndpointRouteBuilder app)
    {
        MapMensais(app.MapGroup("/mensais").WithTags("Mensais").RequireAuthorization());
        MapJogosEPresenca(app.MapGroup("/jogos").WithTags("Jogos").RequireAuthorization());
        MapConvites(app.MapGroup("/convites").WithTags("Convites").RequireAuthorization());
        app.MapGet("/dias-da-semana", ListarDiasDaSemana)
            .WithTags("Mensais")
            .WithName("ListarDiasDaSemana")
            .WithSummary("Os 7 dias da semana (domingo a sábado), para os horários do mensal.")
            .Produces<DiaDaSemanaResposta[]>();
        return app;
    }

    private static async Task<IResult> ListarDiasDaSemana(FutMolequeDb db, CancellationToken cancelamento)
    {
        var dias = await db.DiasDaSemana.OrderBy(d => d.Id).Select(d => new DiaDaSemanaResposta(d.Id, d.Nome)).ToListAsync(cancelamento);
        return TypedResults.Ok(dias.ToArray());
    }

    private static void MapMensais(RouteGroupBuilder mensais)
    {
        mensais.MapPost("/", Mensais.Criar)
            .WithName("CriarMensal")
            .WithSummary("Cria o mensal; quem cria vira organizador e mensalista. Gera os jogos das próximas 4 semanas de cada horário.")
            .Produces<MensalResposta>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        mensais.MapGet("/", Mensais.Listar)
            .WithName("ListarMeusMensais")
            .WithSummary("Os mensais de quem está logado, com o próximo jogo de cada um.")
            .Produces<MensalResumo[]>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        mensais.MapGet("/{id:guid}", Mensais.Obter)
            .WithName("ObterMensal")
            .WithSummary("Página do mensal, com o próximo jogo e as 5 últimas partidas (gera os jogos na hora, sem duplicar).")
            .Produces<MensalResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        mensais.MapPut("/{id:guid}", Mensais.Editar)
            .WithName("EditarMensal")
            .WithSummary("Só admin. Muda os jogos futuros ainda agendados.")
            .Produces<MensalResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        mensais.MapGet("/{id:guid}/membros", Mensais.Membros)
            .WithName("ListarMensalistas")
            .WithSummary("Os mensalistas: organizador, administradores e depois os outros.")
            .Produces<MembroDoMensal[]>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        mensais.MapPost("/{id:guid}/convite", Convites.GerarDoMensal)
            .WithName("GerarConviteDoMensal")
            .WithSummary("Só admin. Gera um código novo; o anterior deixa de valer.")
            .Produces<CodigoDeConvite>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static void MapJogosEPresenca(RouteGroupBuilder jogos)
    {
        jogos.MapPost("/", RotasDoJogo.CriarAvulso)
            .WithName("CriarAvulso")
            .WithSummary("Cria um avulso, solto ou de um mensal (só admin do mensal). 409 se cruzar o horário de um jogo do mensal.")
            .Produces<JogoResposta>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapGet("/proximos", ProximasPeladas.Listar)
            .WithName("ListarProximosJogos")
            .WithSummary("Próximas peladas de quem está logado (agendadas ou em andamento), as que joguei ou administro em lançamento ou avaliação (aberta ou encerrada) e, por último, os rankings das últimas 24 h.")
            .Produces<JogoResumo[]>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        jogos.MapGet("/anteriores", JogosAnteriores.Listar)
            .WithName("ListarJogosAnteriores")
            .WithSummary("Os jogos terminados em que eu estava confirmado, do mais recente ao mais antigo, 20 por página, com os meus números e a minha nota.")
            .Produces<PaginaDeJogosAnteriores>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        jogos.MapGet("/minha-carta", CartasDoInicio.Obter)
            .WithName("ObterMinhaCarta")
            .WithSummary("A carta da tela inicial: a base, a inform com os prêmios da última partida, a Bola Bucha ou a de melhor do mês. Vale 7 dias ou até o próximo jogo.")
            .Produces<CartaDoInicio>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        jogos.MapGet("/meus-totais", MeusTotais.Obter)
            .WithName("ObterMeusTotais")
            .WithSummary("Quantos jogos já joguei e a soma dos meus números neles; com mensalId, só os daquele mensal, com os extras.")
            .Produces<TotaisDoJogador>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        jogos.MapGet("/{id:guid}", RotasDoJogo.Obter)
            .WithName("ObterJogo")
            .WithSummary("Página do jogo, com os jogadores convidados e a presença de cada um.")
            .Produces<JogoResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        jogos.MapPut("/{id:guid}", RotasDoJogo.Editar)
            .WithName("EditarJogo")
            .WithSummary("Só admin e só jogo que ainda não começou. 409 se o avulso cruzar o horário de um jogo do mensal.")
            .Produces<JogoResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapPost("/{id:guid}/cancelar", RotasDoJogo.Cancelar)
            .WithName("CancelarJogo")
            .WithSummary("Só admin e só antes do início. Cancelado não volta; no mensal, libera o horário para um avulso.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapPut("/{id:guid}/presenca", Presencas.Responder)
            .WithName("ResponderPresenca")
            .WithSummary("Vou ou Não vou, até o início. Lotado, o Vou entra na lista de espera (mensalista na frente).")
            .Produces<JogoResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapPut("/{id:guid}/jogadores/{usuarioId:guid}/presenca", Presencas.Ajustar)
            .WithName("AjustarPresenca")
            .WithSummary("Só admin, até o fim do jogo: ajusta a presença de um jogador.")
            .Produces<JogoResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapPost("/{id:guid}/convite", Convites.GerarDoAvulso)
            .WithName("GerarConviteDoAvulso")
            .WithSummary("Só admin de um avulso solto (o do mensal usa o convite do mensal). Gera um código novo.")
            .Produces<CodigoDeConvite>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static void MapConvites(RouteGroupBuilder convites)
    {
        convites.MapGet("/{codigo}", Convites.Obter)
            .WithName("ObterConvite")
            .WithSummary("Prévia do convite (mensal ou avulso solto). 404 para código que não existe ou foi trocado.")
            .Produces<ConviteResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        convites.MapPost("/{codigo}/entrar", Convites.Entrar)
            .AddEndpointFilter<RefazerSeMudou>()
            .WithName("EntrarPeloConvite")
            .WithSummary("Entra no mensal (vira mensalista) ou no avulso (vira convidado). Entrar de novo não duplica.")
            .Produces<ConviteAceito>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}

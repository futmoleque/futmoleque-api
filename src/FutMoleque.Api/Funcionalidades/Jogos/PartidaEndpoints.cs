namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Contrato da partida (Issue #55): busca de jogadores, administradores, adicionar e remover jogador, súmula, avaliação
/// e ranking. Busca e admins na Issue #56 (regra em BuscaDeJogadores e Administradores); súmula e encerrar partida na
/// #57 (regra em Sumula); avaliação, ranking e resultado na #58 (regra em Avaliacoes, Resultados e Resultado).
/// Admin = organizador ou administrador. Quem não é do mensal ou do jogo recebe 404, para não revelar que ele existe.
/// </summary>
public static class PartidaEndpoints
{
    public static IEndpointRouteBuilder MapPartida(this IEndpointRouteBuilder app)
    {
        app.MapGet("/jogadores", BuscaDeJogadores.Buscar)
            .RequireAuthorization()
            .WithTags("Jogadores")
            .WithName("BuscarJogadores")
            .WithSummary("Busca por apelido ou nome (3 letras ou mais; menos que isso, lista vazia), até 10, só cadastro completo.")
            .Produces<JogadorEncontrado[]>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        app.MapGet("/jogadores/{usuarioId:guid}/foto", FotoDoJogador.Obter)
            .RequireAuthorization()
            .WithTags("Jogadores")
            .WithName("ObterFotoDoJogador")
            .WithSummary("Bytes da foto de quem divide jogo ou mensal comigo (ou a minha). 404 sem foto ou para quem não divide.")
            .Produces<Stream>(StatusCodes.Status200OK, "image/jpeg", "image/png", "image/webp")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        MapAdministracaoDoMensal(app.MapGroup("/mensais").WithTags("Mensais").RequireAuthorization());
        MapAdministracaoDoJogo(app.MapGroup("/jogos").WithTags("Jogos").RequireAuthorization());
        MapPartidaDoJogo(app.MapGroup("/jogos").WithTags("Partida").RequireAuthorization());
        return app;
    }

    private static void MapAdministracaoDoMensal(RouteGroupBuilder mensais)
    {
        mensais.MapPut("/{id:guid}/administradores", Administradores.DefinirDoMensal)
            .WithName("DefinirAdministradoresDoMensal")
            .WithSummary("Só admin. Substitui os administradores (mensalistas); o organizador segue admin. Vale para todos os jogos do mensal.")
            .Produces<MembroDoMensal[]>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        mensais.MapPost("/{id:guid}/membros", Administradores.AdicionarAoMensal)
            .AddEndpointFilter<RefazerSeMudou>()
            .WithName("AdicionarMensalista")
            .WithSummary("Só admin. Adiciona como mensalista (entra nos jogos que ainda não começaram). Já membro: nada muda.")
            .Produces<MembroDoMensal[]>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        mensais.MapDelete("/{id:guid}/membros/{usuarioId:guid}", Administradores.RemoverDoMensal)
            .WithName("RemoverMensalista")
            .WithSummary("Só admin. Tira do mensal e dos jogos que ainda não começaram. 409 para o organizador.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        mensais.MapGet("/{id:guid}/ranking", RankingDoMensal.Obter)
            .WithName("ObterRankingDoAno")
            .WithSummary("Do mensal. Soma os jogos com ranking publicado que começaram no ano (padrão: o atual) ou no mês; a nota é a média. 409 se o mês não terminou.")
            .Produces<RankingDoAno>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static void MapAdministracaoDoJogo(RouteGroupBuilder jogos)
    {
        jogos.MapPut("/{id:guid}/administradores", Administradores.DefinirDoJogo)
            .WithName("DefinirAdministradoresDoJogo")
            .WithSummary("Só admin de avulso solto. Substitui os administradores (jogadores do avulso). 409 em jogo de mensal (use o do mensal).")
            .Produces<JogoResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapPost("/{id:guid}/jogadores", Administradores.AdicionarAoJogo)
            .AddEndpointFilter<RefazerSeMudou>()
            .WithName("AdicionarJogador")
            .WithSummary("Só admin. Antes do início entra confirmado (lotado: na espera); durante o jogo entra confirmado sem limite. 409 cancelado ou já terminou.")
            .Produces<JogoResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapPost("/{id:guid}/convidados", Administradores.ConvidarParaOJogo)
            .AddEndpointFilter<RefazerSeMudou>()
            .WithName("ConvidarJogadores")
            .WithSummary("Só admin, antes do início. Convida de 1 a 20 de uma vez (tudo ou nada); entram pendentes. Quem já está fica como está.")
            .Produces<JogoResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapPost("/{id:guid}/sem-conta", SemConta.Inserir)
            .AddEndpointFilter<RefazerSeMudou>()
            .WithName("InserirJogadorSemConta")
            .WithSummary("Só admin, até o fim do jogo. Põe em campo quem não está no app; lotado antes do início, na espera. O mesmo nome no mensal é a mesma pessoa.")
            .Produces<JogoResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapGet("/{id:guid}/sem-conta", SemConta.Sugerir)
            .WithName("SugerirJogadoresSemConta")
            .WithSummary("Só admin. Quem não tem conta e está em outros jogos deste mensal, mas não neste. No avulso solto, vazia.")
            .Produces<JogadorSemConta[]>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        jogos.MapPost("/{id:guid}/times/sortear", Times.Sortear)
            .WithName("SortearTimes")
            .WithSummary("Só admin, até o fim do jogo. Divide os confirmados em times equilibrados, sem gravar.")
            .Produces<TimesSorteados>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapPut("/{id:guid}/times", Times.Salvar)
            .WithName("SalvarTimes")
            .WithSummary("Só admin, até o fim do jogo. Substitui os times (só confirmados); lista vazia desfaz.")
            .Produces<JogoResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapDelete("/{id:guid}/jogadores/{usuarioId:guid}", Administradores.RemoverDoJogo)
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
        jogos.MapGet("/{id:guid}/estatisticas", Sumula.Obter)
            .WithName("ObterSumula")
            .WithSummary("A súmula: cada confirmado com gols, assistências, defesas e desarmes (todos do jogo veem).")
            .Produces<EstatisticaDoJogador[]>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        jogos.MapPut("/{id:guid}/estatisticas/{usuarioId:guid}", Sumula.Lancar)
            .AddEndpointFilter<RefazerSeMudou>()
            .WithName("LancarEstatisticas")
            .WithSummary("Admin, para qualquer um, do início do jogo até o ranking sair; o jogador, só para si, com o jogo rolando e na votação. De 0 a 30.")
            .Produces<EstatisticaDoJogador[]>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapPost("/{id:guid}/estatisticas/finalizar", Avaliacoes.Abrir)
            .AddEndpointFilter<RefazerSeMudou>()
            .WithName("FinalizarEstatisticas")
            .WithSummary("Só admin, depois do fim do jogo: fecha o lançamento e abre a votação. Sem isso, ela abre sozinha 1 h 30 min depois do fim.")
            .Produces<AvaliacaoResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapPost("/{id:guid}/encerrar", Sumula.Encerrar)
            .WithName("EncerrarPartida")
            .WithSummary("Só admin, com o jogo em andamento. O fim passa a ser agora e o lançamento das estatísticas começa. 409 se não está em andamento.")
            .Produces<JogoResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapGet("/{id:guid}/avaliacao", Avaliacoes.Obter)
            .WithName("ObterAvaliacao")
            .WithSummary("Fase, prazo, participantes e quem avaliou. Só as notas que eu dei; nunca as dos outros, nem para admin.")
            .Produces<AvaliacaoResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        jogos.MapPut("/{id:guid}/avaliacao", Avaliacoes.Avaliar)
            .AddEndpointFilter<RefazerSeMudou>()
            .WithName("Avaliar")
            .WithSummary("Só participante, com a avaliação aberta: as próprias estatísticas e notas de meia a 5 estrelas (de meia em meia) aos outros. Pode reenviar.")
            .Produces<AvaliacaoResposta>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapPost("/{id:guid}/avaliacao/nao-fui", Avaliacoes.NaoFui)
            .AddEndpointFilter<RefazerSeMudou>()
            .WithName("NaoFuiAoJogo")
            .WithSummary("Só participante, com a avaliação aberta. Sai dos participantes e apaga as notas que deu e recebeu. Sem volta.")
            .Produces<AvaliacaoResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapGet("/{id:guid}/organizador/avaliacoes", Organizadores.Avaliacoes)
            .WithName("ObterAvaliacoesDoOrganizador")
            .WithSummary("O que acharam dos jogos publicados de quem organiza este. Comentários sem o nome de quem escreveu.")
            .Produces<AvaliacoesDoOrganizador>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound);

        jogos.MapPost("/{id:guid}/avaliacao/encerrar", Avaliacoes.Encerrar)
            .WithName("EncerrarAvaliacao")
            .WithSummary("Só admin, com a votação aberta e todos os que têm conta votando (409 antes). Ninguém mais manda notas; os admins seguem editando as estatísticas.")
            .Produces<AvaliacaoResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapPost("/{id:guid}/ranking/publicar", Resultados.Publicar)
            .WithName("PublicarRanking")
            .WithSummary("Só admin, com a votação encerrada ou com todos votando. Trava notas e estatísticas. 409 antes disso ou já publicado.")
            .Produces<ResultadoResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        jogos.MapGet("/{id:guid}/resultado", Resultados.Obter)
            .WithName("ObterResultado")
            .WithSummary("Rankings, destaques e números da partida. 409 enquanto o ranking não saiu (sai sozinho 24 h depois do início da votação).")
            .Produces<ResultadoResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}

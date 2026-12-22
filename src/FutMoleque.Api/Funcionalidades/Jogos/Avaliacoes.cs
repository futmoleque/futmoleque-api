using System.Security.Claims;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Avaliação da partida (Issue #58): do fim do jogo até 24 h depois, cada participante manda as próprias estatísticas e
/// dá de 1 a 5 estrelas a cada um dos outros; um admin pode encerrar antes.
/// Quem disse Vou e não foi sai pelo "Não fui"; a experiência do jogo avalia o organizador (Issue #70).
/// Sigilo: a resposta só traz as notas e a experiência que quem pede deu; as dos outros nunca saem daqui, nem para admin.
/// </summary>
public static class Avaliacoes
{
    public static async Task<IResult> Obter(Guid id, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await RotasDoJogo.BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();

        return TypedResults.Ok(await RespostaAsync(db, jogo, eu, relogio.GetUtcNow(), cancelamento));
    }

    /// <summary>Grava as minhas estatísticas e as notas mandadas (cada uma substitui a anterior ao mesmo jogador).</summary>
    public static async Task<IResult> Avaliar(
        Guid id, AvaliacaoRequisicao corpo, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await RotasDoJogo.BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();
        if (!jogo.ParticipouDe(eu))
            return SoQuemJogou();
        var agora = relogio.GetUtcNow();
        if (AvaliacaoFechada(jogo, agora) is { } fechada)
            return fechada;
        if (Erros(jogo, eu, corpo) is { Count: > 0 } erros)
            return TypedResults.ValidationProblem(erros);

        await GravarEstatisticasAsync(db, jogo.Id, eu, corpo.Estatisticas, cancelamento);
        await GravarNotasAsync(db, jogo.Id, eu, corpo.Notas, cancelamento);
        if (corpo.Experiencia is { } experiencia)
            await GravarExperienciaAsync(db, jogo.Id, eu, experiencia, cancelamento);
        await RegistrarEnvioAsync(db, jogo.Id, eu, agora, cancelamento);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Ok(await RespostaAsync(db, jogo, eu, agora, cancelamento));
    }

    /// <summary>
    /// Disse Vou e não foi: sai dos participantes, e as notas que deu e recebeu, as estatísticas, a experiência e o envio dele
    /// são apagados. Sem volta pelo app.
    /// </summary>
    public static async Task<IResult> NaoFui(Guid id, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await RotasDoJogo.BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();
        if (!jogo.ParticipouDe(eu))
            return SoQuemJogou();
        var agora = relogio.GetUtcNow();
        if (AvaliacaoFechada(jogo, agora) is { } fechada)
            return fechada;

        Jogo.MarcarQueNaoFoi(jogo.JogadorDe(eu)!, agora);
        db.RemoveRange(await db.NotasDosJogos.Where(n => n.JogoId == id && (n.AvaliadorId == eu || n.AvaliadoId == eu)).ToListAsync(cancelamento));
        db.RemoveRange(await db.EstatisticasDosJogos.Where(e => e.JogoId == id && e.UsuarioId == eu).ToListAsync(cancelamento));
        db.RemoveRange(await db.ExperienciasDosJogos.Where(e => e.JogoId == id && e.UsuarioId == eu).ToListAsync(cancelamento));
        db.RemoveRange(await db.AvaliacoesEnviadas.Where(a => a.JogoId == id && a.UsuarioId == eu).ToListAsync(cancelamento));
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Ok(await RespostaAsync(db, jogo, eu, agora, cancelamento));
    }

    private static IResult SoQuemJogou() =>
        TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Acesso negado", detail: "Só quem jogou a partida avalia.");

    /// <summary>Só admin, com a avaliação aberta: ninguém mais manda notas (o ranking sai quando publicarem ou no prazo).</summary>
    public static async Task<IResult> Encerrar(Guid id, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await RotasDoJogo.BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();
        if (!jogo.AdministradoPor(eu))
            return Problemas.SoAdmin();
        var agora = relogio.GetUtcNow();
        if (AvaliacaoFechada(jogo, agora) is { } fechada)
            return fechada;

        jogo.EncerrarAvaliacao(agora);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Ok(await RespostaAsync(db, jogo, eu, agora, cancelamento));
    }

    /// <summary>409 fora da fase aberta, com o motivo.</summary>
    private static IResult? AvaliacaoFechada(Jogo jogo, DateTimeOffset agora) => jogo.FaseDaAvaliacaoEm(agora) switch
    {
        FaseDaAvaliacao.Aguardando when jogo.Cancelado => Problemas.Conflito("O jogo foi cancelado."),
        FaseDaAvaliacao.Aguardando => Problemas.Conflito("A avaliação abre no fim do jogo."),
        FaseDaAvaliacao.Encerrada => Problemas.Conflito("A avaliação foi encerrada."),
        FaseDaAvaliacao.Publicada => Problemas.Conflito(Problemas.RankingPublicado),
        _ => null,
    };

    /// <summary>Os erros das notas e da experiência: o organizador não avalia a si mesmo.</summary>
    private static Dictionary<string, string[]> Erros(Jogo jogo, Guid eu, AvaliacaoRequisicao corpo)
    {
        var erros = ErrosDasNotas(jogo, eu, corpo.Notas);
        if (corpo.Experiencia is not null && jogo.OrganizadoPor(eu))
            erros[nameof(corpo.Experiencia)] = ["Quem organiza o jogo não avalia a própria organização."];
        return erros;
    }

    /// <summary>Nota só para outro participante, uma por jogador (400 em Notas[i].UsuarioId).</summary>
    private static Dictionary<string, string[]> ErrosDasNotas(Jogo jogo, Guid eu, NotaRequisicao[] notas)
    {
        var erros = new Dictionary<string, string[]>();
        var vistos = new HashSet<Guid>();
        for (var i = 0; i < notas.Length; i++)
        {
            if (notas[i]?.UsuarioId is not { } avaliado)
            {
                erros[$"Notas[{i}].UsuarioId"] = ["Escolha o jogador."];
                continue;
            }
            var erro = avaliado == eu ? "Você não dá nota a si mesmo."
                : !jogo.ParticipouDe(avaliado) ? "Só quem jogou a partida recebe nota."
                : !vistos.Add(avaliado) ? "Uma nota por jogador."
                : null;
            if (erro is not null)
                erros[$"Notas[{i}].UsuarioId"] = [erro];
        }
        return erros;
    }

    /// <summary>As minhas estatísticas na mesma tabela da súmula: vale a última gravação (minha ou de um admin).</summary>
    private static async Task GravarEstatisticasAsync(
        FutMolequeDb db, Guid jogoId, Guid eu, EstatisticasRequisicao estatisticas, CancellationToken cancelamento)
    {
        var estatistica = await db.EstatisticasDosJogos.FindAsync([jogoId, eu], cancelamento);
        if (estatistica is null)
        {
            estatistica = new EstatisticaDoJogo { JogoId = jogoId, UsuarioId = eu };
            db.EstatisticasDosJogos.Add(estatistica);
        }
        estatistica.Lancar(estatisticas);
    }

    /// <summary>Cada nota mandada substitui a anterior ao mesmo jogador; as que não vieram ficam como estavam.</summary>
    private static async Task GravarNotasAsync(
        FutMolequeDb db, Guid jogoId, Guid eu, NotaRequisicao[] notas, CancellationToken cancelamento)
    {
        var dadas = await db.NotasDosJogos
            .Where(n => n.JogoId == jogoId && n.AvaliadorId == eu)
            .ToDictionaryAsync(n => n.AvaliadoId, cancelamento);
        foreach (var nota in notas)
        {
            var avaliado = nota.UsuarioId!.Value;
            if (!dadas.TryGetValue(avaliado, out var dada))
            {
                dada = new NotaDoJogo { JogoId = jogoId, AvaliadorId = eu, AvaliadoId = avaliado };
                db.NotasDosJogos.Add(dada);
            }
            dada.Dar(nota.Estrelas!.Value);
        }
    }

    private static async Task GravarExperienciaAsync(
        FutMolequeDb db, Guid jogoId, Guid eu, ExperienciaRequisicao corpo, CancellationToken cancelamento)
    {
        var experiencia = await db.ExperienciasDosJogos.FindAsync([jogoId, eu], cancelamento);
        if (experiencia is null)
        {
            experiencia = new ExperienciaDoJogo { JogoId = jogoId, UsuarioId = eu };
            db.ExperienciasDosJogos.Add(experiencia);
        }
        experiencia.Contar(corpo);
    }

    private static async Task RegistrarEnvioAsync(FutMolequeDb db, Guid jogoId, Guid eu, DateTimeOffset agora, CancellationToken cancelamento)
    {
        var enviada = await db.AvaliacoesEnviadas.FindAsync([jogoId, eu], cancelamento);
        if (enviada is null)
        {
            enviada = new AvaliacaoEnviada { JogoId = jogoId, UsuarioId = eu };
            db.AvaliacoesEnviadas.Add(enviada);
        }
        enviada.EnviadaEm = agora.ToUniversalTime();
    }

    /// <summary>A avaliação vista por quem pede: só as notas que ele deu (as dos outros nunca são lidas aqui).</summary>
    private static async Task<AvaliacaoResposta> RespostaAsync(
        FutMolequeDb db, Jogo jogo, Guid eu, DateTimeOffset agora, CancellationToken cancelamento)
    {
        var avaliacao = RespostasDeJogos.Avaliacao(jogo, agora);
        var avaliaram = await QuemAvaliou.DoJogoAsync(db, jogo, cancelamento);
        var souParticipante = jogo.ParticipouDe(eu);
        var minhasNotas = await db.NotasDosJogos.AsNoTracking()
            .Where(n => n.JogoId == jogo.Id && n.AvaliadorId == eu)
            .OrderBy(n => EF.Property<DateTimeOffset>(n, DatasDoRegistro.Criacao))
            .Select(n => new MinhaNota(n.AvaliadoId, n.Estrelas))
            .ToArrayAsync(cancelamento);
        var minhaExperiencia = await db.ExperienciasDosJogos.AsNoTracking()
            .Where(e => e.JogoId == jogo.Id && e.UsuarioId == eu)
            .Select(e => new MinhaExperiencia(e.Positiva, e.Comentario))
            .FirstOrDefaultAsync(cancelamento);
        var participantes = RespostasDeJogos.ParticipantesEmOrdem(jogo).ToList();

        return new AvaliacaoResposta(
            avaliacao.Fase, avaliacao.VotacaoAbreEm, avaliacao.TerminaEm, avaliacao.PublicadaEm, souParticipante, avaliaram.Contains(eu),
            souParticipante ? await MinhasEstatisticasAsync(db, jogo.Id, eu, cancelamento) : null,
            minhasNotas,
            [.. participantes.Select(p => new ParticipanteDaAvaliacao(
                p.UsuarioId, p.Usuario.NomeDeExibicao, p.Usuario.PosicaoPrincipal, avaliaram.Contains(p.UsuarioId), p.UsuarioId == eu,
                p.Usuario.NomeCompleto, p.Usuario.FotoAtualizadaEm, p.Usuario.SemConta))],
            avaliaram.Count,
            RespostasDeJogos.QuemNaoAvaliou(participantes, avaliaram),
            minhaExperiencia,
            RespostasDeJogos.Avaliadores(jogo),
            PodeEncerrar: avaliacao.Fase == FaseDaAvaliacao.Aberta && jogo.AdministradoPor(eu));
    }

    private static async Task<Estatisticas> MinhasEstatisticasAsync(FutMolequeDb db, Guid jogoId, Guid eu, CancellationToken cancelamento) =>
        await db.EstatisticasDosJogos.AsNoTracking()
            .Where(e => e.JogoId == jogoId && e.UsuarioId == eu)
            .Select(e => new Estatisticas(e.Gols, e.Assistencias, e.Defesas, e.Desarmes))
            .FirstOrDefaultAsync(cancelamento)
        ?? new Estatisticas(0, 0, 0, 0);
}

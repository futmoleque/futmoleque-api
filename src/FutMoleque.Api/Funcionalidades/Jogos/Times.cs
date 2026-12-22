using System.Security.Claims;
using FutMoleque.Api.Infra.Banco;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Separar times (Issue #72): um admin sorteia (sem gravar) e salva, até o fim do jogo; todos do jogo veem os times.
/// Sigilo: a média usada no sorteio nunca sai daqui.
/// </summary>
public static class Times
{
    public static async Task<IResult> Sortear(
        Guid id, SorteioRequisicao corpo, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, Random aleatorio,
        CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await RotasDoJogo.BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();
        if (!jogo.AdministradoPor(eu))
            return Problemas.SoAdmin();
        var agora = relogio.GetUtcNow();
        if (TimesFechados(jogo, agora) is { } fechados)
            return fechados;
        var quantidade = corpo.Quantidade!.Value;
        if (quantidade > jogo.Confirmados)
            return Problemas.Campo(nameof(corpo.Quantidade), "Não há jogadores confirmados para tantos times.");

        var medias = await Resultados.MediasPublicadasAsync(db, [.. jogo.Participantes.Select(j => j.UsuarioId)], agora, cancelamento);
        var jogadores = jogo.Participantes
            .Select(j => new SorteioDeTimes.Jogador(j.UsuarioId, j.Usuario.PosicaoPrincipal, medias.TryGetValue(j.UsuarioId, out var media) ? media : null))
            .ToList();
        return TypedResults.Ok(new TimesSorteados(
            [.. SorteioDeTimes.Sortear(jogadores, quantidade, aleatorio).Select((time, i) => new TimeSorteado(i + 1, time))]));
    }

    /// <summary>Substitui os times do jogo: confirmado fora da lista fica sem time.</summary>
    public static async Task<IResult> Salvar(
        Guid id, TimesRequisicao corpo, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var eu = Logado.Id(logado);
        if (await RotasDoJogo.BuscarAsync(db, id, eu, cancelamento) is not { } jogo)
            return TypedResults.NotFound();
        if (!jogo.AdministradoPor(eu))
            return Problemas.SoAdmin();
        var agora = relogio.GetUtcNow();
        if (TimesFechados(jogo, agora) is { } fechados)
            return fechados;
        if (Erros(jogo, corpo.Times) is { Count: > 0 } erros)
            return TypedResults.ValidationProblem(erros);

        jogo.DefinirTimes([.. corpo.Times.Select(t => t.Jogadores)]);
        await db.SaveChangesAsync(cancelamento);
        return TypedResults.Ok(await RotasDoJogo.RespostaAsync(db, jogo, eu, agora, cancelamento));
    }

    private static IResult? TimesFechados(Jogo jogo, DateTimeOffset agora) => jogo.SituacaoEm(agora) switch
    {
        SituacaoDoJogo.Cancelado => Problemas.Conflito("O jogo foi cancelado."),
        SituacaoDoJogo.Finalizado => Problemas.Conflito("O jogo já terminou: os times não mudam mais."),
        _ => null,
    };

    /// <summary>Só confirmado, e num time só (400 em Times[i].Jogadores).</summary>
    private static Dictionary<string, string[]> Erros(Jogo jogo, TimeRequisicao[] times)
    {
        var erros = new Dictionary<string, string[]>();
        var vistos = new HashSet<Guid>();
        for (var i = 0; i < times.Length; i++)
        {
            var erro = times[i]?.Jogadores is not { } jogadores ? "Informe os jogadores do time."
                : !jogadores.All(jogo.ParticipouDe) ? "Só jogador confirmado entra num time. Atualize a lista e tente de novo."
                : !jogadores.All(vistos.Add) ? "Cada jogador fica num time só."
                : null;
            if (erro is not null)
                erros[$"Times[{i}].Jogadores"] = [erro];
        }
        return erros;
    }
}

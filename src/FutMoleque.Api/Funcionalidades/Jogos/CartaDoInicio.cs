using System.Security.Claims;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// A carta da tela inicial (Issue #82), calculada na leitura: nada é gravado e nenhuma tarefa a troca. O prêmio vale de quando o ranking
/// sai até 7 dias depois ou até começar o próximo jogo em que a pessoa está confirmada. O melhor do mês vem antes dos prêmios da partida.
/// </summary>
public static class CartasDoInicio
{
    private static readonly TimeSpan Validade = TimeSpan.FromDays(7);
    /// <summary>Do fim do jogo ao fim da carta passam no máximo 7 dias e 25 h 30 (lançamento, votação e validade); com folga.</summary>
    private static readonly TimeSpan Busca = TimeSpan.FromDays(9);
    private static readonly CartaDoInicio Base = new(TipoDaCartaDoInicio.Base, [], null, null, null);

    public static async Task<IResult> Obter(ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        var (eu, agora) = (Logado.Id(logado), relogio.GetUtcNow());
        var meus = MeusJogos(db, eu);
        var inicios = await meus.Where(j => j.Inicio > agora - Busca && j.Inicio < agora + Validade).Select(j => j.Inicio).ToListAsync(cancelamento);
        // Até quando vale o que saiu nesse instante (nulo: já passou).
        DateTimeOffset? ValeAte(DateTimeOffset saiu)
        {
            var ate = inicios.Where(i => i > saiu).Append(saiu + Validade).Min();
            return agora < ate ? ate : null;
        }

        var daPartida = await DaPartidaAsync(db, meus, eu, agora, ValeAte, cancelamento);
        var doMes = await DoMesAsync(db, meus, eu, agora, ValeAte, cancelamento);
        return TypedResults.Ok(Juntar(doMes, daPartida) ?? Base);
    }

    /// <summary>A do mês, com os prêmios da inform que ainda vale (a Bola Bucha não entra); senão a da partida.</summary>
    private static CartaDoInicio? Juntar(CartaDoInicio? doMes, CartaDoInicio? daPartida) =>
        doMes is null ? daPartida
        : daPartida is not { Tipo: TipoDaCartaDoInicio.Inform } inform ? doMes
        : doMes with { Premios = [.. doMes.Premios, .. inform.Premios], ValeAte = inform.ValeAte < doMes.ValeAte ? inform.ValeAte : doMes.ValeAte };

    /// <summary>A partida premiada cujo ranking saiu por último, entre as que ainda valem.</summary>
    private static async Task<CartaDoInicio?> DaPartidaAsync(
        FutMolequeDb db, IQueryable<Jogo> meus, Guid eu, DateTimeOffset agora, Func<DateTimeOffset, DateTimeOffset?> valeAte, CancellationToken cancelamento)
    {
        var valendo = (await ComJogadores(meus.Where(Jogo.ComRankingPublicado(agora)).Where(j => j.Fim > agora - Busca)).ToListAsync(cancelamento))
            .Select(j => (Jogo: j, Saiu: j.RankingSaiuEm(agora)!.Value))
            .Where(j => valeAte(j.Saiu) is not null)
            .OrderByDescending(j => j.Saiu)
            .ToList();
        var participantes = await Resultados.ParticipantesAsync(db, [.. valendo.Select(j => j.Jogo)], agora, cancelamento);

        foreach (var (jogo, saiu) in valendo)
        {
            var premios = Premios(Resultado.Destaques(Resultado.Rankings(participantes[jogo.Id])), eu, jogo.Nome);
            if (premios.Length == 0)
                continue;
            var meu = participantes[jogo.Id].Single(p => p.UsuarioId == eu);
            var tipo = premios[0].Premio == Premio.BolaBucha ? TipoDaCartaDoInicio.BolaBucha : TipoDaCartaDoInicio.Inform;
            return new CartaDoInicio(tipo, premios, meu.Nota, meu.Estatisticas, NoFuso(valeAte(saiu)!.Value, jogo.FusoHorario));
        }
        return null;
    }

    /// <summary>Os destaques da pessoa, na ordem em que vão escritos. O Bola Bucha fica só com ele, mesmo artilheiro.</summary>
    private static PremioDoJogador[] Premios(Destaques destaques, Guid eu, string origem)
    {
        if (destaques.BolaBucha is { } bucha && bucha.UsuarioId == eu)
            return [new(Premio.BolaBucha, origem, bucha.Valor)];
        (Premio Premio, Destaque? Destaque)[] todos =
        [
            (Premio.MelhorDaPartida, destaques.MelhorDaPartida), (Premio.Artilheiro, destaques.Artilheiro), (Premio.Garcom, destaques.Garcom),
            (Premio.Paredao, destaques.Paredao), (Premio.Xerife, destaques.Xerife),
        ];
        return [.. todos.Where(p => p.Destaque?.UsuarioId == eu).Select(p => new PremioDoJogador(p.Premio, origem, p.Destaque!.Valor))];
    }

    /// <summary>Melhor do mês passado em um ou mais mensais: um prêmio de cada, com os números do que valeu por último.</summary>
    private static async Task<CartaDoInicio?> DoMesAsync(
        FutMolequeDb db, IQueryable<Jogo> meus, Guid eu, DateTimeOffset agora, Func<DateTimeOffset, DateTimeOffset?> valeAte, CancellationToken cancelamento)
    {
        var mensais = await meus.Where(j => j.MensalId != null && j.Inicio < agora && j.Inicio > agora.AddDays(-31) - Busca)
            .Select(j => new { Id = j.MensalId!.Value, j.Mensal!.Nome, j.Mensal.Fuso })
            .Distinct()
            .ToListAsync(cancelamento);
        var cartas = new List<(CartaDoInicio Carta, DateTimeOffset Desde)>();
        foreach (var mensal in mensais)
        {
            var fuso = Agenda.FusoHorario(mensal.Fuso);
            var (desde, ate) = RankingDoMensal.MesPassado(agora, fuso);
            if (ate < agora - Busca || await MelhorDoMesAsync(db, mensal.Id, desde, ate, agora, cancelamento) is not { } melhor || melhor.Jogador.UsuarioId != eu)
                continue;
            if (valeAte(melhor.Saiu) is { } vale)
                cartas.Add((new CartaDoInicio(
                    TipoDaCartaDoInicio.Mes, [new(Premio.MelhorDoMes, mensal.Nome, melhor.Jogador.Nota!.Value)], melhor.Jogador.Nota, melhor.Jogador.Estatisticas,
                    NoFuso(vale, fuso)), melhor.Saiu));
        }

        var emOrdem = cartas.OrderByDescending(c => c.Desde).Select(c => c.Carta).ToList();
        return emOrdem.Count == 0 ? null : emOrdem[0] with { Premios = [.. emOrdem.SelectMany(c => c.Premios)], ValeAte = emOrdem.Min(c => c.ValeAte) };
    }

    /// <summary>
    /// O 1º em nota do mês e quando isso ficou definido: o mês terminou e todos os jogos dele que alguém jogou têm ranking (nulo até lá,
    /// para o melhor do mês não mudar de dono).
    /// </summary>
    private static async Task<(Resultado.Participante Jogador, DateTimeOffset Saiu)?> MelhorDoMesAsync(
        FutMolequeDb db, Guid mensalId, DateTimeOffset desde, DateTimeOffset ate, DateTimeOffset agora, CancellationToken cancelamento)
    {
        var jogos = (await ComJogadores(db.Jogos.Where(j => j.MensalId == mensalId && j.Situacao != SituacaoDoJogo.Cancelado && j.Inicio >= desde && j.Inicio < ate))
            .ToListAsync(cancelamento)).Where(j => j.Participantes.Any()).ToList();
        var saidas = jogos.Select(j => j.RankingSaiuEm(agora)).ToList();
        if (saidas.Contains(null))
            return null;

        var partidas = (await Resultados.ParticipantesAsync(db, jogos, agora, cancelamento)).Values;
        var mes = Resultado.DoAno(partidas);
        return Resultado.Rankings(mes).Nota.FirstOrDefault() is { } primeiro
            ? (mes.Single(p => p.UsuarioId == primeiro.UsuarioId), saidas.Append(ate).Max()!.Value)
            : null;
    }

    /// <summary>Os jogos em que a pessoa está confirmada, fora os cancelados.</summary>
    internal static IQueryable<Jogo> MeusJogos(FutMolequeDb db, Guid eu) =>
        db.Jogos.Where(j => j.Situacao != SituacaoDoJogo.Cancelado
            && j.Jogadores.Any(x => x.UsuarioId == eu && x.Resposta == RespostaDePresenca.Vou && !x.NaEspera && x.RemovidoEm == null));

    private static IQueryable<Jogo> ComJogadores(IQueryable<Jogo> jogos) =>
        jogos.AsNoTracking().Include(j => j.Jogadores).ThenInclude(j => j.Usuario).AsSplitQuery();

    private static DateTimeOffset NoFuso(DateTimeOffset instante, TimeZoneInfo fuso) => TimeZoneInfo.ConvertTime(instante, fuso);
}

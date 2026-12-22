using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Quem avaliou cada partida: mandou a avaliação e deu nota a todos os outros participantes (com um participante só,
/// basta mandar). Lê só quem deu nota a quem, nunca as estrelas.
/// </summary>
public static class QuemAvaliou
{
    public static async Task<IReadOnlySet<Guid>> DoJogoAsync(FutMolequeDb db, Jogo jogo, CancellationToken cancelamento) =>
        (await DosJogosAsync(db, [jogo], cancelamento))[jogo.Id];

    /// <summary>Para vários jogos (com os jogadores carregados) em duas consultas, sem uma por jogo.</summary>
    public static async Task<Dictionary<Guid, IReadOnlySet<Guid>>> DosJogosAsync(
        FutMolequeDb db, IReadOnlyCollection<Jogo> jogos, CancellationToken cancelamento)
    {
        var ids = jogos.Select(j => j.Id).ToList();
        var enviadas = (await db.AvaliacoesEnviadas.AsNoTracking()
                .Where(a => ids.Contains(a.JogoId))
                .Select(a => new { a.JogoId, a.UsuarioId })
                .ToListAsync(cancelamento))
            .ToLookup(a => a.JogoId, a => a.UsuarioId);
        var pares = (await db.NotasDosJogos.AsNoTracking()
                .Where(n => ids.Contains(n.JogoId))
                .Select(n => new { n.JogoId, n.AvaliadorId, n.AvaliadoId })
                .ToListAsync(cancelamento))
            .ToLookup(n => n.JogoId, n => (n.AvaliadorId, n.AvaliadoId));
        return jogos.ToDictionary(j => j.Id, j => Avaliaram(j.Participantes.Select(p => p.UsuarioId).ToHashSet(), enviadas[j.Id], pares[j.Id]));
    }

    /// <summary>Dos participantes, os que mandaram a avaliação e deram nota a cada um dos outros.</summary>
    public static IReadOnlySet<Guid> Avaliaram(
        IReadOnlySet<Guid> participantes, IEnumerable<Guid> enviaram, IEnumerable<(Guid Avaliador, Guid Avaliado)> notas)
    {
        var avaliadosPor = notas
            .Where(n => n.Avaliador != n.Avaliado && participantes.Contains(n.Avaliado))
            .GroupBy(n => n.Avaliador)
            .ToDictionary(g => g.Key, g => g.Select(n => n.Avaliado).Distinct().Count());
        return enviaram
            .Where(participantes.Contains)
            .Where(p => avaliadosPor.GetValueOrDefault(p) == participantes.Count - 1)
            .ToHashSet();
    }
}

using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Quantas partidas cada um jogou, que definem a categoria da cartinha (Issue #89): os jogos terminados em que estava confirmado, a mesma
/// conta de MeusTotais. Contadas na leitura: quem é removido de um jogo ou tem a presença corrigida perde a partida sozinho.
/// </summary>
public static class PartidasJogadas
{
    public static async Task<int> DoJogadorAsync(FutMolequeDb db, Guid usuarioId, DateTimeOffset agora, CancellationToken cancelamento = default) =>
        (await DosJogadoresAsync(db, [usuarioId], agora, cancelamento)).GetValueOrDefault(usuarioId);

    /// <summary>Só vem quem já jogou alguma.</summary>
    public static Task<Dictionary<Guid, int>> DosJogadoresAsync(
        FutMolequeDb db, IReadOnlyCollection<Guid> usuarioIds, DateTimeOffset agora, CancellationToken cancelamento = default) =>
        db.Set<JogadorDoJogo>()
            .Where(j => usuarioIds.Contains(j.UsuarioId) && j.Resposta == RespostaDePresenca.Vou && !j.NaEspera && j.RemovidoEm == null
                && db.Jogos.Where(Jogo.Terminado(agora)).Any(jogo => jogo.Id == j.JogoId))
            .GroupBy(j => j.UsuarioId)
            .Select(g => new { g.Key, Partidas = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Partidas, cancelamento);
}

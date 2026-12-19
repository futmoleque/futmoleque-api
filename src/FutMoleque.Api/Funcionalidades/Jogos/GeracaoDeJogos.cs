using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Mantém os próximos 4 jogos de cada mensal criados. Roda na leitura (a API grátis dorme, então não há tarefa agendada)
/// e não duplica: o índice único (mensal_id, ocorrencia) e uma trava por mensal seguram duas leituras ao mesmo tempo.
/// </summary>
public static class GeracaoDeJogos
{
    public static async Task GarantirAsync(FutMolequeDb db, IReadOnlyCollection<Guid> mensalIds, DateTimeOffset agora, CancellationToken cancelamento)
    {
        if (mensalIds.Count == 0)
            return;

        var mensais = await db.Mensais.Include(m => m.Membros).Where(m => mensalIds.Contains(m.Id)).ToListAsync(cancelamento);
        if ((await FaltandoAsync(db, mensais, agora, cancelamento)).Count == 0)
            return;

        await using var transacao = await db.Database.BeginTransactionAsync(cancelamento);
        foreach (var mensal in mensais.OrderBy(m => m.Id))
            await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({Trava(mensal.Id)})", cancelamento);

        foreach (var (mensal, data) in await FaltandoAsync(db, mensais, agora, cancelamento))
            db.Jogos.Add(Jogo.DaSemana(mensal, data, agora));
        await db.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
    }

    /// <summary>
    /// O mensal foi editado: os jogos futuros da semana que seguem a regra nova recebem os dados e o horário novos;
    /// os que caíram fora dela (mudou o dia ou a data do próximo jogo) saem. Depois, a geração cria os que faltam.
    /// </summary>
    public static async Task ReprogramarAsync(FutMolequeDb db, Mensal mensal, DateTimeOffset agora, CancellationToken cancelamento)
    {
        var futuros = await db.Jogos.Include(j => j.Jogadores)
            .Where(j => j.MensalId == mensal.Id && j.Tipo == TipoDeJogo.Mensal && j.Inicio > agora)
            .ToListAsync(cancelamento);

        foreach (var jogo in futuros)
        {
            if (!mensal.TemJogoEm(jogo.Ocorrencia!.Value))
                db.Jogos.Remove(jogo);
            else if (jogo.Agendado)
                jogo.SeguirMensal(mensal);
        }
        await db.SaveChangesAsync(cancelamento);
        await GarantirAsync(db, [mensal.Id], agora, cancelamento);
    }

    private static async Task<List<(Mensal Mensal, DateOnly Data)>> FaltandoAsync(
        FutMolequeDb db, List<Mensal> mensais, DateTimeOffset agora, CancellationToken cancelamento)
    {
        var datas = mensais.ToDictionary(m => m.Id, m => Agenda.ProximasDatas(m, agora));
        var desde = datas.Values.SelectMany(d => d).Min();
        var ids = datas.Keys.ToList();
        var existentes = (await db.Jogos
                .Where(j => j.MensalId != null && ids.Contains(j.MensalId.Value) && j.Ocorrencia >= desde)
                .Select(j => new { MensalId = j.MensalId!.Value, Ocorrencia = j.Ocorrencia!.Value })
                .ToListAsync(cancelamento))
            .Select(j => (j.MensalId, j.Ocorrencia))
            .ToHashSet();

        return [.. mensais.SelectMany(m => datas[m.Id].Where(d => !existentes.Contains((m.Id, d))).Select(d => (m, d)))];
    }

    /// <summary>Chave da trava do Postgres para o mensal (pg_advisory_xact_lock, solta no fim da transação).</summary>
    private static long Trava(Guid mensalId)
    {
        var bytes = mensalId.ToByteArray();
        return BitConverter.ToInt64(bytes, 0) ^ BitConverter.ToInt64(bytes, 8);
    }
}

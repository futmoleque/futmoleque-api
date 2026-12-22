using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Mantém os próximos 4 jogos de cada horário de cada mensal criados. Roda na leitura (a API grátis dorme, então não há
/// tarefa agendada) e não duplica: o índice único (mensal_horario_id, ocorrencia) e uma trava por mensal seguram duas leituras ao mesmo tempo.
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

        foreach (var (mensal, horario, data) in await FaltandoAsync(db, mensais, agora, cancelamento))
            db.Jogos.Add(Jogo.DaSemana(mensal, horario, data, agora));
        await db.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
    }

    /// <summary>
    /// O mensal foi editado: os jogos futuros da semana que seguem a regra nova recebem os dados e o horário novos;
    /// os que caíram fora dela (o horário saiu ou mudou de dia) saem.
    /// Fica como está o jogo que, pela regra, já teria começado (remarcado para depois ou com o horário novo já passado hoje).
    /// Salva o mensal junto e depois a geração cria os que faltam.
    /// </summary>
    public static async Task ReprogramarAsync(FutMolequeDb db, Mensal mensal, DateTimeOffset agora, CancellationToken cancelamento)
    {
        var futuros = await db.Jogos.Include(j => j.Jogadores)
            .Where(j => j.MensalId == mensal.Id && j.Tipo == TipoDeJogo.Mensal && j.Inicio > agora)
            .ToListAsync(cancelamento);

        foreach (var jogo in futuros)
        {
            var horario = mensal.Horarios.FirstOrDefault(h => h.Id == jogo.MensalHorarioId);
            if (horario is null || !mensal.TemJogoEm(horario, jogo.Ocorrencia!.Value))
                db.Jogos.Remove(jogo);
            else if (!jogo.Cancelado && mensal.IntervaloEm(horario, jogo.Ocorrencia.Value).Inicio > agora)
                jogo.SeguirMensal(mensal, horario);
        }
        await db.SaveChangesAsync(cancelamento);
        await GarantirAsync(db, [mensal.Id], agora, cancelamento);
    }

    private static async Task<List<(Mensal Mensal, MensalHorario Horario, DateOnly Data)>> FaltandoAsync(
        FutMolequeDb db, List<Mensal> mensais, DateTimeOffset agora, CancellationToken cancelamento)
    {
        var previstos = mensais
            .SelectMany(m => m.Horarios.SelectMany(h => Agenda.ProximasDatas(m, h, agora).Select(d => (Mensal: m, Horario: h, Data: d))))
            .ToList();
        if (previstos.Count == 0)
            return [];

        var desde = previstos.Min(p => p.Data);
        var horarioIds = previstos.Select(p => p.Horario.Id).Distinct().ToList();
        var existentes = (await db.Jogos
                .Where(j => j.MensalHorarioId != null && horarioIds.Contains(j.MensalHorarioId.Value) && j.Ocorrencia >= desde)
                .Select(j => new { HorarioId = j.MensalHorarioId!.Value, Ocorrencia = j.Ocorrencia!.Value })
                .ToListAsync(cancelamento))
            .Select(j => (j.HorarioId, j.Ocorrencia))
            .ToHashSet();

        return [.. previstos.Where(p => !existentes.Contains((p.Horario.Id, p.Data)))];
    }

    /// <summary>Chave da trava do Postgres para o mensal (pg_advisory_xact_lock, solta no fim da transação).</summary>
    private static long Trava(Guid mensalId)
    {
        var bytes = mensalId.ToByteArray();
        return BitConverter.ToInt64(bytes, 0) ^ BitConverter.ToInt64(bytes, 8);
    }
}

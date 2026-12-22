using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Um jogo de um mensal não pode cruzar o horário (início até o fim) de outro jogo agendado do mesmo mensal,
/// nem de um jogo ainda não gerado de qualquer horário do mensal (a conta sai da regra). Encostar pode; cancelado libera o horário,
/// e a partida encerrada antes da hora libera o resto dele (vale o fim efetivo).
/// </summary>
public static class ConflitosDeHorario
{
    public static async Task<bool> ExisteAsync(FutMolequeDb db, Mensal mensal, Intervalo intervalo, Guid jogoId, DateTimeOffset agora, CancellationToken cancelamento)
    {
        var inicio = intervalo.Inicio.ToUniversalTime();
        var fim = intervalo.Fim.ToUniversalTime();
        var cruzaAgendado = await db.Jogos.AnyAsync(j =>
            j.MensalId == mensal.Id && j.Id != jogoId && j.Situacao == SituacaoDoJogo.Agendado
            && j.Inicio < fim && inicio < (j.EncerradoEm ?? j.Fim),
            cancelamento);
        if (cruzaAgendado)
            return true;

        var pelaRegra = mensal.Horarios
            .SelectMany(h => Agenda.DatasQueCruzam(mensal, h, intervalo).Where(d => mensal.IntervaloEm(h, d).Inicio > agora).Select(d => (HorarioId: h.Id, Data: d)))
            .ToList();
        if (pelaRegra.Count == 0)
            return false;

        // O jogo já gerado foi conferido acima (agendado) ou foi cancelado (libera); só o que falta gerar conta pela regra,
        // e o que já começou sem ter sido gerado (mensal criado no meio do horário) não será mais.
        var horarioIds = pelaRegra.Select(p => p.HorarioId).Distinct().ToList();
        var datas = pelaRegra.Select(p => p.Data).Distinct().ToList();
        var gerados = (await db.Jogos
                .Where(j => j.MensalHorarioId != null && horarioIds.Contains(j.MensalHorarioId.Value) && datas.Contains(j.Ocorrencia!.Value))
                .Select(j => new { HorarioId = j.MensalHorarioId!.Value, Data = j.Ocorrencia!.Value })
                .ToListAsync(cancelamento))
            .Select(j => (j.HorarioId, j.Data))
            .ToHashSet();
        return pelaRegra.Any(p => !gerados.Contains(p));
    }
}

using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Um jogo de um mensal não pode cruzar o horário (início até o fim) de outro jogo agendado do mesmo mensal,
/// nem de uma semana ainda não gerada (a conta sai da regra do mensal). Encostar pode; cancelado libera o horário.
/// </summary>
public static class ConflitosDeHorario
{
    public static async Task<bool> ExisteAsync(FutMolequeDb db, Mensal mensal, Intervalo intervalo, Guid jogoId, CancellationToken cancelamento)
    {
        var inicio = intervalo.Inicio.ToUniversalTime();
        var fim = intervalo.Fim.ToUniversalTime();
        var cruzaAgendado = await db.Jogos.AnyAsync(j =>
            j.MensalId == mensal.Id && j.Id != jogoId && j.Situacao == SituacaoDoJogo.Agendado && j.Inicio < fim && inicio < j.Fim,
            cancelamento);
        if (cruzaAgendado)
            return true;

        var datas = Agenda.DatasQueCruzam(mensal, intervalo).ToList();
        if (datas.Count == 0)
            return false;

        // A semana já gerada foi conferida acima (agendada) ou foi cancelada (libera); só a que falta gerar conta pela regra.
        var geradas = await db.Jogos
            .Where(j => j.MensalId == mensal.Id && j.Ocorrencia != null && datas.Contains(j.Ocorrencia.Value))
            .Select(j => j.Ocorrencia!.Value)
            .ToListAsync(cancelamento);
        return datas.Except(geradas).Any();
    }
}

using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using FutMoleque.Api.Funcionalidades.Contas;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>Do início até o fim do jogo. Encostar não é cruzar: 08:30 às 10:30 e 10:30 às 11:30 não se cruzam.</summary>
public readonly record struct Intervalo(DateTimeOffset Inicio, DateTimeOffset Fim)
{
    public bool Cruza(Intervalo outro) => Inicio < outro.Fim && outro.Inicio < Fim;
}

/// <summary>Contas de data e horário dos jogos, sem banco: datas do mensal, intervalo no fuso e os próximos jogos.</summary>
public static class Agenda
{
    /// <summary>Cada horário do mensal mantém sempre os próximos 4 jogos criados.</summary>
    public const int SemanasGeradas = 4;

    public const string FormatoDoHorario = @"^([01]\d|2[0-3]):[0-5][05]$";
    public const string HorarioInvalido = "Horário inválido: use hh:mm, de 5 em 5 minutos.";

    private const int MinutosDaSemana = 7 * 24 * 60;

    private static readonly ConcurrentDictionary<string, TimeZoneInfo> Fusos = new();

    public static TimeZoneInfo FusoHorario(string fuso) => Fusos.GetOrAdd(fuso, TimeZoneInfo.FindSystemTimeZoneById);

    public static TimeOnly Horario(string hhmm) => TimeOnly.ParseExact(hhmm, "HH:mm", CultureInfo.InvariantCulture);

    public static string Texto(TimeOnly horario) => horario.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>Hoje em Brasília, pelo relógio da API (o TimeProvider dos serviços, que os testes trocam).</summary>
    public static DateOnly Hoje(ValidationContext contexto)
    {
        var relogio = contexto.GetService(typeof(TimeProvider)) as TimeProvider ?? TimeProvider.System;
        return DataNoFuso(relogio.GetUtcNow(), Fuso.Brasilia);
    }

    /// <summary>O jogo que começa nessa data e horário do fuso; passando da meia-noite, termina no dia seguinte.</summary>
    public static Intervalo Intervalo(DateOnly data, TimeOnly horario, int duracaoMinutos, TimeZoneInfo fuso)
    {
        var local = data.ToDateTime(horario);
        var inicio = new DateTimeOffset(local, fuso.GetUtcOffset(local));
        return new(inicio, inicio.AddMinutes(duracaoMinutos));
    }

    public static DateOnly DataNoFuso(DateTimeOffset instante, TimeZoneInfo fuso) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instante, fuso).DateTime);

    /// <summary>
    /// Os índices dos horários que cruzam um anterior da lista, contando a semana como um ciclo
    /// (sábado 23:00 com 2 horas cruza domingo 00:30). Encostar pode. Itens incompletos ficam de fora.
    /// </summary>
    public static IEnumerable<int> HorariosQueCruzam(IReadOnlyList<HorarioRequisicao?> horarios, int duracaoMinutos)
    {
        var inicios = new int?[horarios.Count];
        for (var i = 0; i < horarios.Count; i++)
        {
            if (horarios[i] is not { DiaDaSemana: { } dia, HorarioInicio: { } texto }
                || !TimeOnly.TryParseExact(texto, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var horario))
                continue;

            var inicio = (int)dia * 24 * 60 + horario.Hour * 60 + horario.Minute;
            if (inicios.Take(i).Any(outro => outro is { } o && CruzaNaSemana(inicio, o, duracaoMinutos)))
                yield return i;
            inicios[i] = inicio;
        }
    }

    private static bool CruzaNaSemana(int a, int b, int duracao)
    {
        var distancia = Math.Abs(a - b) % MinutosDaSemana;
        return Math.Min(distancia, MinutosDaSemana - distancia) < duracao;
    }

    /// <summary>As datas dos próximos jogos do horário que ainda não terminaram (o de hoje, se ainda estiver rolando, conta).</summary>
    public static DateOnly[] ProximasDatas(Mensal mensal, MensalHorario horario, DateTimeOffset agora, int quantidade = SemanasGeradas)
    {
        var data = DataNoFuso(agora, mensal.FusoHorario).AddDays(-1); // o jogo de ontem pode passar da meia-noite
        if (data < mensal.DataInicio)
            data = mensal.DataInicio;
        while (!mensal.TemJogoEm(horario, data))
            data = data.AddDays(1);

        var datas = new List<DateOnly>(quantidade);
        for (; datas.Count < quantidade; data = data.AddDays(7))
            if (mensal.IntervaloEm(horario, data).Fim > agora)
                datas.Add(data);
        return [.. datas];
    }

    /// <summary>
    /// As datas em que o jogo do horário, pela regra (gerado ou não), cruzaria esse intervalo.
    /// Olha do dia anterior (jogo que passa da meia-noite) até o dia em que o intervalo termina.
    /// </summary>
    public static IEnumerable<DateOnly> DatasQueCruzam(Mensal mensal, MensalHorario horario, Intervalo intervalo)
    {
        var ultima = DataNoFuso(intervalo.Fim, mensal.FusoHorario);
        for (var data = DataNoFuso(intervalo.Inicio, mensal.FusoHorario).AddDays(-1); data <= ultima; data = data.AddDays(1))
            if (mensal.TemJogoEm(horario, data) && mensal.IntervaloEm(horario, data).Cruza(intervalo))
                yield return data;
    }
}

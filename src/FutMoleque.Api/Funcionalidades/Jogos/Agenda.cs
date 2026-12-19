using System.Collections.Concurrent;
using System.Globalization;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>Do início até o fim do jogo. Encostar não é cruzar: 08:30 às 10:30 e 10:30 às 11:30 não se cruzam.</summary>
public readonly record struct Intervalo(DateTimeOffset Inicio, DateTimeOffset Fim)
{
    public bool Cruza(Intervalo outro) => Inicio < outro.Fim && outro.Inicio < Fim;
}

/// <summary>Contas de data e horário dos jogos, sem banco: datas do mensal, intervalo no fuso e os próximos jogos.</summary>
public static class Agenda
{
    /// <summary>O mensal mantém sempre os próximos 4 jogos criados.</summary>
    public const int SemanasGeradas = 4;

    private static readonly ConcurrentDictionary<string, TimeZoneInfo> Fusos = new();

    public static TimeZoneInfo FusoHorario(string fuso) => Fusos.GetOrAdd(fuso, TimeZoneInfo.FindSystemTimeZoneById);

    public static TimeOnly Horario(string hhmm) => TimeOnly.ParseExact(hhmm, "HH:mm", CultureInfo.InvariantCulture);

    public static string Texto(TimeOnly horario) => horario.ToString("HH:mm", CultureInfo.InvariantCulture);

    /// <summary>O jogo que começa nessa data e horário do fuso; passando da meia-noite, termina no dia seguinte.</summary>
    public static Intervalo Intervalo(DateOnly data, TimeOnly horario, int duracaoMinutos, TimeZoneInfo fuso)
    {
        var local = data.ToDateTime(horario);
        var inicio = new DateTimeOffset(local, fuso.GetUtcOffset(local));
        return new(inicio, inicio.AddMinutes(duracaoMinutos));
    }

    public static DateOnly DataNoFuso(DateTimeOffset instante, TimeZoneInfo fuso) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instante, fuso).DateTime);

    /// <summary>As datas dos próximos jogos do mensal que ainda não terminaram (o de hoje, se ainda estiver rolando, conta).</summary>
    public static DateOnly[] ProximasDatas(Mensal mensal, DateTimeOffset agora, int quantidade = SemanasGeradas)
    {
        var data = DataNoFuso(agora, mensal.FusoHorario).AddDays(-1); // o jogo de ontem pode passar da meia-noite
        if (data < mensal.DataInicio)
            data = mensal.DataInicio;
        while (!mensal.TemJogoEm(data))
            data = data.AddDays(1);

        var datas = new List<DateOnly>(quantidade);
        for (; datas.Count < quantidade; data = data.AddDays(7))
            if (mensal.IntervaloEm(data).Fim > agora)
                datas.Add(data);
        return [.. datas];
    }

    /// <summary>
    /// As datas em que o jogo do mensal, pela regra (gerado ou não), cruzaria esse intervalo.
    /// Olha do dia anterior (jogo que passa da meia-noite) até o dia em que o intervalo termina.
    /// </summary>
    public static IEnumerable<DateOnly> DatasQueCruzam(Mensal mensal, Intervalo intervalo)
    {
        var ultima = DataNoFuso(intervalo.Fim, mensal.FusoHorario);
        for (var data = DataNoFuso(intervalo.Inicio, mensal.FusoHorario).AddDays(-1); data <= ultima; data = data.AddDays(1))
            if (mensal.TemJogoEm(data) && mensal.IntervaloEm(data).Cruza(intervalo))
                yield return data;
    }
}

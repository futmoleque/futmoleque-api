using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Funcionalidades.Jogos;

namespace FutMoleque.Api.Testes;

/// <summary>Contas de data e horário do mensal, sem banco (horário de Brasília, UTC-3).</summary>
public class AgendaTestes
{
    /// <summary>Mensal de domingo, no horário e duração pedidos.</summary>
    private static Mensal Domingo(string horario = "08:30", int duracao = 120)
    {
        var mensal = new Mensal();
        mensal.Salvar(new MensalRequisicao(
            "Pelada", "Final 614", duracao, 6, Piso.Society, 14, null, null, null,
            [new HorarioRequisicao(null, DiaDaSemana.Domingo, horario)]));
        return mensal;
    }

    private static DateTimeOffset Brasilia(int ano, int mes, int dia, int hora, int minuto = 0) => new(ano, mes, dia, hora, minuto, 0, TimeSpan.FromHours(-3));

    [Fact]
    public void Proximas_datas_sao_4_semanas_a_partir_de_hoje()
    {
        var mensal = Domingo();
        var datas = Agenda.ProximasDatas(mensal, mensal.Horarios[0], Brasilia(2026, 12, 16, 12)); // quarta

        Assert.Equal([new(2026, 12, 20), new(2026, 12, 27), new(2027, 1, 3), new(2027, 1, 10)], datas);
    }

    [Fact]
    public void Jogo_de_hoje_so_conta_antes_do_inicio()
    {
        var mensal = Domingo();

        Assert.Equal(new DateOnly(2026, 12, 20), Agenda.ProximasDatas(mensal, mensal.Horarios[0], Brasilia(2026, 12, 20, 8, 29))[0]);
        Assert.Equal(new DateOnly(2026, 12, 27), Agenda.ProximasDatas(mensal, mensal.Horarios[0], Brasilia(2026, 12, 20, 8, 30))[0]);
    }

    [Theory]
    [InlineData(20, 8, 30, 120, true)] // mesmo horário
    [InlineData(20, 10, 29, 30, true)] // começa um minuto antes do fim
    [InlineData(20, 10, 30, 60, false)] // encostado no fim
    [InlineData(20, 6, 30, 120, false)] // encostado no começo
    [InlineData(27, 9, 0, 45, true)] // semana que vem (ainda não gerada)
    [InlineData(21, 8, 30, 120, false)] // segunda: não é dia do mensal
    public void Datas_que_cruzam_seguem_a_regra_do_mensal(int dia, int hora, int minuto, int duracao, bool cruza)
    {
        var mensal = Domingo();
        var inicio = Brasilia(2026, 12, dia, hora, minuto);

        var datas = Agenda.DatasQueCruzam(mensal, mensal.Horarios[0], new Intervalo(inicio, inicio.AddMinutes(duracao)));

        Assert.Equal(cruza, datas.Any());
    }

    [Fact]
    public void Jogo_que_passa_da_meia_noite_cruza_o_comeco_do_dia_seguinte()
    {
        var mensal = Domingo("23:00", 120); // domingo 23:00 até segunda 01:00

        Assert.Equal([new DateOnly(2026, 12, 20)], Agenda.DatasQueCruzam(mensal, mensal.Horarios[0], new Intervalo(Brasilia(2026, 12, 21, 0, 30), Brasilia(2026, 12, 21, 1, 30))));
        Assert.Empty(Agenda.DatasQueCruzam(mensal, mensal.Horarios[0], new Intervalo(Brasilia(2026, 12, 21, 1), Brasilia(2026, 12, 21, 2))));
    }

    [Fact]
    public void Intervalo_passa_da_meia_noite_e_guarda_o_offset_do_fuso()
    {
        var intervalo = Agenda.Intervalo(new DateOnly(2026, 12, 19), new TimeOnly(23, 30), 90, Fuso.Brasilia);

        Assert.Equal(Brasilia(2026, 12, 19, 23, 30), intervalo.Inicio);
        Assert.Equal(Brasilia(2026, 12, 20, 1), intervalo.Fim);
    }
}

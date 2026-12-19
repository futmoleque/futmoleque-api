using System.Net;
using System.Net.Http.Json;
using FutMoleque.Api.Funcionalidades.Jogos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Testes;

/// <summary>Mensal com vários jogos na semana (Issue #49): horários, validação, geração, conflito e as últimas partidas.</summary>
public class HorariosDoMensalTestes(FabricaDaApi fabrica) : TestesDeJogos(fabrica)
{
    [Fact]
    public async Task Varios_horarios_geram_as_proximas_4_semanas_de_cada()
    {
        var organizador = await NovoJogador();
        var sabado = Proximo(DayOfWeek.Saturday);

        var mensal = await CriarMensal(organizador, CorpoDoMensal(Dados(sabado, duracao: 60), 100m,
            Horario(DayOfWeek.Saturday, "21:00"), Horario(DayOfWeek.Wednesday, "19:00"), Horario(DayOfWeek.Saturday, "20:00")));

        Assert.Equal(
            [(DiaDaSemana.Quarta, "19:00"), (DiaDaSemana.Sabado, "20:00"), (DiaDaSemana.Sabado, "21:00")],
            mensal.Horarios.Select(h => (h.DiaDaSemana, h.HorarioInicio)));
        var jogos = await JogosDoMensal(organizador, mensal.Id);
        Assert.Equal(12, jogos.Length);
        foreach (var horario in new[] { "20:00", "21:00" })
            Assert.Equal(Enumerable.Range(0, 4).Select(s => NoFuso(sabado.AddDays(7 * s), horario)),
                jogos.Where(j => j.Inicio.DayOfWeek == DayOfWeek.Saturday && j.Inicio.ToString("HH:mm") == horario).Select(j => j.Inicio));
        Assert.Equal(4, jogos.Count(j => j.Inicio.DayOfWeek == DayOfWeek.Wednesday));
        Assert.All(jogos.Where(j => j.Inicio.DayOfWeek == DayOfWeek.Wednesday), j => Assert.True(DateOnly.FromDateTime(j.Inicio.DateTime) >= sabado));
    }

    [Fact]
    public async Task Mesmo_dia_repetido_encostado_e_aceito()
    {
        var organizador = await NovoJogador();
        var domingo = Proximo(DayOfWeek.Sunday);

        var mensal = await CriarMensal(organizador, CorpoDoMensal(Dados(domingo, duracao: 120), 100m,
            Horario(DayOfWeek.Sunday, "08:00"), Horario(DayOfWeek.Sunday, "10:00"), Horario(DayOfWeek.Sunday, "12:00")));

        Assert.Equal(3, mensal.Horarios.Length);
        Assert.Equal(12, (await JogosDoMensal(organizador, mensal.Id)).Length);
    }

    [Theory]
    [InlineData(DayOfWeek.Saturday, "20:00", DayOfWeek.Saturday, "20:30", 60)] // mesmo dia
    [InlineData(DayOfWeek.Saturday, "20:00", DayOfWeek.Saturday, "20:00", 60)] // mesmo horário
    [InlineData(DayOfWeek.Saturday, "23:00", DayOfWeek.Sunday, "00:30", 120)] // passa da meia-noite e cruza o domingo
    public async Task Horarios_que_se_cruzam_respondem_400_no_item(DayOfWeek dia1, string hora1, DayOfWeek dia2, string hora2, int duracao)
    {
        var organizador = await NovoJogador();
        var corpo = CorpoDoMensal(Dados(Proximo(DayOfWeek.Saturday), duracao: duracao), 100m, Horario(dia1, hora1), Horario(dia2, hora2));

        var erros = await Erros(await Enviar(HttpMethod.Post, "/mensais", organizador, corpo));

        Assert.Equal(["Dois jogos no mesmo dia não podem se cruzar."], erros["Horarios[1].HorarioInicio"]);
        Assert.DoesNotContain("Horarios[0].HorarioInicio", erros.Keys);
    }

    [Fact]
    public async Task Nenhum_ou_mais_de_7_horarios_e_campo_do_horario_invalido_respondem_400()
    {
        var organizador = await NovoJogador();
        var dados = Dados(Proximo(DayOfWeek.Saturday), duracao: 45);
        var oito = Enumerable.Range(0, 8).Select(i => Horario(DayOfWeek.Monday, $"{8 + i:00}:00")).ToArray();

        Assert.Contains("Horarios", (await Erros(await Enviar(HttpMethod.Post, "/mensais", organizador, CorpoDoMensal(dados, 100m, oito)))).Keys);
        Assert.Contains("Horarios", (await Erros(await Enviar(HttpMethod.Post, "/mensais", organizador, CorpoDoMensal(dados) with { Horarios = [] }))).Keys);

        var invalido = CorpoDoMensal(dados, 100m, new HorarioRequisicao(null, null, "08:31"));
        var erros = await Erros(await Enviar(HttpMethod.Post, "/mensais", organizador, invalido));
        Assert.Contains(erros.Keys, chave => chave.Equals("Horarios[0].DiaDaSemana", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(erros.Keys, chave => chave.Equals("Horarios[0].HorarioInicio", StringComparison.OrdinalIgnoreCase));

        var noPassado = CorpoDoMensal(dados) with { DataInicio = Hoje.AddDays(-1) };
        Assert.Contains("DataInicio", (await Erros(await Enviar(HttpMethod.Post, "/mensais", organizador, noPassado))).Keys);
    }

    [Fact]
    public async Task Ler_varias_vezes_ao_mesmo_tempo_nao_duplica_os_jogos_de_nenhum_horario()
    {
        var organizador = await NovoJogador();
        var mensal = await CriarMensal(organizador, CorpoDoMensal(Dados(Proximo(DayOfWeek.Tuesday), duracao: 60), 100m,
            Horario(DayOfWeek.Tuesday, "19:00"), Horario(DayOfWeek.Tuesday, "20:00"), Horario(DayOfWeek.Thursday, "19:00")));
        await Banco(db => db.Jogos.Where(j => j.MensalId == mensal.Id).ExecuteDeleteAsync(Cancelamento));

        await Task.WhenAll(Enumerable.Range(0, 6).Select(i =>
            Enviar(HttpMethod.Get, i % 3 == 0 ? $"/mensais/{mensal.Id}" : i % 3 == 1 ? "/mensais" : "/jogos/proximos", organizador)));

        var porHorario = await Banco(db => db.Jogos.Where(j => j.MensalId == mensal.Id)
            .GroupBy(j => j.MensalHorarioId).Select(g => g.Count()).ToListAsync(Cancelamento));
        Assert.Equal([4, 4, 4], porHorario);
    }

    [Fact]
    public async Task Avulso_que_cruza_o_segundo_horario_e_recusado_inclusive_em_semana_nao_gerada()
    {
        var organizador = await NovoJogador();
        var domingo = Proximo(DayOfWeek.Sunday);
        var quarta = Proximo(DayOfWeek.Wednesday, semanasDepois: 1);
        var mensal = await CriarMensal(organizador, CorpoDoMensal(Dados(domingo, duracao: 60), 100m,
            Horario(DayOfWeek.Sunday, "08:30"), Horario(DayOfWeek.Wednesday, "20:00")));

        await AssertConflito(await CriarAvulso(organizador, Dados(quarta, "20:30", 60), mensal.Id));
        await AssertConflito(await CriarAvulso(organizador, Dados(quarta.AddDays(7 * 6), "19:30", 60), mensal.Id)); // ainda não gerada
        Assert.Equal(HttpStatusCode.Created, (await CriarAvulso(organizador, Dados(quarta, "21:00", 60), mensal.Id)).StatusCode); // encostado
    }

    [Fact]
    public async Task Tirar_um_horario_apaga_os_jogos_futuros_dele_e_mantem_os_do_outro()
    {
        var organizador = await NovoJogador();
        var sabado = Proximo(DayOfWeek.Saturday);
        var mensal = await CriarMensal(organizador, CorpoDoMensal(Dados(sabado, duracao: 60), 100m,
            Horario(DayOfWeek.Saturday, "20:00"), Horario(DayOfWeek.Saturday, "21:00")));
        var fica = mensal.Horarios.Single(h => h.HorarioInicio == "20:00");
        var antes = (await JogosDoMensal(organizador, mensal.Id)).Where(j => j.Inicio.Hour == 20).Select(j => j.Id).ToList();

        var editado = await Ler<MensalResposta>(HttpMethod.Put, $"/mensais/{mensal.Id}", organizador,
            CorpoDoMensal(Dados(sabado, duracao: 60), 100m, Horario(DayOfWeek.Saturday, "20:00", fica.Id)));

        Assert.Equal(fica.Id, Assert.Single(editado.Horarios).Id);
        Assert.Equal(antes, (await JogosDoMensal(organizador, mensal.Id)).Select(j => j.Id));
        Assert.Equal(4, await Banco(db => db.Jogos.CountAsync(j => j.MensalId == mensal.Id, Cancelamento)));
    }

    [Fact]
    public async Task Sem_id_o_horario_igual_e_mantido_e_o_novo_e_gerado()
    {
        var organizador = await NovoJogador();
        var sabado = Proximo(DayOfWeek.Saturday);
        var mensal = await CriarMensal(organizador, CorpoDoMensal(Dados(sabado, duracao: 60)));

        var editado = await Ler<MensalResposta>(HttpMethod.Put, $"/mensais/{mensal.Id}", organizador,
            CorpoDoMensal(Dados(sabado, duracao: 60), 100m, Horario(DayOfWeek.Saturday, "08:30"), Horario(DayOfWeek.Monday, "19:00")));

        Assert.Contains(editado.Horarios, h => h.Id == mensal.Horarios[0].Id);
        Assert.Equal(2, editado.Horarios.Length);
        Assert.Equal(8, (await JogosDoMensal(organizador, mensal.Id)).Length);
    }

    [Fact]
    public async Task Pagina_do_mensal_traz_as_5_ultimas_partidas_sem_as_canceladas()
    {
        var organizador = await NovoJogador();
        var sabado = Proximo(DayOfWeek.Saturday);
        var mensal = await CriarMensal(organizador, CorpoDoMensal(Dados(sabado, duracao: 60), 100m,
            Horario(DayOfWeek.Saturday, "20:00"), Horario(DayOfWeek.Saturday, "21:00")));
        var cancelado = (await JogosDoMensal(organizador, mensal.Id))[0].Id;
        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(HttpMethod.Post, $"/jogos/{cancelado}/cancelar", organizador)).StatusCode);
        await Banco(db => db.Jogos.Where(j => j.MensalId == mensal.Id).ExecuteUpdateAsync(j => j
            .SetProperty(x => x.Inicio, x => x.Inicio.AddDays(-35))
            .SetProperty(x => x.Fim, x => x.Fim.AddDays(-35))
            .SetProperty(x => x.Ocorrencia, x => x.Ocorrencia!.Value.AddDays(-35)), Cancelamento)); // as 8 viram passado

        var lido = await Ler<MensalResposta>(HttpMethod.Get, $"/mensais/{mensal.Id}", organizador);

        Assert.Equal(5, lido.UltimosJogos.Length);
        Assert.DoesNotContain(lido.UltimosJogos, j => j.Id == cancelado);
        Assert.Equal(lido.UltimosJogos.OrderByDescending(j => j.Inicio).Select(j => j.Id), lido.UltimosJogos.Select(j => j.Id));
        Assert.All(lido.UltimosJogos, j => Assert.True(j.Fim < DateTimeOffset.UtcNow));
        Assert.True(lido.ProximoJogo!.Inicio > DateTimeOffset.UtcNow); // a leitura gerou as próximas semanas
    }

    [Fact]
    public async Task Dias_da_semana_vem_de_domingo_a_sabado()
    {
        var jogador = await NovoJogador();

        var dias = await Ler<DiaDaSemanaResposta[]>(HttpMethod.Get, "/dias-da-semana", jogador);

        Assert.Equal(Enum.GetValues<DiaDaSemana>(), dias.Select(d => d.DiaDaSemana));
        Assert.Equal(("Domingo", "Sábado"), (dias[0].Nome, dias[6].Nome));
    }

    private Task<HttpResponseMessage> CriarAvulso(JogadorDeTeste organizador, DadosDoJogo dados, Guid? mensalId) =>
        Enviar(HttpMethod.Post, "/jogos", organizador, new AvulsoRequisicao(mensalId, dados));

    private static async Task AssertConflito(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        var problema = await resposta.Content.ReadFromJsonAsync<ProblemDetails>(Cancelamento);
        Assert.Equal("Já existe um jogo deste mensal nesse dia e horário.", problema!.Detail);
    }

    private static async Task<IDictionary<string, string[]>> Erros(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<ValidationProblemDetails>(Cancelamento))!.Errors;
    }
}

using System.Net;
using FutMoleque.Api.Funcionalidades.Jogos;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Testes;

/// <summary>Mensal (Issue #42): criar, listar, ver, editar e a geração das próximas 4 semanas.</summary>
public class MensaisTestes(FabricaDaApi fabrica) : TestesDeJogos(fabrica)
{
    [Fact]
    public async Task Criar_mensal_gera_os_proximos_4_jogos_semanais()
    {
        var organizador = await NovoJogador();
        var domingo = Proximo(DayOfWeek.Sunday);

        var mensal = await CriarMensal(organizador, Dados(domingo));

        Assert.Equal(DiaDaSemana.Domingo, mensal.DiaDaSemana);
        Assert.Equal(PapelNoMensal.Organizador, mensal.MeuPapel);
        Assert.Equal(organizador.Nome, mensal.Organizador);
        Assert.Equal(1, mensal.Mensalistas);
        Assert.Matches("^[A-Z]{3}-[A-Z2-9]{4}$", mensal.CodigoConvite!);
        Assert.Equal(100m, mensal.PrecoMensal);
        Assert.Equal(domingo, mensal.Jogo.Data);
        Assert.Equal(4, mensal.ProximosJogos.Length);
        for (var semana = 0; semana < 4; semana++)
        {
            var jogo = mensal.ProximosJogos[semana];
            Assert.Equal(NoFuso(domingo.AddDays(7 * semana), "08:30"), jogo.Inicio);
            Assert.Equal(TimeSpan.FromHours(2), jogo.Fim - jogo.Inicio);
            Assert.Equal(TimeSpan.FromHours(-3), jogo.Inicio.Offset);
            Assert.Equal(TipoDeJogo.Mensal, jogo.Tipo);
            Assert.Equal(SituacaoDoJogo.Agendado, jogo.Situacao);
            Assert.Equal(RespostaDePresenca.Pendente, jogo.MinhaPresenca!.Resposta);
            Assert.Equal("Pelada de domingo", jogo.NomeDoMensal);
        }
    }

    [Fact]
    public async Task Ler_varias_vezes_ao_mesmo_tempo_nao_duplica_os_jogos()
    {
        var organizador = await NovoJogador();
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Wednesday), "20:00", 90));
        await Banco(db => db.Jogos.Where(j => j.MensalId == mensal.Id).ExecuteDeleteAsync(Cancelamento));

        await Task.WhenAll(Enumerable.Range(0, 6).Select(i =>
            Enviar(HttpMethod.Get, i % 2 == 0 ? $"/mensais/{mensal.Id}" : "/mensais", organizador)));

        var jogos = await Banco(db => db.Jogos.CountAsync(j => j.MensalId == mensal.Id, Cancelamento));
        Assert.Equal(4, jogos);
    }

    [Fact]
    public async Task Mensal_que_comeca_daqui_a_semanas_gera_a_partir_do_primeiro_jogo()
    {
        var organizador = await NovoJogador();
        var primeiro = Proximo(DayOfWeek.Friday, semanasDepois: 6);

        var mensal = await CriarMensal(organizador, Dados(primeiro));

        Assert.Equal(primeiro, DateOnly.FromDateTime(mensal.ProximosJogos[0].Inicio.DateTime));
        Assert.Equal(4, mensal.ProximosJogos.Length);
    }

    [Fact]
    public async Task Listar_traz_so_os_meus_mensais_com_o_proximo_jogo()
    {
        var eu = await NovoJogador();
        var outro = await NovoJogador();
        var sabado = Proximo(DayOfWeek.Saturday);
        var meu = await CriarMensal(eu, Dados(sabado, nome: "Pelada do sábado"));
        await CriarMensal(outro, Dados(sabado, nome: "Pelada dos outros"));

        var mensais = await Ler<MensalResumo[]>(HttpMethod.Get, "/mensais", eu);

        var resumo = Assert.Single(mensais);
        Assert.Equal(meu.Id, resumo.Id);
        Assert.Equal(DiaDaSemana.Sabado, resumo.DiaDaSemana);
        Assert.Equal("08:30", resumo.HorarioInicio);
        Assert.Equal(PapelNoMensal.Organizador, resumo.MeuPapel);
        Assert.Equal(NoFuso(sabado, "08:30"), resumo.ProximoJogo!.Inicio);
    }

    [Fact]
    public async Task Editar_muda_os_jogos_futuros_agendados()
    {
        var organizador = await NovoJogador();
        var domingo = Proximo(DayOfWeek.Sunday);
        var mensal = await CriarMensal(organizador, Dados(domingo));

        var editado = await Ler<MensalResposta>(HttpMethod.Put, $"/mensais/{mensal.Id}", organizador,
            new MensalRequisicao(Dados(domingo, "09:00", 90, vagas: 20, nome: "Pelada nova"), 120m));

        Assert.Equal("Pelada nova", editado.Jogo.Nome);
        Assert.Equal(120m, editado.PrecoMensal);
        Assert.Equal(mensal.ProximosJogos.Select(j => j.Id), editado.ProximosJogos.Select(j => j.Id));
        Assert.All(editado.ProximosJogos, jogo =>
        {
            Assert.Equal("Pelada nova", jogo.Nome);
            Assert.Equal(20, jogo.Vagas);
            Assert.Equal(new TimeOnly(9, 0), TimeOnly.FromDateTime(jogo.Inicio.DateTime));
            Assert.Equal(TimeSpan.FromMinutes(90), jogo.Fim - jogo.Inicio);
        });
    }

    [Fact]
    public async Task Mudar_o_dia_troca_os_jogos_da_semana_sem_duplicar()
    {
        var organizador = await NovoJogador();
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Sunday)));
        var sabado = Proximo(DayOfWeek.Saturday, semanasDepois: 1);

        var editado = await Ler<MensalResposta>(HttpMethod.Put, $"/mensais/{mensal.Id}", organizador,
            new MensalRequisicao(Dados(sabado), null));

        Assert.Equal(DiaDaSemana.Sabado, editado.DiaDaSemana);
        Assert.Equal(sabado, editado.Jogo.Data);
        Assert.Equal(Enumerable.Range(0, 4).Select(s => NoFuso(sabado.AddDays(7 * s), "08:30")), editado.ProximosJogos.Select(j => j.Inicio));
        Assert.Equal(4, await Banco(db => db.Jogos.CountAsync(j => j.MensalId == mensal.Id, Cancelamento)));
    }

    [Fact]
    public async Task Jogo_cancelado_nao_volta_na_geracao_nem_ao_editar()
    {
        var organizador = await NovoJogador();
        var domingo = Proximo(DayOfWeek.Sunday);
        var mensal = await CriarMensal(organizador, Dados(domingo));
        var segundo = mensal.ProximosJogos[1].Id;
        await Banco(async db =>
        {
            await db.Jogos.Where(j => j.Id == segundo)
                .ExecuteUpdateAsync(j => j.SetProperty(x => x.Situacao, SituacaoDoJogo.Cancelado), Cancelamento);
        });

        await Enviar(HttpMethod.Put, $"/mensais/{mensal.Id}", organizador, new MensalRequisicao(Dados(domingo, "10:00"), null));
        var lido = await Ler<MensalResposta>(HttpMethod.Get, $"/mensais/{mensal.Id}", organizador);

        Assert.Equal(4, lido.ProximosJogos.Length);
        Assert.Equal(SituacaoDoJogo.Cancelado, lido.ProximosJogos[1].Situacao);
        Assert.Equal(new TimeOnly(8, 30), TimeOnly.FromDateTime(lido.ProximosJogos[1].Inicio.DateTime));
        Assert.Equal(new TimeOnly(10, 0), TimeOnly.FromDateTime(lido.ProximosJogos[2].Inicio.DateTime));
        Assert.Equal(4, await Banco(db => db.Jogos.CountAsync(j => j.MensalId == mensal.Id, Cancelamento)));
    }

    [Fact]
    public async Task Quem_nao_e_do_mensal_recebe_404_e_mensalista_nao_edita()
    {
        var organizador = await NovoJogador();
        var mensalista = await NovoJogador();
        var estranho = await NovoJogador();
        var domingo = Proximo(DayOfWeek.Sunday);
        var mensal = await CriarMensal(organizador, Dados(domingo));
        await EntrarNoMensal(mensal.Id, mensalista);
        var corpo = new MensalRequisicao(Dados(domingo), null);

        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Get, $"/mensais/{mensal.Id}", estranho)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Put, $"/mensais/{mensal.Id}", estranho, corpo)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Enviar(HttpMethod.Get, $"/mensais/{mensal.Id}/membros", estranho)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Enviar(HttpMethod.Put, $"/mensais/{mensal.Id}", mensalista, corpo)).StatusCode);

        var visto = await Ler<MensalResposta>(HttpMethod.Get, $"/mensais/{mensal.Id}", mensalista);
        Assert.Equal(PapelNoMensal.Mensalista, visto.MeuPapel);
        Assert.Null(visto.CodigoConvite);
        Assert.Equal(2, visto.Mensalistas);
    }

    [Fact]
    public async Task Membros_vem_com_o_organizador_primeiro()
    {
        var organizador = await NovoJogador();
        var mensalista = await NovoJogador();
        var mensal = await CriarMensal(organizador, Dados(Proximo(DayOfWeek.Tuesday)));
        await EntrarNoMensal(mensal.Id, mensalista);

        var membros = await Ler<MembroDoMensal[]>(HttpMethod.Get, $"/mensais/{mensal.Id}/membros", mensalista);

        Assert.Equal([organizador.Id, mensalista.Id], membros.Select(m => m.Id));
        Assert.Equal([PapelNoMensal.Organizador, PapelNoMensal.Mensalista], membros.Select(m => m.Papel));
        Assert.Equal(organizador.Nome, membros[0].Nome);
    }
}

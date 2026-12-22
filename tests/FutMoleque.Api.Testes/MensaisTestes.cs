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
        var domingo = PrimeiroDoMensal(DayOfWeek.Sunday);

        var mensal = await CriarMensal(organizador, Dados(domingo));

        var horario = Assert.Single(mensal.Horarios);
        Assert.Equal((DiaDaSemana.Domingo, "08:30"), (horario.DiaDaSemana, horario.HorarioInicio));
        Assert.Equal(PapelNoMensal.Organizador, mensal.MeuPapel);
        Assert.Equal(organizador.Nome, mensal.Organizador);
        Assert.Equal(1, mensal.Mensalistas);
        Assert.Matches("^[A-Z]{3}-[A-Z2-9]{4}$", mensal.CodigoConvite!);
        Assert.Equal(100m, mensal.PrecoMensal);
        Assert.Equal(NoFuso(domingo, "08:30"), mensal.ProximoJogo!.Inicio);
        Assert.Empty(mensal.UltimosJogos);

        var jogos = await JogosDoMensal(organizador, mensal.Id);
        Assert.Equal(4, jogos.Length);
        for (var semana = 0; semana < 4; semana++)
        {
            var jogo = jogos[semana];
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
    public async Task Vagas_mudadas_num_jogo_ficam_quando_o_mensal_e_editado()
    {
        var organizador = await NovoJogador();
        var domingo = PrimeiroDoMensal(DayOfWeek.Sunday);
        var mensal = await CriarMensal(organizador, Dados(domingo, vagas: 14));
        var primeiro = (await JogosDoMensal(organizador, mensal.Id))[0].Id;
        await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{primeiro}", organizador, new JogoRequisicao(Dados(domingo, vagas: 18)));

        foreach (var vagas in new[] { 18, 20 }) // o mensal passa pelo mesmo número do jogo: ele segue próprio
            await Ler<MensalResposta>(HttpMethod.Put, $"/mensais/{mensal.Id}", organizador, CorpoDoMensal(Dados(domingo, vagas: vagas, nome: "Pelada nova")));

        var jogos = await JogosDoMensal(organizador, mensal.Id);
        Assert.Equal([18, 20, 20, 20], jogos.Select(j => j.Vagas));
        Assert.All(jogos, j => Assert.Equal("Pelada nova", j.Nome));
    }

    [Fact]
    public async Task Listar_traz_so_os_meus_mensais_com_o_proximo_jogo()
    {
        var eu = await NovoJogador();
        var outro = await NovoJogador();
        var sabado = PrimeiroDoMensal(DayOfWeek.Saturday);
        var meu = await CriarMensal(eu, Dados(sabado, nome: "Pelada do sábado"));
        await CriarMensal(outro, Dados(sabado, nome: "Pelada dos outros"));

        var mensais = await Ler<MensalResumo[]>(HttpMethod.Get, "/mensais", eu);

        var resumo = Assert.Single(mensais);
        Assert.Equal(meu.Id, resumo.Id);
        var horario = Assert.Single(resumo.Horarios);
        Assert.Equal((DiaDaSemana.Sabado, "08:30"), (horario.DiaDaSemana, horario.HorarioInicio));
        Assert.Equal(PapelNoMensal.Organizador, resumo.MeuPapel);
        Assert.Equal(NoFuso(sabado, "08:30"), resumo.ProximoJogo!.Inicio);
    }

    [Fact]
    public async Task Editar_o_horario_pelo_id_muda_os_jogos_futuros_e_mantem_os_mesmos()
    {
        var organizador = await NovoJogador();
        var domingo = Proximo(DayOfWeek.Sunday);
        var mensal = await CriarMensal(organizador, Dados(domingo));
        var antes = await JogosDoMensal(organizador, mensal.Id);

        var editado = await Ler<MensalResposta>(HttpMethod.Put, $"/mensais/{mensal.Id}", organizador,
            CorpoDoMensal(Dados(domingo, "09:00", 90, vagas: 20, nome: "Pelada nova"), 120m, Horario(DayOfWeek.Sunday, "09:00", mensal.Horarios[0].Id)));

        Assert.Equal("Pelada nova", editado.Nome);
        Assert.Equal(120m, editado.PrecoMensal);
        Assert.Equal(mensal.Horarios[0].Id, Assert.Single(editado.Horarios).Id);
        var depois = await JogosDoMensal(organizador, mensal.Id);
        Assert.Equal(antes.Select(j => j.Id), depois.Select(j => j.Id));
        Assert.All(depois, jogo =>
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
        var sabado = PrimeiroDoMensal(DayOfWeek.Saturday);

        var editado = await Ler<MensalResposta>(HttpMethod.Put, $"/mensais/{mensal.Id}", organizador, CorpoDoMensal(Dados(sabado), null));

        Assert.Equal(DiaDaSemana.Sabado, Assert.Single(editado.Horarios).DiaDaSemana);
        var jogos = await JogosDoMensal(organizador, mensal.Id);
        Assert.Equal(Enumerable.Range(0, 4).Select(s => NoFuso(sabado.AddDays(7 * s), "08:30")), jogos.Select(j => j.Inicio));
        Assert.Equal(4, await Banco(db => db.Jogos.CountAsync(j => j.MensalId == mensal.Id, Cancelamento)));
    }

    [Fact]
    public async Task Jogo_cancelado_nao_volta_na_geracao_nem_ao_editar()
    {
        var organizador = await NovoJogador();
        var domingo = Proximo(DayOfWeek.Sunday);
        var mensal = await CriarMensal(organizador, Dados(domingo));
        var segundo = (await JogosDoMensal(organizador, mensal.Id))[1].Id;
        await Banco(async db =>
        {
            await db.Jogos.Where(j => j.Id == segundo)
                .ExecuteUpdateAsync(j => j.SetProperty(x => x.Situacao, SituacaoDoJogo.Cancelado), Cancelamento);
        });

        await Enviar(HttpMethod.Put, $"/mensais/{mensal.Id}", organizador,
            CorpoDoMensal(Dados(domingo, "10:00"), null, Horario(DayOfWeek.Sunday, "10:00", mensal.Horarios[0].Id)));
        await Ler<MensalResposta>(HttpMethod.Get, $"/mensais/{mensal.Id}", organizador);

        var jogos = await Banco(db => db.Jogos.Where(j => j.MensalId == mensal.Id).OrderBy(j => j.Ocorrencia).ToListAsync(Cancelamento));
        Assert.Equal(4, jogos.Count);
        Assert.Equal(SituacaoDoJogo.Cancelado, jogos[1].Situacao);
        Assert.Equal(new TimeOnly(8, 30), TimeOnly.FromDateTime(jogos[1].InicioNoFuso.DateTime));
        Assert.Equal(new TimeOnly(10, 0), TimeOnly.FromDateTime(jogos[2].InicioNoFuso.DateTime));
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
        var corpo = CorpoDoMensal(Dados(domingo), null);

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

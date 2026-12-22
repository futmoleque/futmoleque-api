using System.Net;
using FutMoleque.Api.Funcionalidades.Jogos;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FutMoleque.Api.Testes;

/// <summary>Relógio que o teste acerta à mão.</summary>
public class RelogioFalso : TimeProvider
{
    public DateTimeOffset Agora { get; set; } = DateTimeOffset.UtcNow;

    public override DateTimeOffset GetUtcNow() => Agora.ToUniversalTime();
}

/// <summary>A API dos testes com o relógio falso no lugar do TimeProvider do sistema.</summary>
public class FabricaComRelogio : FabricaDaApi
{
    public RelogioFalso Relogio { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Relogio));
            // O JwtBearer confere a validade do token pelo relógio do sistema: aqui, pelo relógio falso.
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, opcoes =>
                opcoes.TokenValidationParameters.LifetimeValidator = (antes, expira, _, _) =>
                    (antes is null || antes <= Relogio.Agora.UtcDateTime) && (expira is null || expira > Relogio.Agora.UtcDateTime));
        });
    }
}

/// <summary>Início e fim automáticos (Issue #50): a situação sai do relógio, sem tarefa agendada.</summary>
public class SituacaoDoJogoTestes(FabricaComRelogio fabrica) : TestesDeJogos(fabrica), IClassFixture<FabricaComRelogio>
{
    private readonly RelogioFalso relogio = fabrica.Relogio;

    [Fact]
    public async Task Avulso_fica_agendado_ate_o_inicio_em_andamento_ate_o_fim_e_depois_finalizado()
    {
        relogio.Agora = DateTimeOffset.UtcNow;
        var organizador = await NovoJogador();
        var convidado = await NovoJogador();
        var jogo = await Ler<JogoResposta>(HttpMethod.Post, "/jogos", organizador,
            new AvulsoRequisicao(null, Dados(Proximo(DayOfWeek.Friday), "21:00", 60)), HttpStatusCode.Created);
        await Banco(async db =>
        {
            db.Add(new JogadorDoJogo { JogoId = jogo.Id, UsuarioId = convidado.Id, Origem = OrigemNoJogo.Convidado, ConvidadoEm = relogio.Agora });
            await db.SaveChangesAsync(Cancelamento);
        });

        organizador = await Andar(jogo.Inicio.AddMinutes(-1), organizador);
        convidado = await TokenNovo(convidado);
        Assert.Equal(SituacaoDoJogo.Agendado, (await Ler<JogoResposta>(HttpMethod.Get, $"/jogos/{jogo.Id}", organizador)).Situacao);
        await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/presenca", convidado, new PresencaRequisicao(RespostaDePresenca.Vou));

        organizador = await Andar(jogo.Inicio, organizador);
        convidado = await TokenNovo(convidado);
        Assert.Equal(SituacaoDoJogo.EmAndamento, (await Ler<JogoResposta>(HttpMethod.Get, $"/jogos/{jogo.Id}", organizador)).Situacao);
        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Put, $"/jogos/{jogo.Id}/presenca", convidado, new PresencaRequisicao(RespostaDePresenca.NaoVou))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Put, $"/jogos/{jogo.Id}", organizador, new JogoRequisicao(Dados(Proximo(DayOfWeek.Friday))))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Enviar(HttpMethod.Post, $"/jogos/{jogo.Id}/cancelar", organizador)).StatusCode);
        var proximos = await Ler<JogoResumo[]>(HttpMethod.Get, "/jogos/proximos", organizador);
        Assert.Equal(SituacaoDoJogo.EmAndamento, proximos.Single(j => j.Id == jogo.Id).Situacao);
        await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/jogadores/{convidado.Id}/presenca", organizador, new PresencaRequisicao(RespostaDePresenca.NaoVou));

        organizador = await Andar(jogo.Fim, organizador);
        Assert.Equal(SituacaoDoJogo.Finalizado, (await Ler<JogoResposta>(HttpMethod.Get, $"/jogos/{jogo.Id}", organizador)).Situacao);
        Assert.DoesNotContain(await Ler<JogoResumo[]>(HttpMethod.Get, "/jogos/proximos", organizador), j => j.Id == jogo.Id);
    }

    [Fact]
    public async Task Jogo_do_mensal_rolando_e_o_proximo_e_depois_do_fim_vai_para_as_ultimas_partidas()
    {
        relogio.Agora = DateTimeOffset.UtcNow;
        var organizador = await NovoJogador();
        var domingo = PrimeiroDoMensal(DayOfWeek.Sunday);
        var mensal = await CriarMensal(organizador, Dados(domingo)); // 08:30 às 10:30
        var primeiro = NoFuso(domingo, "08:30");

        organizador = await Andar(primeiro.AddMinutes(30), organizador);
        var rolando = await Ler<MensalResposta>(HttpMethod.Get, $"/mensais/{mensal.Id}", organizador);
        Assert.Equal((primeiro, SituacaoDoJogo.EmAndamento), (rolando.ProximoJogo!.Inicio, rolando.ProximoJogo.Situacao));
        Assert.Empty(rolando.UltimosJogos);
        Assert.Equal(SituacaoDoJogo.EmAndamento, (await Ler<MensalResumo[]>(HttpMethod.Get, "/mensais", organizador)).Single().ProximoJogo!.Situacao);

        organizador = await Andar(primeiro.AddHours(2), organizador);
        var depois = await Ler<MensalResposta>(HttpMethod.Get, $"/mensais/{mensal.Id}", organizador);
        Assert.Equal((NoFuso(domingo.AddDays(7), "08:30"), SituacaoDoJogo.Agendado), (depois.ProximoJogo!.Inicio, depois.ProximoJogo.Situacao));
        var ultimo = Assert.Single(depois.UltimosJogos);
        Assert.Equal((primeiro, SituacaoDoJogo.Finalizado), (ultimo.Inicio, ultimo.Situacao));
        Assert.Equal(4, (await JogosDoMensal(organizador, mensal.Id)).Length); // a leitura gerou a 5ª semana
    }

    [Fact]
    public async Task Cancelado_continua_cancelado_depois_do_horario()
    {
        relogio.Agora = DateTimeOffset.UtcNow;
        var organizador = await NovoJogador();
        var jogo = await Ler<JogoResposta>(HttpMethod.Post, "/jogos", organizador,
            new AvulsoRequisicao(null, Dados(Proximo(DayOfWeek.Thursday), "19:00", 60)), HttpStatusCode.Created);
        Assert.Equal(HttpStatusCode.NoContent, (await Enviar(HttpMethod.Post, $"/jogos/{jogo.Id}/cancelar", organizador)).StatusCode);

        foreach (var instante in new[] { jogo.Inicio.AddMinutes(10), jogo.Fim.AddDays(1) })
        {
            organizador = await Andar(instante, organizador);
            Assert.Equal(SituacaoDoJogo.Cancelado, (await Ler<JogoResposta>(HttpMethod.Get, $"/jogos/{jogo.Id}", organizador)).Situacao);
        }
    }

    [Fact]
    public async Task Mensal_criado_no_meio_do_horario_nao_gera_o_de_hoje_nem_bloqueia_o_avulso()
    {
        var domingo = Proximo(DayOfWeek.Sunday);
        relogio.Agora = NoFuso(domingo, "09:00");
        var organizador = await NovoJogador();
        var mensal = await CriarMensal(organizador, Dados(domingo)); // 08:30 às 10:30
        Assert.Equal(NoFuso(domingo.AddDays(7), "08:30"), mensal.ProximoJogo!.Inicio);

        Assert.Equal(HttpStatusCode.Created, (await Avulso(domingo)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Avulso(domingo.AddDays(7))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Avulso(domingo.AddDays(7 * 8))).StatusCode); // ainda não gerado

        Task<HttpResponseMessage> Avulso(DateOnly data) =>
            Enviar(HttpMethod.Post, "/jogos", organizador, new AvulsoRequisicao(mensal.Id, Dados(data, "10:00", 60)));
    }

    [Fact]
    public async Task Editar_o_mensal_nao_leva_para_o_passado_o_jogo_de_hoje_nem_o_remarcado()
    {
        var domingo = Proximo(DayOfWeek.Sunday);
        relogio.Agora = NoFuso(domingo, "07:45");
        var organizador = await NovoJogador();
        var mensal = await CriarMensal(organizador, Dados(domingo));
        var primeiro = (await JogosDoMensal(organizador, mensal.Id))[0].Id;

        // Às 07:45, o horário novo (07:00) já passou hoje.
        await Editar("07:00");
        var jogos = await JogosDoMensal(organizador, mensal.Id);
        Assert.Equal((primeiro, NoFuso(domingo, "08:30")), (jogos[0].Id, jogos[0].Inicio));
        Assert.Equal(NoFuso(domingo.AddDays(7), "07:00"), jogos[1].Inicio);

        // Remarcado para terça; na segunda, a data da regra (domingo) já passou.
        await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{primeiro}", organizador, new JogoRequisicao(Dados(domingo.AddDays(2))));
        organizador = await Andar(NoFuso(domingo.AddDays(1), "12:00"), organizador);
        await Editar("07:30");
        jogos = await JogosDoMensal(organizador, mensal.Id);
        Assert.Equal((primeiro, NoFuso(domingo.AddDays(2), "08:30"), SituacaoDoJogo.Agendado), (jogos[0].Id, jogos[0].Inicio, jogos[0].Situacao));
        Assert.Equal(NoFuso(domingo.AddDays(7), "07:30"), jogos[1].Inicio);

        Task Editar(string horario) => Ler<MensalResposta>(HttpMethod.Put, $"/mensais/{mensal.Id}", organizador,
            CorpoDoMensal(Dados(domingo), 100m, Horario(DayOfWeek.Sunday, horario, mensal.Horarios[0].Id)));
    }

    /// <summary>Acerta o relógio e devolve o jogador com um token emitido nessa hora (o JWT vale 1 hora).</summary>
    private async Task<JogadorDeTeste> Andar(DateTimeOffset instante, JogadorDeTeste jogador)
    {
        relogio.Agora = instante;
        return await TokenNovo(jogador);
    }
}

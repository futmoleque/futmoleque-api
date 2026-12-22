using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Funcionalidades.Jogos;
using FutMoleque.Api.Infra.Banco;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FutMoleque.Api.Testes;

/// <summary>Jogador de teste: já confirmado, com o token do JWT.</summary>
public record JogadorDeTeste(Guid Id, string Nome, string Token);

/// <summary>Base dos testes de mensais, jogos e convites: cria jogadores direto no banco e chama a API com o token.</summary>
public abstract class TestesDeJogos(FabricaDaApi fabrica) : IClassFixture<FabricaDaApi>
{
    protected readonly FabricaDaApi Fabrica = fabrica;
    private readonly HttpClient cliente = fabrica.CreateClient();
    protected static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    protected static readonly TimeZoneInfo Brasilia = Fuso.Brasilia;

    protected static DateOnly Hoje => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Brasilia).DateTime);

    /// <summary>O próximo dia da semana a partir de amanhã, mais algumas semanas.</summary>
    protected static DateOnly Proximo(DayOfWeek dia, int semanasDepois = 0)
    {
        var data = Hoje.AddDays(1);
        while (data.DayOfWeek != dia)
            data = data.AddDays(1);
        return data.AddDays(7 * semanasDepois);
    }

    /// <summary>A data do primeiro jogo de um mensal criado agora: hoje também conta, se o horário ainda não passou.</summary>
    protected static DateOnly PrimeiroDoMensal(DayOfWeek dia, string horario = "08:30") =>
        Hoje.DayOfWeek == dia && NoFuso(Hoje, horario) > DateTimeOffset.UtcNow ? Hoje : Proximo(dia);

    protected static DadosDoJogo Dados(DateOnly data, string horario = "08:30", int duracao = 120, int vagas = 14, string nome = "Pelada de domingo") =>
        new(nome, "Final 614", data, horario, duracao, 6, Piso.Society, vagas, 25m, Intensidade.Moderado);

    /// <summary>Um horário do mensal (dia da semana e início).</summary>
    protected static HorarioRequisicao Horario(DayOfWeek dia, string horario, Guid? id = null) => new(id, (DiaDaSemana)(int)dia, horario);

    /// <summary>Corpo do mensal com os campos dos dados; sem horários, um só: o dia da semana da data, no horário dos dados.</summary>
    protected static MensalRequisicao CorpoDoMensal(DadosDoJogo dados, decimal? precoMensal = 100m, params HorarioRequisicao[] horarios) =>
        new(dados.Nome, dados.Local, dados.DuracaoMinutos, dados.JogadoresPorLado, dados.Piso, dados.Vagas, dados.PrecoAvulso,
            precoMensal, dados.Intensidade, horarios.Length > 0 ? horarios : [Horario(dados.Data!.Value.DayOfWeek, dados.HorarioInicio)]);

    protected async Task<JogadorDeTeste> NovoJogador()
    {
        using var escopo = Fabrica.Services.CreateScope();
        var email = $"jogador-{Guid.NewGuid():N}@teste.com";
        var apelido = $"Craque_{Guid.NewGuid():N}"[..14];
        var usuario = new Usuario { UserName = email, Email = email, EmailConfirmed = true, Nome = "Jogador de Teste", Apelido = apelido, PosicaoPrincipal = Posicao.MEI };
        var criado = await escopo.ServiceProvider.GetRequiredService<UserManager<Usuario>>().CreateAsync(usuario);
        Assert.True(criado.Succeeded);
        var token = escopo.ServiceProvider.GetRequiredService<EmissorDeJwt>().Emitir(usuario).Token;
        return new JogadorDeTeste(usuario.Id, apelido, token);
    }

    /// <summary>Jogador com os 4 passos do cadastro: o único que a busca acha e que um admin pode adicionar.</summary>
    protected async Task<JogadorDeTeste> NovoJogadorCompleto(string nome = "Jogador Completo", string? apelido = null)
    {
        using var escopo = Fabrica.Services.CreateScope();
        var cidade = await escopo.ServiceProvider.GetRequiredService<FutMolequeDb>().Cidades.FirstAsync(Cancelamento);
        var email = $"jogador-{Guid.NewGuid():N}@teste.com";
        apelido ??= $"Craque_{Guid.NewGuid():N}"[..14];
        var usuario = new Usuario { UserName = email, Email = email, EmailConfirmed = true, PeDominante = PeDominante.Direito };
        usuario.Salvar(new DadosPessoais(nome, apelido, new DateOnly(1995, 5, 20), "11987654321", "SP", cidade.Id), cidade);
        usuario.Salvar(new Posicoes(Posicao.ZAG, null));
        usuario.Salvar(new Atributos(3, 2, 2, 2, 2, 2, 2));
        var criado = await escopo.ServiceProvider.GetRequiredService<UserManager<Usuario>>().CreateAsync(usuario);
        Assert.True(criado.Succeeded);
        var token = escopo.ServiceProvider.GetRequiredService<EmissorDeJwt>().Emitir(usuario).Token;
        return new JogadorDeTeste(usuario.Id, apelido, token);
    }

    /// <summary>Um token emitido agora (pelo relógio da API, que pode ser o falso).</summary>
    protected async Task<JogadorDeTeste> TokenNovo(JogadorDeTeste jogador)
    {
        using var escopo = Fabrica.Services.CreateScope();
        var usuario = await escopo.ServiceProvider.GetRequiredService<UserManager<Usuario>>().FindByIdAsync(jogador.Id.ToString());
        return jogador with { Token = escopo.ServiceProvider.GetRequiredService<EmissorDeJwt>().Emitir(usuario!).Token };
    }

    protected Task<HttpResponseMessage> Enviar(HttpMethod metodo, string rota, JogadorDeTeste jogador, object? corpo = null)
    {
        var requisicao = new HttpRequestMessage(metodo, rota) { Content = corpo is null ? null : JsonContent.Create(corpo, corpo.GetType()) };
        requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jogador.Token);
        return cliente.SendAsync(requisicao, Cancelamento);
    }

    protected async Task<T> Ler<T>(HttpResponseMessage resposta, HttpStatusCode esperado = HttpStatusCode.OK)
    {
        Assert.Equal(esperado, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<T>(Cancelamento))!;
    }

    protected async Task<T> Ler<T>(HttpMethod metodo, string rota, JogadorDeTeste jogador, object? corpo = null, HttpStatusCode esperado = HttpStatusCode.OK) =>
        await Ler<T>(await Enviar(metodo, rota, jogador, corpo), esperado);

    protected Task<MensalResposta> CriarMensal(JogadorDeTeste organizador, DadosDoJogo dados, decimal? precoMensal = 100m) =>
        CriarMensal(organizador, CorpoDoMensal(dados, precoMensal));

    protected Task<MensalResposta> CriarMensal(JogadorDeTeste organizador, MensalRequisicao corpo) =>
        Ler<MensalResposta>(HttpMethod.Post, "/mensais", organizador, corpo, HttpStatusCode.Created);

    /// <summary>Os jogos do mensal que ainda não terminaram (sem os cancelados), por início, como /jogos/proximos traz.</summary>
    protected async Task<JogoResumo[]> JogosDoMensal(JogadorDeTeste quem, Guid mensalId) =>
        [.. (await Ler<JogoResumo[]>(HttpMethod.Get, "/jogos/proximos", quem)).Where(j => j.MensalId == mensalId)];

    /// <summary>Põe o jogador no mensal direto no banco, como mensalista (o convite chega na Issue #44).</summary>
    protected async Task EntrarNoMensal(Guid mensalId, JogadorDeTeste jogador)
    {
        await Banco(async db =>
        {
            db.Add(new Membro { MensalId = mensalId, UsuarioId = jogador.Id, Papel = PapelNoMensal.Mensalista, EntrouEm = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync(Cancelamento);
        });
    }

    protected async Task Banco(Func<FutMolequeDb, Task> usar)
    {
        using var escopo = Fabrica.Services.CreateScope();
        await usar(escopo.ServiceProvider.GetRequiredService<FutMolequeDb>());
    }

    protected async Task<T> Banco<T>(Func<FutMolequeDb, Task<T>> usar)
    {
        using var escopo = Fabrica.Services.CreateScope();
        return await usar(escopo.ServiceProvider.GetRequiredService<FutMolequeDb>());
    }

    protected static DateTimeOffset NoFuso(DateOnly data, string horario) =>
        new(data.ToDateTime(TimeOnly.Parse(horario)), Brasilia.GetUtcOffset(data.ToDateTime(TimeOnly.Parse(horario))));
}

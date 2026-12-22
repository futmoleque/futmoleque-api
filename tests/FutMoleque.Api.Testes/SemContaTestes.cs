using System.Net;
using System.Net.Http.Json;
using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Funcionalidades.Jogos;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Testes;

/// <summary>Jogador sem conta (Issue #71): inserir, reaproveitar pelo nome, ficar fora das contas e contar na partida.</summary>
public class SemContaTestes(FabricaComRelogio fabrica) : TestesDaPartida(fabrica)
{
    private static JogadorSemContaRequisicao Pessoa(string nome, Posicao posicao = Posicao.ATA) => new(nome, posicao);

    private Task<JogoResposta> Inserir(Guid jogoId, JogadorDeTeste admin, string nome, Posicao posicao = Posicao.ATA) =>
        Ler<JogoResposta>(HttpMethod.Post, $"/jogos/{jogoId}/sem-conta", admin, Pessoa(nome, posicao));

    private Task<JogadorSemConta[]> Sugestoes(Guid jogoId, JogadorDeTeste admin) =>
        Ler<JogadorSemConta[]>(HttpMethod.Get, $"/jogos/{jogoId}/sem-conta", admin);

    private static JogadorNoJogo SemConta(JogoResposta jogo, string nome) => jogo.Jogadores.Single(j => j.SemConta && j.Nome == nome);

    [Fact]
    public async Task Entra_confirmado_com_o_nome_inteiro_e_lotado_vai_para_a_espera()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(1, vagas: 2);

        var depois = await Inserir(jogo.Id, confirmados[0], "  Zé   da Silva ", Posicao.GOL);
        var ze = SemConta(depois, "Zé da Silva");
        Assert.Equal(("Zé da Silva", (Posicao?)Posicao.GOL, OrigemNoJogo.Convidado, RespostaDePresenca.Vou, (int?)null, false),
            (ze.NomeCompleto, ze.Posicao, ze.Origem, ze.Resposta, ze.PosicaoNaEspera, ze.Administrador));
        Assert.False(depois.Jogadores.Single(j => j.Id == confirmados[0].Id).SemConta);

        Assert.Equal(1, SemConta(await Inserir(jogo.Id, confirmados[0], "Beto"), "Beto").PosicaoNaEspera);

        // Com o jogo rolando entra sem limite de vagas; depois do fim, a lista está fechada.
        var admin = (await Andar(jogo.Inicio.AddMinutes(5), confirmados[0]))[0];
        Assert.Null(SemConta(await Inserir(jogo.Id, admin, "Caio"), "Caio").PosicaoNaEspera);
        admin = (await NaVotacao(jogo.Id, jogo.Fim.AddMinutes(1), admin))[0];
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Post, $"/jogos/{jogo.Id}/sem-conta", admin, Pessoa("Davi")));
    }

    [Theory]
    [InlineData("A")]
    [InlineData("  A  ")]
    [InlineData("   ")]
    [InlineData("Zé\0")]
    [InlineData("Nome com mais de quarenta letras para passar")]
    public async Task Nome_invalido_responde_400(string nome)
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(1);
        Assert.Equal(HttpStatusCode.BadRequest, await Status(HttpMethod.Post, $"/jogos/{jogo.Id}/sem-conta", confirmados[0], Pessoa(nome)));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(HttpMethod.Post, $"/jogos/{jogo.Id}/sem-conta", confirmados[0], new { nome = "Zé da Silva" }));
    }

    [Fact]
    public async Task So_admin_insere_e_ve_as_sugestoes()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        var rota = $"/jogos/{jogo.Id}/sem-conta";
        foreach (var (quem, esperado) in new[] { (confirmados[1], HttpStatusCode.Forbidden), (await NovoJogador(), HttpStatusCode.NotFound) })
        {
            Assert.Equal(esperado, await Status(HttpMethod.Post, rota, quem, Pessoa("Zé")));
            Assert.Equal(esperado, await Status(HttpMethod.Get, rota, quem));
        }
        Assert.Equal(HttpStatusCode.NoContent, await Status(HttpMethod.Post, $"/jogos/{jogo.Id}/cancelar", confirmados[0]));
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Post, rota, confirmados[0], Pessoa("Zé")));
    }

    [Fact]
    public async Task Mesmo_nome_no_mensal_e_a_mesma_pessoa_e_em_outro_mensal_e_outra()
    {
        Relogio.Agora = DateTimeOffset.UtcNow;
        var admin = await NovoJogador();
        var mensal = await CriarMensal(admin, Dados(Proximo(DayOfWeek.Friday), "21:00", 60));
        var outro = await CriarMensal(admin, Dados(Proximo(DayOfWeek.Monday), "21:00", 60));
        var jogos = await JogosDoMensal(admin, mensal.Id);
        var doOutro = (await JogosDoMensal(admin, outro.Id))[0];

        var jose = SemConta(await Inserir(jogos[0].Id, admin, "José Antônio"), "José Antônio");
        Assert.Equal([new JogadorSemConta(jose.Id, "José Antônio", Posicao.ATA)], await Sugestoes(jogos[1].Id, admin));
        Assert.Empty(await Sugestoes(jogos[0].Id, admin));
        Assert.Empty(await Sugestoes(doOutro.Id, admin));

        // Sem diferença de acento, maiúsculas e espaços; a posição é a de agora. No extra do mensal também.
        var denovo = SemConta(await Inserir(jogos[1].Id, admin, " jose  ANTONIO", Posicao.GOL), "José Antônio");
        Assert.Equal((jose.Id, (Posicao?)Posicao.GOL), (denovo.Id, denovo.Posicao));
        var extra = await Ler<JogoResposta>(HttpMethod.Post, "/jogos", admin,
            new AvulsoRequisicao(mensal.Id, Dados(Proximo(DayOfWeek.Tuesday), "20:00", 60)), HttpStatusCode.Created);
        Assert.Equal(jose.Id, SemConta(await Inserir(extra.Id, admin, "José Antônio"), "José Antônio").Id);
        Assert.NotEqual(jose.Id, SemConta(await Inserir(doOutro.Id, admin, "José Antônio"), "José Antônio").Id);

        // Já está (mesmo com Não vou): 409. Tirado, volta a mesma pessoa.
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Post, $"/jogos/{jogos[0].Id}/sem-conta", admin, Pessoa("jose antonio")));
        await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{jogos[0].Id}/jogadores/{jose.Id}/presenca", admin, new PresencaRequisicao(RespostaDePresenca.NaoVou));
        Assert.Equal(HttpStatusCode.Conflict, await Status(HttpMethod.Post, $"/jogos/{jogos[0].Id}/sem-conta", admin, Pessoa("José Antônio")));
        Assert.Equal(HttpStatusCode.NoContent, await Status(HttpMethod.Delete, $"/jogos/{jogos[0].Id}/jogadores/{jose.Id}", admin));
        Assert.Equal(jose.Id, SemConta(await Inserir(jogos[0].Id, admin, "José Antônio"), "José Antônio").Id);

        // Nunca vira mensalista: não aparece nos membros nem é convidado sozinho.
        Assert.DoesNotContain(await Ler<MembroDoMensal[]>(HttpMethod.Get, $"/mensais/{mensal.Id}/membros", admin), m => m.Id == jose.Id);
        Assert.DoesNotContain((await Ler<JogoResposta>(HttpMethod.Get, $"/jogos/{jogos[2].Id}", admin)).Jogadores, j => j.Id == jose.Id);
    }

    [Fact]
    public async Task Dois_pedidos_ao_mesmo_tempo_nao_criam_duas_pessoas()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(1);
        var respostas = await Task.WhenAll(Enumerable.Range(0, 3)
            .Select(_ => Status(HttpMethod.Post, $"/jogos/{jogo.Id}/sem-conta", confirmados[0], Pessoa("Zé da Silva"))));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict, HttpStatusCode.Conflict], respostas.Order());
        Assert.Equal(1, await Banco(db => db.Users.CountAsync(u => u.JogoDeOrigemId == jogo.Id, Cancelamento)));
    }

    [Fact]
    public async Task Nao_entra_por_nenhuma_rota_de_conta_nem_aparece_na_busca()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(1);
        var nome = $"Fulano {Guid.NewGuid():N}"[..20];
        var pessoa = SemConta(await Inserir(jogo.Id, confirmados[0], nome), nome);

        var salvo = await Banco(db => db.Users.AsNoTracking().SingleAsync(u => u.Id == pessoa.Id, Cancelamento));
        Assert.Equal((null, null, null, null, null, false),
            (salvo.Email, salvo.NormalizedEmail, salvo.UserName, salvo.NormalizedUserName, salvo.PasswordHash, salvo.EmailConfirmed));
        Assert.Empty(await Ler<JogadorEncontrado[]>(HttpMethod.Get, $"/jogadores?busca={Uri.EscapeDataString(nome)}", confirmados[0]));

        var cliente = Fabrica.CreateClient();
        foreach (var email in new[] { "", nome, pessoa.Id.ToString(), $"{pessoa.Id}@teste.com" })
        {
            Assert.False((await cliente.PostAsJsonAsync("/contas/login", new { email, senha = "Senha123" }, Cancelamento)).IsSuccessStatusCode);
            await cliente.PostAsJsonAsync("/contas/recuperar-senha", new { email }, Cancelamento);
            await cliente.PostAsJsonAsync("/contas/reenviar-confirmacao", new { email }, Cancelamento);
            Assert.Empty(Fabrica.Emails.Para(email));
        }
    }

    [Fact]
    public async Task Nao_vira_admin_nem_mensalista_nem_convidado()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(1);
        var admin = confirmados[0];
        var ze = SemConta(await Inserir(jogo.Id, admin, "Zé"), "Zé");
        var mensal = await CriarMensal(admin, Dados(Proximo(DayOfWeek.Monday), "21:00", 60));

        Assert.Equal(HttpStatusCode.BadRequest, await Status(HttpMethod.Put, $"/jogos/{jogo.Id}/administradores", admin, new AdministradoresRequisicao([ze.Id])));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(HttpMethod.Post, $"/mensais/{mensal.Id}/membros", admin, new JogadorRequisicao(ze.Id)));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(HttpMethod.Put, $"/mensais/{mensal.Id}/administradores", admin, new AdministradoresRequisicao([ze.Id])));
        var doMensal = (await JogosDoMensal(admin, mensal.Id))[0];
        Assert.Equal(HttpStatusCode.BadRequest, await Status(HttpMethod.Post, $"/jogos/{doMensal.Id}/convidados", admin, new ConvidadosRequisicao([ze.Id])));
        Assert.Equal(HttpStatusCode.BadRequest, await Status(HttpMethod.Post, $"/jogos/{doMensal.Id}/jogadores", admin, new JogadorRequisicao(ze.Id)));
        Assert.Equal(HttpStatusCode.NotFound, await Status(HttpMethod.Get, $"/jogadores/{ze.Id}/foto", admin));
    }

    [Fact]
    public async Task Avaliou_exige_nota_a_ele_e_so_quem_tem_conta_conta_como_avaliador()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        var ze = SemConta(await Inserir(jogo.Id, confirmados[0], "Zé"), "Zé");
        var doZe = new JogadorDeTeste(ze.Id, ze.Nome, "");
        confirmados = await NaVotacao(jogo.Id, jogo.Fim.AddMinutes(5), confirmados);
        var (a, b) = (confirmados[0], confirmados[1]);
        await Ler<EstatisticaDoJogador[]>(HttpMethod.Put, $"/jogos/{jogo.Id}/estatisticas/{ze.Id}", a, Numeros(gols: 4));

        var semNotaAoZe = await Avaliar(jogo, a, (b, 4));
        Assert.Equal((false, 0, 2, 3), (semNotaAoZe.JaAvaliei, semNotaAoZe.Avaliacoes, semNotaAoZe.Avaliadores, semNotaAoZe.Participantes.Length));
        Assert.Equal(new[] { a.Nome, b.Nome }.Order(StringComparer.CurrentCultureIgnoreCase), semNotaAoZe.QuemNaoAvaliou);
        Assert.True(semNotaAoZe.Participantes.Single(p => p.UsuarioId == ze.Id).SemConta);

        var completa = await Avaliar(jogo, a, (b, 4), (doZe, 5));
        Assert.Equal((true, 1), (completa.JaAvaliei, completa.Avaliacoes));
        Assert.Equal([b.Nome], completa.QuemNaoAvaliou);

        var linha = (await Ler<EstatisticaDoJogador[]>(HttpMethod.Get, $"/jogos/{jogo.Id}/estatisticas", b)).Single(l => l.UsuarioId == ze.Id);
        Assert.Equal((4, true, false), (linha.Gols, linha.SemConta, linha.Avaliou));

        var resultado = await Publicar(jogo.Id, a);
        Assert.Equal((1, 2, 3), (resultado.Avaliacoes, resultado.Avaliadores, resultado.Participantes));
        Assert.Equal([b.Nome], resultado.QuemNaoAvaliou);
        Assert.Null(resultado.Rankings.Nota[0].CartaBase);
        Assert.Null(resultado.Destaques.MelhorDaPartida!.CartaBase);
        Assert.All(resultado.Rankings.Gols.Where(l => !l.SemConta), l => Assert.Equal(CategoriaDaCartinha.Bronze, l.CartaBase));
        Assert.Equal((ze.Id, 8.5m, true), (resultado.Rankings.Nota[0].UsuarioId, resultado.Rankings.Nota[0].Valor, resultado.Rankings.Nota[0].SemConta));
        Assert.Equal((ze.Id, "Zé", true), (resultado.Destaques.Artilheiro!.UsuarioId, resultado.Destaques.Artilheiro.Nome, resultado.Destaques.Artilheiro.SemConta));
    }

    [Fact]
    public async Task Ranking_do_ano_soma_as_semanas_da_mesma_pessoa()
    {
        // Datas fixas, para as duas semanas caírem no mesmo ano.
        Relogio.Agora = new DateTimeOffset(2027, 3, 1, 12, 0, 0, TimeSpan.FromHours(-3));
        var admin = await TokenNovo(await NovoJogador());
        var mensal = await CriarMensal(admin, Dados(new DateOnly(2027, 3, 5), "21:00", 60));
        var jogos = await JogosDoMensal(admin, mensal.Id);
        Guid? ze = null;
        foreach (var (jogo, nome, estrelas) in new[] { (jogos[0], "Zé", 5m), (jogos[1], "ze", 2m) })
        {
            admin = (await Andar(jogo.Inicio.AddMinutes(5), admin))[0];
            await Ler<JogoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/jogadores/{admin.Id}/presenca", admin, new PresencaRequisicao(RespostaDePresenca.Vou));
            ze = SemConta(await Inserir(jogo.Id, admin, nome), "Zé").Id;
            await Ler<EstatisticaDoJogador[]>(HttpMethod.Put, $"/jogos/{jogo.Id}/estatisticas/{ze}", admin, Numeros(gols: 3));
            admin = (await NaVotacao(jogo.Id, jogo.Fim.AddMinutes(5), admin))[0];
            await Ler<AvaliacaoResposta>(HttpMethod.Put, $"/jogos/{jogo.Id}/avaliacao", admin, Corpo(Numeros(), (new JogadorDeTeste(ze.Value, "Zé", ""), estrelas)));
            await Publicar(jogo.Id, admin);
        }

        var ranking = await Ler<RankingDoAno>(HttpMethod.Get, $"/mensais/{mensal.Id}/ranking", admin);
        Assert.Equal((2027, 2), (ranking.Ano, ranking.Partidas));
        Assert.Equal((ze!.Value, 6m, true), (ranking.Rankings.Gols[0].UsuarioId, ranking.Rankings.Gols[0].Valor, ranking.Rankings.Gols[0].SemConta));
        // Sem conta não é punido: 8,3 (6,0 + 2,26 dos 3 gols) e 4,7 (2,4 + 2,26).
        Assert.Equal([(ze.Value, 6.5m)], ranking.Rankings.Nota.Select(l => (l.UsuarioId, l.Valor)));
    }
}

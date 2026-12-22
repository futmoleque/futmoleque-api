using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Funcionalidades.Jogos;

namespace FutMoleque.Api.Testes;

/// <summary>As partidas jogadas e a categoria da cartinha (Issue #89), no perfil e nos rankings.</summary>
public class PartidasDaCartinhaTestes(FabricaComRelogio fabrica) : TestesDaPartida(fabrica)
{
    private async Task<(CategoriaDaCartinha, int)> Carta(JogadorDeTeste quem)
    {
        var perfil = await Ler<PerfilResposta>(HttpMethod.Get, "/contas/perfil", await TokenNovo(quem));
        return (perfil.Cartinha.Categoria, perfil.Cartinha.Partidas);
    }

    /// <summary>Jogos antigos direto no banco, com a pessoa do jeito pedido (padrão: confirmada).</summary>
    private Task JogosAntigos(JogadorDeTeste quem, int quantos, Action<JogadorDoJogo>? mudar = null, SituacaoDoJogo situacao = SituacaoDoJogo.Agendado) =>
        Banco(async db =>
        {
            for (var i = 0; i < quantos; i++)
            {
                var jogo = Jogo.AvulsoSolto(Dados(Hoje.AddDays(-30 - i)), quem.Id, $"T{Guid.NewGuid():N}"[..8].ToUpperInvariant(), DateTimeOffset.UtcNow);
                db.Add(jogo);
                db.Entry(jogo).Property(j => j.Situacao).CurrentValue = situacao;
                var eu = jogo.Jogadores.Single();
                eu.Resposta = RespostaDePresenca.Vou;
                mudar?.Invoke(eu);
            }
            await db.SaveChangesAsync(Cancelamento);
        });

    [Fact]
    public async Task Conta_so_jogo_terminado_em_que_estava_confirmado()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        var pendente = await Convidado(jogo);
        var a = confirmados[0];
        await JogosAntigos(a, 1, j => j.Resposta = RespostaDePresenca.NaoVou);
        await JogosAntigos(a, 1, j => j.NaEspera = true);
        await JogosAntigos(a, 1, j => j.RemovidoEm = DateTimeOffset.UtcNow);
        await JogosAntigos(a, 1, situacao: SituacaoDoJogo.Cancelado);

        Relogio.Agora = jogo.Fim.AddSeconds(-1);
        Assert.Equal((CategoriaDaCartinha.Bronze, 0), await Carta(a));
        Relogio.Agora = jogo.Fim; // antes de o ranking sair
        Assert.Equal((CategoriaDaCartinha.Bronze, 1), await Carta(a));
        Assert.Equal((CategoriaDaCartinha.Bronze, 1), await Carta(confirmados[1]));
        Assert.Equal((CategoriaDaCartinha.Bronze, 0), await Carta(pendente));
        Assert.Equal(1, (await Ler<TotaisDoJogador>(HttpMethod.Get, "/jogos/meus-totais", await TokenNovo(a))).Partidas);
    }

    [Fact]
    public async Task Vira_prata_na_20a_e_ouro_na_70a_no_perfil_e_no_ranking()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(3);
        var (a, b, c) = (confirmados[0], confirmados[1], confirmados[2]);
        await JogosAntigos(a, 69);
        await JogosAntigos(b, 19);
        Assert.Equal((CategoriaDaCartinha.Prata, 69), await Carta(a));
        Assert.Equal((CategoriaDaCartinha.Bronze, 19), await Carta(b));

        confirmados = await NaVotacao(jogo.Id, jogo.Fim.AddMinutes(5), confirmados);
        Assert.Equal((CategoriaDaCartinha.Ouro, 70), await Carta(a));
        Assert.Equal((CategoriaDaCartinha.Prata, 20), await Carta(b));
        // Salvar o cadastro devolve a mesma cartinha.
        var salvo = await Ler<PerfilResposta>(HttpMethod.Put, "/contas/perfil/pe", confirmados[1], new PeDoJogador(PeDominante.Direito));
        Assert.Equal((CategoriaDaCartinha.Prata, 20), (salvo.Cartinha.Categoria, salvo.Cartinha.Partidas));

        await Ler<EstatisticaDoJogador[]>(HttpMethod.Put, $"/jogos/{jogo.Id}/estatisticas/{b.Id}", confirmados[0], Numeros(gols: 2));
        var resultado = await Publicar(jogo.Id, confirmados[0]);
        Assert.Equal(
            new Dictionary<Guid, CategoriaDaCartinha?> { [a.Id] = CategoriaDaCartinha.Ouro, [b.Id] = CategoriaDaCartinha.Prata, [c.Id] = CategoriaDaCartinha.Bronze },
            resultado.Rankings.Gols.ToDictionary(l => l.UsuarioId, l => l.CartaBase));
        Assert.Equal((b.Id, CategoriaDaCartinha.Prata), (resultado.Destaques.Artilheiro!.UsuarioId, resultado.Destaques.Artilheiro.CartaBase!.Value));
    }
}

using System.Net;
using FutMoleque.Api.Funcionalidades.Jogos;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Testes;

/// <summary>O histórico de quem está logado (Issue #91): GET /jogos/anteriores.</summary>
public class JogosAnterioresTestes(FabricaComRelogio fabrica) : TestesDaPartida(fabrica)
{
    private async Task<PaginaDeJogosAnteriores> Anteriores(JogadorDeTeste quem, string filtro = "") =>
        await Ler<PaginaDeJogosAnteriores>(HttpMethod.Get, $"/jogos/anteriores{filtro}", await TokenNovo(quem));

    /// <summary>Avulsos antigos direto no banco: um por dia, o primeiro há 30 dias.</summary>
    private Task AvulsosAntigos(JogadorDeTeste quem, int quantos, Action<Jogo>? mudar = null) =>
        Banco(async db =>
        {
            for (var i = 0; i < quantos; i++)
            {
                var jogo = Jogo.AvulsoSolto(Dados(Hoje.AddDays(-30 - i)), quem.Id, $"H{Guid.NewGuid():N}"[..8].ToUpperInvariant(), DateTimeOffset.UtcNow);
                jogo.Jogadores.Single().Resposta = RespostaDePresenca.Vou;
                mudar?.Invoke(jogo);
                db.Add(jogo);
            }
            await db.SaveChangesAsync(Cancelamento);
        });

    [Fact]
    public async Task Traz_o_jogo_terminado_com_os_meus_numeros_e_a_nota_so_depois_do_ranking()
    {
        var (jogo, confirmados) = await AvulsoComConfirmados(2);
        var pendente = await Convidado(jogo);
        Relogio.Agora = jogo.Fim.AddSeconds(-1);
        Assert.Empty((await Anteriores(confirmados[1])).Jogos);

        confirmados = await NaVotacao(jogo.Id, jogo.Fim.AddMinutes(5), confirmados);
        var (admin, eu) = (confirmados[0], confirmados[1]);
        await Ler<EstatisticaDoJogador[]>(HttpMethod.Put, $"/jogos/{jogo.Id}/estatisticas/{eu.Id}", admin, Numeros(gols: 2, desarmes: 3));
        await Avaliar(jogo, admin, (eu, 4.5m));

        var antes = Assert.Single((await Anteriores(eu)).Jogos);
        Assert.Equal((jogo.Id, new Estatisticas(2, 0, 0, 3), null), (antes.Jogo.Id, antes.MinhasEstatisticas, antes.MinhaNota));

        await Publicar(jogo.Id, admin);
        Relogio.Agora = jogo.Fim.AddDays(200); // sem prazo para sumir
        var depois = Assert.Single((await Anteriores(eu)).Jogos);
        // 9,0 + 0,62 dos números - 1,75 por não ter votado.
        Assert.Equal((FaseDaAvaliacao.Publicada, 7.9m), (depois.Jogo.Avaliacao.Fase, depois.MinhaNota));
        Assert.Empty((await Anteriores(pendente)).Jogos);
        await Ler<ResultadoResposta>(HttpMethod.Get, $"/jogos/{jogo.Id}/resultado", await TokenNovo(eu));
    }

    [Fact]
    public async Task Vem_do_mais_recente_ao_mais_antigo_em_paginas_de_20_sem_os_de_que_sai()
    {
        Relogio.Agora = DateTimeOffset.UtcNow;
        var eu = await NovoJogador();
        await AvulsosAntigos(eu, 21);
        await AvulsosAntigos(eu, 1, jogo => jogo.Jogadores.Single().RemovidoEm = DateTimeOffset.UtcNow);

        var primeira = await Anteriores(eu);
        var segunda = await Anteriores(eu, "?pagina=2");

        Assert.Equal((20, true, 1, false), (primeira.Jogos.Length, primeira.TemMais, segunda.Jogos.Length, segunda.TemMais));
        var inicios = primeira.Jogos.Concat(segunda.Jogos).Select(j => j.Jogo.Inicio).ToList();
        Assert.Equal(inicios.OrderDescending(), inicios);
        Assert.Equal(21, inicios.Distinct().Count());
    }

    [Fact]
    public async Task Separa_os_avulsos_e_recusa_pagina_menor_que_1()
    {
        Relogio.Agora = DateTimeOffset.UtcNow;
        var eu = await NovoJogador();
        await AvulsosAntigos(eu, 2);
        await Banco(db => db.Jogos.Where(j => j.Jogadores.Any(x => x.UsuarioId == eu.Id) && j.Inicio < Relogio.Agora.AddDays(-30.5))
            .ExecuteUpdateAsync(j => j.SetProperty(x => x.Tipo, TipoDeJogo.Mensal), Cancelamento));

        Assert.Equal(2, (await Anteriores(eu)).Jogos.Length);
        Assert.Equal(TipoDeJogo.Avulso, Assert.Single((await Anteriores(eu, "?soAvulsos=true")).Jogos).Jogo.Tipo);
        Assert.Equal(HttpStatusCode.BadRequest, await Status(HttpMethod.Get, "/jogos/anteriores?pagina=0", eu));
    }
}

using FutMoleque.Api.Funcionalidades.Jogos;

namespace FutMoleque.Api.Testes;

/// <summary>Vagas e lista de espera, sem banco: mensalista na frente do convidado, depois por ordem de resposta.</summary>
public class EsperaTestes
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    private static (Jogo Jogo, JogadorDoJogo[] Jogadores) JogoCom(int vagas, params OrigemNoJogo[] origens)
    {
        var jogo = new Jogo { Vagas = vagas };
        foreach (var origem in origens)
            jogo.Convidar(Guid.NewGuid(), origem, Agora);
        return (jogo, [.. jogo.Jogadores]);
    }

    [Fact]
    public void Mensalista_passa_na_frente_do_convidado_na_espera()
    {
        var (jogo, j) = JogoCom(1, OrigemNoJogo.Organizador, OrigemNoJogo.Convidado, OrigemNoJogo.Mensalista);

        jogo.Responder(j[0], RespostaDePresenca.Vou, Agora);
        jogo.Responder(j[1], RespostaDePresenca.Vou, Agora.AddMinutes(1));
        jogo.Responder(j[2], RespostaDePresenca.Vou, Agora.AddMinutes(2));

        Assert.Equal([j[2], j[1]], jogo.Espera);
        Assert.Equal((1, 2), (jogo.PosicaoNaEspera(j[2]), jogo.PosicaoNaEspera(j[1])));

        jogo.Responder(j[0], RespostaDePresenca.NaoVou, Agora.AddMinutes(3));

        Assert.True(j[2].Confirmado);
        Assert.Equal([j[1]], jogo.Espera);
    }

    [Fact]
    public void Quem_ja_esta_dentro_nao_sai_quando_um_mensalista_chega_depois()
    {
        var (jogo, j) = JogoCom(1, OrigemNoJogo.Convidado, OrigemNoJogo.Mensalista);

        jogo.Responder(j[0], RespostaDePresenca.Vou, Agora);
        jogo.Responder(j[1], RespostaDePresenca.Vou, Agora.AddMinutes(1));

        Assert.True(j[0].Confirmado);
        Assert.Equal(1, jogo.PosicaoNaEspera(j[1]));
    }

    [Fact]
    public void Sair_da_espera_e_voltar_vai_para_o_fim_da_fila()
    {
        var (jogo, j) = JogoCom(1, OrigemNoJogo.Organizador, OrigemNoJogo.Convidado, OrigemNoJogo.Convidado);
        jogo.Responder(j[0], RespostaDePresenca.Vou, Agora);
        jogo.Responder(j[1], RespostaDePresenca.Vou, Agora.AddMinutes(1));
        jogo.Responder(j[2], RespostaDePresenca.Vou, Agora.AddMinutes(2));

        jogo.Responder(j[1], RespostaDePresenca.NaoVou, Agora.AddMinutes(3));
        jogo.Responder(j[1], RespostaDePresenca.Vou, Agora.AddMinutes(4));

        Assert.Equal([j[2], j[1]], jogo.Espera);
        Assert.Equal(1, jogo.Confirmados);
    }
}

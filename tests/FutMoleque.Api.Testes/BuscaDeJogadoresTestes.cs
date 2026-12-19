using System.Net;
using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Funcionalidades.Jogos;

namespace FutMoleque.Api.Testes;

/// <summary>Busca de jogadores (Issue #56): apelido ou nome, sem acento nem maiúsculas, a partir de 3 letras, até 10.</summary>
public class BuscaDeJogadoresTestes(FabricaDaApi fabrica) : TestesDeJogos(fabrica)
{
    /// <summary>Letras sorteadas para o teste achar só os jogadores dele no banco compartilhado.</summary>
    private static string Marca() => new([.. Guid.NewGuid().ToString("N").Take(8).Select(c => (char)('a' + c % 26))]);

    private Task<JogadorEncontrado[]> Buscar(JogadorDeTeste quem, string busca) =>
        Ler<JogadorEncontrado[]>(HttpMethod.Get, $"/jogadores?busca={Uri.EscapeDataString(busca)}", quem);

    [Fact]
    public async Task Acha_pelo_nome_sem_acento_e_pelo_apelido_so_com_cadastro_completo()
    {
        var marca = Marca();
        var conceicao = await NovoJogadorCompleto($"Maria Conceição {marca}", $"Ceica_{marca}");
        var semCadastro = await NovoJogador();
        await Banco(async db =>
        {
            var usuario = await db.Users.FindAsync([semCadastro.Id], Cancelamento);
            usuario!.Nome = $"Maria Conceição {marca}"; // mesmo nome, mas sem os 4 passos
            await db.SaveChangesAsync(Cancelamento);
        });

        var peloNome = await Buscar(conceicao, $"CONCEICAO {marca.ToUpperInvariant()}");
        var comAcento = await Buscar(conceicao, $"conceição {marca}");
        var peloApelido = await Buscar(conceicao, $"ceica_{marca}");

        var achado = Assert.Single(peloNome);
        Assert.Equal(new JogadorEncontrado(conceicao.Id, conceicao.Nome, $"Maria Conceição {marca}", Posicao.ZAG), achado);
        Assert.Equal([achado], comAcento);
        Assert.Equal([achado], peloApelido);
    }

    [Fact]
    public async Task Menos_de_3_letras_traz_nada_e_no_maximo_10_sem_o_email()
    {
        var marca = Marca();
        var quem = await NovoJogadorCompleto($"Busca {marca}");
        for (var i = 0; i < 11; i++)
            await NovoJogadorCompleto($"Busca {marca} {i}");

        var resposta = await Enviar(HttpMethod.Get, $"/jogadores?busca={marca}", quem);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.DoesNotContain("@", await resposta.Content.ReadAsStringAsync(Cancelamento));
        Assert.Equal(BuscaDeJogadores.Maximo, (await Ler<JogadorEncontrado[]>(resposta)).Length);
        Assert.Empty(await Buscar(quem, " ab "));
        Assert.Empty(await Buscar(quem, ""));
    }
}

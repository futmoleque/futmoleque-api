using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Busca de jogadores para adicionar ao mensal ou ao jogo (Issue #56): por apelido ou nome, sem diferença de maiúsculas
/// e de acento, só contas com cadastro completo. Nunca devolve o e-mail.
/// </summary>
public static class BuscaDeJogadores
{
    public const int MinimoDeLetras = 3;
    public const int Maximo = 10;

    public static async Task<IResult> Buscar(string? busca, FutMolequeDb db, CancellationToken cancelamento)
    {
        var termo = Usuario.NormalizarParaBusca(busca ?? "");
        if (termo.Length < MinimoDeLetras)
            return TypedResults.Ok(Array.Empty<JogadorEncontrado>());

        var achados = await db.Users
            .Where(Usuario.ComCadastroCompleto)
            .Where(u => u.ApelidoNormalizado!.Contains(termo) || u.NomeNormalizado!.Contains(termo))
            .OrderBy(u => u.Apelido ?? u.Nome)
            .Take(Maximo)
            .ToListAsync(cancelamento);
        return TypedResults.Ok(achados.Select(u => new JogadorEncontrado(u.Id, u.NomeDeExibicao, u.Nome!, u.PosicaoPrincipal)).ToArray());
    }
}

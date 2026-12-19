using System.Security.Cryptography;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Jogos;

/// <summary>
/// Código de convite legível, como PDA-7K3Q: 3 letras, hífen e 4 letras ou números,
/// sem os que se confundem (I, L, O, 0 e 1). Único entre mensais e avulsos.
/// </summary>
public static class CodigosDeConvite
{
    private const string Letras = "ABCDEFGHJKMNPQRSTUVWXYZ";
    private const string LetrasENumeros = Letras + "23456789";

    public static async Task<string> NovoAsync(FutMolequeDb db, CancellationToken cancelamento)
    {
        while (true)
        {
            var codigo = Sortear();
            if (!await db.Mensais.AnyAsync(m => m.CodigoConvite == codigo, cancelamento)
                && !await db.Jogos.AnyAsync(j => j.CodigoConvite == codigo, cancelamento))
                return codigo;
        }
    }

    /// <summary>Quem digita o código pode usar minúsculas ou esquecer espaços nas pontas.</summary>
    public static string Normalizar(string codigo) => codigo.Trim().ToUpperInvariant();

    private static string Sortear() =>
        $"{RandomNumberGenerator.GetString(Letras, 3)}-{RandomNumberGenerator.GetString(LetrasENumeros, 4)}";
}

using System.Security.Claims;
using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Funcionalidades.Contas;

/// <summary>Bytes da foto da cartinha, fora da tabela usuario para o perfil não carregá-los.</summary>
public class FotoDoUsuario
{
    public Guid UsuarioId { get; set; }
    public byte[] Conteudo { get; set; } = [];
    public string Tipo { get; set; } = "";
}

/// <summary>Foto da cartinha: JPEG, PNG ou WebP de até 1 MB, conferidos pelos bytes iniciais.</summary>
public static class Foto
{
    public const int TamanhoMaximo = 1024 * 1024;
    public const string Erro = "Envie uma imagem JPG, PNG ou WebP de até 1 MB.";

    public static async Task<IResult> Salvar(IFormFile? foto, ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio, CancellationToken cancelamento)
    {
        if (foto is null || foto.Length is 0 or > TamanhoMaximo)
            return Invalida();

        var conteudo = await LerAsync(foto, cancelamento);
        if (TipoDaImagem(conteudo) is not { } tipo)
            return Invalida();

        var usuario = await Perfil.BuscarAsync(logado, db);
        if (usuario is null)
            return TypedResults.Unauthorized();

        var salva = await db.FotosDosUsuarios.FindAsync([usuario.Id], cancelamento)
            ?? db.FotosDosUsuarios.Add(new FotoDoUsuario { UsuarioId = usuario.Id }).Entity;
        salva.Conteudo = conteudo;
        salva.Tipo = tipo;
        usuario.FotoAtualizadaEm = relogio.GetUtcNow();
        await db.SaveChangesAsync(cancelamento);
        return await Perfil.RespostaAsync(usuario, db, relogio);
    }

    public static Task<IResult> Obter(ClaimsPrincipal logado, FutMolequeDb db, HttpResponse resposta, CancellationToken cancelamento) =>
        ResponderAsync(Perfil.IdDe(logado), db, resposta, cancelamento);

    /// <summary>Os bytes da foto do usuário (404 sem foto). Quem pode ver é conferido por quem chama.</summary>
    internal static async Task<IResult> ResponderAsync(Guid? id, FutMolequeDb db, HttpResponse resposta, CancellationToken cancelamento)
    {
        var foto = await db.FotosDosUsuarios.AsNoTracking().FirstOrDefaultAsync(f => f.UsuarioId == id, cancelamento);
        if (foto is null)
            return TypedResults.NotFound();

        resposta.Headers.CacheControl = "private, no-cache";
        return TypedResults.File(foto.Conteudo, foto.Tipo);
    }

    /// <summary>Tipo da imagem pela assinatura dos primeiros bytes; null se não for JPEG, PNG nem WebP.</summary>
    public static string? TipoDaImagem(ReadOnlySpan<byte> bytes) =>
        bytes.StartsWith(Jpeg) ? "image/jpeg"
        : bytes.StartsWith(Png) ? "image/png"
        : bytes.Length >= 12 && bytes.StartsWith("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8) ? "image/webp"
        : null;

    private static ReadOnlySpan<byte> Jpeg => [0xFF, 0xD8, 0xFF];
    private static ReadOnlySpan<byte> Png => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static async Task<byte[]> LerAsync(IFormFile foto, CancellationToken cancelamento)
    {
        using var memoria = new MemoryStream((int)foto.Length);
        await foto.CopyToAsync(memoria, cancelamento);
        return memoria.ToArray();
    }

    private static IResult Invalida() =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["foto"] = [Erro] });
}

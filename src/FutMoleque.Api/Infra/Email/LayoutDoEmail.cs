using System.Net;

namespace FutMoleque.Api.Infra.Email;

/// <summary>O que muda de um e-mail para outro: um recado e um botão com o link.</summary>
public record ConteudoDoEmail(string Eyebrow, string Titulo, string Texto, string RotuloDoBotao, string Link, string Aviso);

/// <summary>
/// Monta o e-mail em texto puro e em HTML com a identidade do FutMoleque.
/// HTML de e-mail: tabelas, CSS inline, no máximo 600px, sem JS nem CSS externo.
/// </summary>
public static class LayoutDoEmail
{
    public const string Rodape = "FutMoleque · peladas organizadas";
    private const string Fonte = "Inter,Arial,sans-serif";

    public static Email Montar(string para, string assunto, ConteudoDoEmail conteudo, string? urlDoEscudo) =>
        new(para, assunto, Texto(conteudo), Html(conteudo, urlDoEscudo));

    public static string Texto(ConteudoDoEmail conteudo) => $"""
        {conteudo.Titulo}

        {conteudo.Texto}

        {conteudo.RotuloDoBotao}: {conteudo.Link}

        {conteudo.Aviso}

        {Rodape}
        """;

    public static string Html(ConteudoDoEmail conteudo, string? urlDoEscudo)
    {
        var titulo = WebUtility.HtmlEncode(conteudo.Titulo);
        var texto = WebUtility.HtmlEncode(conteudo.Texto);
        var link = WebUtility.HtmlEncode(conteudo.Link);

        return $"""
            <!DOCTYPE html>
            <html lang="pt-BR">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <meta name="color-scheme" content="light">
            <title>{titulo}</title>
            </head>
            <body style="margin:0;padding:0;background-color:#f7fafb;">
            <div style="display:none;max-height:0;overflow:hidden;">{texto}</div>
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="background-color:#f7fafb;">
            <tr><td align="center" style="padding:24px 12px;">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="max-width:600px;">
            <tr><td style="background-color:#05080d;border-radius:12px 12px 0 0;padding:20px 32px;">{Marca(urlDoEscudo)}</td></tr>
            <tr><td>{Listras()}</td></tr>
            <tr><td style="background-color:#ffffff;border:1px solid #e2e7f0;border-top:0;border-radius:0 0 12px 12px;padding:32px;font-family:{Fonte};">
            <p style="margin:0 0 8px;font-size:12px;font-weight:800;letter-spacing:1.5px;color:#1c64e7;">{WebUtility.HtmlEncode(conteudo.Eyebrow.ToUpperInvariant())}</p>
            <h1 style="margin:0 0 16px;font-size:28px;line-height:1.2;font-weight:900;letter-spacing:-0.8px;color:#0f172a;">{titulo}</h1>
            <p style="margin:0 0 24px;font-size:16px;line-height:1.5;color:#334155;">{texto}</p>
            <table role="presentation" cellpadding="0" cellspacing="0" border="0" style="margin:0 0 24px;"><tr>
            <td bgcolor="#1c64e7" style="border-radius:8px;"><a href="{link}" target="_blank" style="display:inline-block;padding:14px 28px;font-family:{Fonte};font-size:16px;font-weight:700;color:#ffffff;text-decoration:none;border-radius:8px;">{WebUtility.HtmlEncode(conteudo.RotuloDoBotao)}</a></td>
            </tr></table>
            <p style="margin:0 0 4px;font-size:14px;line-height:1.5;color:#334155;">Se o botão não funcionar, copie e cole este endereço no navegador:</p>
            <p style="margin:0 0 24px;font-size:13px;line-height:1.5;word-break:break-all;"><a href="{link}" target="_blank" style="color:#1c64e7;">{link}</a></p>
            <p style="margin:0;padding-top:16px;border-top:1px dashed #e2e7f0;font-size:13px;line-height:1.5;color:#64748b;">{WebUtility.HtmlEncode(conteudo.Aviso)}</p>
            </td></tr>
            <tr><td align="center" style="padding:20px 32px;font-family:{Fonte};font-size:12px;color:#64748b;">{Rodape}</td></tr>
            </table>
            </td></tr>
            </table>
            </body>
            </html>
            """;
    }

    /// <summary>A marca no topo escuro: o escudo (se houver URL pública) e o nome em branco.</summary>
    private static string Marca(string? urlDoEscudo)
    {
        var nome = $"""<span style="font-family:{Fonte};font-size:22px;font-weight:900;letter-spacing:-0.5px;color:#ffffff;">FutMoleque</span>""";
        if (string.IsNullOrWhiteSpace(urlDoEscudo))
            return nome;

        return $"""<table role="presentation" cellpadding="0" cellspacing="0" border="0"><tr><td style="padding-right:12px;"><img src="{WebUtility.HtmlEncode(urlDoEscudo)}" width="35" height="48" alt="" style="display:block;border:0;"></td><td>{nome}</td></tr></table>""";
    }

    /// <summary>Faixa de listras azuis, como a camisa do time no hero do site.</summary>
    private static string Listras()
    {
        var listras = string.Concat(Enumerable.Range(0, 12).Select(i =>
            $"""<td height="6" style="height:6px;line-height:6px;font-size:0;background-color:{(i % 2 == 0 ? "#1c64e7" : "#1d4ed8")};">&nbsp;</td>"""));
        return $"""<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0"><tr>{listras}</tr></table>""";
    }
}

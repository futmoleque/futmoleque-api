using System.Text;
using FutMoleque.Api.Infra.Email;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace FutMoleque.Api.Funcionalidades.Contas;

/// <summary>Monta e envia os e-mails com link para o front (confirmar e-mail e redefinir senha).</summary>
public class EmailsDeConta(UserManager<Usuario> usuarios, IEnviadorDeEmail enviador, IConfiguration configuracao)
{
    private readonly string urlDoFront = configuracao["Front:Url"]?.TrimEnd('/')
        ?? throw new InvalidOperationException("Configure Front:Url.");

    public async Task EnviarConfirmacaoAsync(Usuario usuario, CancellationToken cancelamento)
    {
        var token = await usuarios.GenerateEmailConfirmationTokenAsync(usuario);
        var texto = $"""
            Olá, {usuario.Nome}!

            Para ativar sua conta no FutMoleque, abra o link abaixo:
            {Link("confirmar-email", usuario.Email!, token)}

            O link vale 24 horas. Se você não criou a conta, ignore este e-mail.
            """;
        await enviador.EnviarAsync(new Email(usuario.Email!, "Confirme seu e-mail no FutMoleque", texto), cancelamento);
    }

    public async Task EnviarRecuperacaoDeSenhaAsync(Usuario usuario, CancellationToken cancelamento)
    {
        var token = await usuarios.GeneratePasswordResetTokenAsync(usuario);
        var texto = $"""
            Olá, {usuario.Nome}!

            Para criar uma nova senha no FutMoleque, abra o link abaixo:
            {Link("redefinir-senha", usuario.Email!, token)}

            O link vale 24 horas e serve uma vez. Se você não pediu, ignore este e-mail.
            """;
        await enviador.EnviarAsync(new Email(usuario.Email!, "Crie uma nova senha no FutMoleque", texto), cancelamento);
    }

    private string Link(string pagina, string email, string token) =>
        $"{urlDoFront}/{pagina}?email={Uri.EscapeDataString(email)}&token={CodificarToken(token)}";

    /// <summary>O token do Identity vai no link em Base64Url; o front devolve como recebeu.</summary>
    public static string CodificarToken(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    public static string? DecodificarToken(string tokenDoLink)
    {
        try { return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(tokenDoLink)); }
        catch (FormatException) { return null; }
    }
}

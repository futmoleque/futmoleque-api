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

    private readonly string? urlDoEscudo = configuracao[$"{EmailOpcoes.Secao}:{nameof(EmailOpcoes.UrlDoEscudo)}"];

    public async Task EnviarConfirmacaoAsync(Usuario usuario, CancellationToken cancelamento)
    {
        var token = await usuarios.GenerateEmailConfirmationTokenAsync(usuario);
        var conteudo = new ConteudoDoEmail(
            Eyebrow: "Confirme seu e-mail",
            Titulo: "Falta pouco para entrar em campo",
            Texto: $"{Saudacao(usuario)} Para ativar sua conta no FutMoleque, confirme seu e-mail no botão abaixo.",
            RotuloDoBotao: "Confirmar e-mail",
            Link: Link("confirmar-email", usuario.Email!, token),
            Aviso: "O link vale 24 horas. Se você não criou a conta, ignore este e-mail.");
        await EnviarAsync(usuario, "Confirme seu e-mail no FutMoleque", conteudo, cancelamento);
    }

    public async Task EnviarRecuperacaoDeSenhaAsync(Usuario usuario, CancellationToken cancelamento)
    {
        var token = await usuarios.GeneratePasswordResetTokenAsync(usuario);
        var conteudo = new ConteudoDoEmail(
            Eyebrow: "Nova senha",
            Titulo: "Bora criar uma senha nova",
            Texto: $"{Saudacao(usuario)} Recebemos um pedido para trocar a senha da sua conta no FutMoleque. Crie a nova no botão abaixo.",
            RotuloDoBotao: "Criar nova senha",
            Link: Link("redefinir-senha", usuario.Email!, token),
            Aviso: "O link vale 24 horas e serve uma vez. Se você não pediu, ignore este e-mail: sua senha continua a mesma.");
        await EnviarAsync(usuario, "Crie uma nova senha no FutMoleque", conteudo, cancelamento);
    }

    private static string Saudacao(Usuario usuario) => usuario.Apelido is null ? "Olá!" : $"Olá, {usuario.Apelido}!";

    private Task EnviarAsync(Usuario usuario, string assunto, ConteudoDoEmail conteudo, CancellationToken cancelamento) =>
        enviador.EnviarAsync(LayoutDoEmail.Montar(usuario.Email!, assunto, conteudo, urlDoEscudo), cancelamento);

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

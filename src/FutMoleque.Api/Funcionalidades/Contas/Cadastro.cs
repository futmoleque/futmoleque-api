using FutMoleque.Api.Infra.Email;
using Microsoft.AspNetCore.Identity;

namespace FutMoleque.Api.Funcionalidades.Contas;

public static class Cadastro
{
    /// <summary>
    /// Responde 202 sem corpo com e-mail novo ou já cadastrado, para ninguém descobrir quem tem conta.
    /// Quem já tem conta recebe a confirmação de novo (se ainda não confirmou) ou um aviso de que já tem conta.
    /// </summary>
    public static async Task<IResult> Cadastrar(
        CadastroRequisicao requisicao, UserManager<Usuario> usuarios, EmailsDeConta emails, CancellationToken cancelamento)
    {
        var usuario = new Usuario { Email = requisicao.Email, UserName = requisicao.Email };
        // O Identity confere a senha antes do e-mail repetido: senha fraca dá 400 com ou sem conta.
        var resultado = await usuarios.CreateAsync(usuario, requisicao.Senha);

        if (resultado.Errors.Any(erro => erro.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            await AvisarQuemJaTemContaAsync(requisicao.Email, usuarios, emails, cancelamento);
            return TypedResults.Accepted((string?)null);
        }
        if (!resultado.Succeeded)
            return ErrosDeConta.ComoValidacao(resultado, "senha");

        try
        {
            await emails.EnviarConfirmacaoAsync(usuario, cancelamento);
        }
        catch (EmailIndisponivelException)
        {
            // Sem o e-mail a conta não teria como ser confirmada: desfaz para a pessoa tentar de novo depois.
            await usuarios.DeleteAsync(usuario);
            throw;
        }

        return TypedResults.Accepted((string?)null);
    }

    private static async Task AvisarQuemJaTemContaAsync(
        string email, UserManager<Usuario> usuarios, EmailsDeConta emails, CancellationToken cancelamento)
    {
        var existente = await usuarios.FindByEmailAsync(email);
        if (existente is null)
            return;
        if (existente.EmailConfirmed)
            await emails.EnviarAvisoDeContaExistenteAsync(existente, cancelamento);
        else
            await emails.EnviarConfirmacaoAsync(existente, cancelamento);
    }

    public static async Task<IResult> ConfirmarEmail(ConfirmarEmailRequisicao requisicao, UserManager<Usuario> usuarios)
    {
        var usuario = await usuarios.FindByEmailAsync(requisicao.Email);
        var token = EmailsDeConta.DecodificarToken(requisicao.Token);
        if (usuario is null || token is null)
            return ErrosDeConta.TokenInvalido();

        var resultado = await usuarios.ConfirmEmailAsync(usuario, token);
        return resultado.Succeeded ? TypedResults.NoContent() : ErrosDeConta.TokenInvalido();
    }

    public static async Task<IResult> ReenviarConfirmacao(
        ReenviarConfirmacaoRequisicao requisicao, UserManager<Usuario> usuarios, EmailsDeConta emails, CancellationToken cancelamento)
    {
        var usuario = await usuarios.FindByEmailAsync(requisicao.Email);
        if (usuario is { EmailConfirmed: false })
            await emails.EnviarConfirmacaoAsync(usuario, cancelamento);

        return TypedResults.Accepted((string?)null);
    }
}

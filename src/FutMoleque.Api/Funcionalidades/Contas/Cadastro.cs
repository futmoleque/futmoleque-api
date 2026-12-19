using FutMoleque.Api.Infra.Email;
using Microsoft.AspNetCore.Identity;

namespace FutMoleque.Api.Funcionalidades.Contas;

public static class Cadastro
{
    public static async Task<IResult> Cadastrar(
        CadastroRequisicao requisicao, UserManager<Usuario> usuarios, EmailsDeConta emails, CancellationToken cancelamento)
    {
        var usuario = new Usuario { Nome = requisicao.Nome.Trim(), Email = requisicao.Email, UserName = requisicao.Email };
        var resultado = await usuarios.CreateAsync(usuario, requisicao.Senha);

        if (resultado.Errors.Any(erro => erro.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName)))
            return ErrosDeConta.EmailJaCadastrado();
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

        return TypedResults.Created("/contas/perfil", usuario.ComoPerfil());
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

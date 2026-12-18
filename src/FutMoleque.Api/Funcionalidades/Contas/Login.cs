using Microsoft.AspNetCore.Identity;

namespace FutMoleque.Api.Funcionalidades.Contas;

public static class Login
{
    /// <summary>Confere a senha antes de dizer que o e-mail não foi confirmado, para não expor quem tem conta.</summary>
    public static async Task<IResult> Entrar(LoginRequisicao requisicao, UserManager<Usuario> usuarios, EmissorDeJwt emissor)
    {
        var usuario = await usuarios.FindByEmailAsync(requisicao.Email);
        if (usuario is null)
            return ErrosDeConta.CredenciaisInvalidas();
        if (await usuarios.IsLockedOutAsync(usuario))
            return ErrosDeConta.MuitasTentativas();

        if (!await usuarios.CheckPasswordAsync(usuario, requisicao.Senha))
        {
            await usuarios.AccessFailedAsync(usuario);
            return await usuarios.IsLockedOutAsync(usuario) ? ErrosDeConta.MuitasTentativas() : ErrosDeConta.CredenciaisInvalidas();
        }

        await usuarios.ResetAccessFailedCountAsync(usuario);
        if (!usuario.EmailConfirmed)
            return ErrosDeConta.EmailNaoConfirmado();

        return TypedResults.Ok(emissor.Emitir(usuario));
    }
}

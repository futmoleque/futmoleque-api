using Microsoft.AspNetCore.Identity;

namespace FutMoleque.Api.Funcionalidades.Contas;

public static class Senha
{
    public static async Task<IResult> Recuperar(
        RecuperarSenhaRequisicao requisicao, UserManager<Usuario> usuarios, EmailsDeConta emails, CancellationToken cancelamento)
    {
        var usuario = await usuarios.FindByEmailAsync(requisicao.Email);
        if (usuario is not null)
            await emails.EnviarRecuperacaoDeSenhaAsync(usuario, cancelamento);

        return TypedResults.Accepted((string?)null);
    }

    public static async Task<IResult> Redefinir(RedefinirSenhaRequisicao requisicao, UserManager<Usuario> usuarios)
    {
        var usuario = await usuarios.FindByEmailAsync(requisicao.Email);
        var token = EmailsDeConta.DecodificarToken(requisicao.Token);
        if (usuario is null || token is null)
            return ErrosDeConta.TokenInvalido();

        var resultado = await usuarios.ResetPasswordAsync(usuario, token, requisicao.NovaSenha);
        return resultado.Succeeded ? TypedResults.NoContent() : ErrosDeConta.ComoValidacao(resultado, "novaSenha");
    }
}

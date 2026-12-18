using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.JsonWebTokens;

namespace FutMoleque.Api.Funcionalidades.Contas;

public static class Perfil
{
    public static async Task<IResult> Obter(ClaimsPrincipal logado, UserManager<Usuario> usuarios)
    {
        var usuario = await BuscarAsync(logado, usuarios);
        return usuario is null ? TypedResults.Unauthorized() : TypedResults.Ok(usuario.ComoPerfil());
    }

    public static async Task<IResult> Atualizar(AtualizarPerfilRequisicao requisicao, ClaimsPrincipal logado, UserManager<Usuario> usuarios)
    {
        var usuario = await BuscarAsync(logado, usuarios);
        if (usuario is null)
            return TypedResults.Unauthorized();

        usuario.Nome = requisicao.Nome.Trim();
        var resultado = await usuarios.UpdateAsync(usuario);
        return resultado.Succeeded ? TypedResults.Ok(usuario.ComoPerfil()) : ErrosDeConta.ComoValidacao(resultado, "senha");
    }

    private static async Task<Usuario?> BuscarAsync(ClaimsPrincipal logado, UserManager<Usuario> usuarios) =>
        logado.FindFirstValue(JwtRegisteredClaimNames.Sub) is { } id ? await usuarios.FindByIdAsync(id) : null;
}

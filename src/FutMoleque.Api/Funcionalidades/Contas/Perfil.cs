using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.JsonWebTokens;

namespace FutMoleque.Api.Funcionalidades.Contas;

/// <summary>Perfil de quem está logado e os passos do cadastro completo (SCRUM-27).</summary>
public static class Perfil
{
    public static async Task<IResult> Obter(ClaimsPrincipal logado, UserManager<Usuario> usuarios)
    {
        var usuario = await BuscarAsync(logado, usuarios);
        return usuario is null ? TypedResults.Unauthorized() : TypedResults.Ok(usuario.ComoPerfil());
    }

    public static Task<IResult> SalvarDados(DadosPessoais dados, ClaimsPrincipal logado, UserManager<Usuario> usuarios) =>
        AlterarAsync(logado, usuarios, usuario => usuario.Salvar(dados));

    public static Task<IResult> SalvarPosicoes(Posicoes posicoes, ClaimsPrincipal logado, UserManager<Usuario> usuarios) =>
        AlterarAsync(logado, usuarios, usuario => usuario.Salvar(posicoes));

    private static async Task<IResult> AlterarAsync(ClaimsPrincipal logado, UserManager<Usuario> usuarios, Action<Usuario> alterar)
    {
        var usuario = await BuscarAsync(logado, usuarios);
        if (usuario is null)
            return TypedResults.Unauthorized();

        alterar(usuario);
        var resultado = await usuarios.UpdateAsync(usuario);
        return resultado.Succeeded ? TypedResults.Ok(usuario.ComoPerfil()) : ErrosDeConta.ComoValidacao(resultado, "senha");
    }

    private static async Task<Usuario?> BuscarAsync(ClaimsPrincipal logado, UserManager<Usuario> usuarios) =>
        logado.FindFirstValue(JwtRegisteredClaimNames.Sub) is { } id ? await usuarios.FindByIdAsync(id) : null;
}

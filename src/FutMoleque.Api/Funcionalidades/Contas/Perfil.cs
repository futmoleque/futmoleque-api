using System.Security.Claims;
using FutMoleque.Api.Funcionalidades.Jogos;
using FutMoleque.Api.Infra.Banco;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;

namespace FutMoleque.Api.Funcionalidades.Contas;

/// <summary>Perfil de quem está logado e os 4 passos do cadastro completo (SCRUM-27 e SCRUM-29).</summary>
public static class Perfil
{
    public static async Task<IResult> Obter(ClaimsPrincipal logado, FutMolequeDb db, TimeProvider relogio)
    {
        var usuario = await BuscarAsync(logado, db);
        return usuario is null ? TypedResults.Unauthorized() : await RespostaAsync(usuario, db, relogio);
    }

    public static async Task<IResult> SalvarDados(DadosPessoais dados, ClaimsPrincipal logado, UserManager<Usuario> usuarios, FutMolequeDb db, TimeProvider relogio)
    {
        var cidade = await db.Cidades.Include(c => c.Estado).FirstOrDefaultAsync(c => c.Id == dados.CidadeId);
        if (cidade is null || cidade.Estado.Uf != dados.Uf)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["cidadeId"] = ["Escolha uma cidade da UF escolhida."] });
        if (await ApelidoEmUsoAsync(dados.Apelido, logado, db))
            return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["apelido"] = ["Esse apelido já está em uso."] });

        return await AlterarAsync(logado, usuarios, db, relogio, usuario => usuario.Salvar(dados, cidade));
    }

    public static Task<IResult> SalvarPe(PeDoJogador pe, ClaimsPrincipal logado, UserManager<Usuario> usuarios, FutMolequeDb db, TimeProvider relogio) =>
        AlterarAsync(logado, usuarios, db, relogio, usuario => usuario.Salvar(pe));

    public static Task<IResult> SalvarPosicoes(Posicoes posicoes, ClaimsPrincipal logado, UserManager<Usuario> usuarios, FutMolequeDb db, TimeProvider relogio) =>
        AlterarAsync(logado, usuarios, db, relogio, usuario => usuario.Salvar(posicoes));

    public static Task<IResult> SalvarAtributos(Atributos atributos, ClaimsPrincipal logado, UserManager<Usuario> usuarios, FutMolequeDb db, TimeProvider relogio) =>
        AlterarAsync(logado, usuarios, db, relogio, usuario => usuario.Salvar(atributos));

    private static async Task<IResult> AlterarAsync(ClaimsPrincipal logado, UserManager<Usuario> usuarios, FutMolequeDb db, TimeProvider relogio, Action<Usuario> alterar)
    {
        var usuario = await BuscarAsync(logado, db);
        if (usuario is null)
            return TypedResults.Unauthorized();

        alterar(usuario);
        var resultado = await usuarios.UpdateAsync(usuario);
        return resultado.Succeeded ? await RespostaAsync(usuario, db, relogio) : ErrosDeConta.ComoValidacao(resultado, "senha");
    }

    /// <summary>O perfil, com as partidas jogadas até agora na cartinha.</summary>
    internal static async Task<IResult> RespostaAsync(Usuario usuario, FutMolequeDb db, TimeProvider relogio) =>
        TypedResults.Ok(usuario.ComoPerfil(await PartidasJogadas.DoJogadorAsync(db, usuario.Id, relogio.GetUtcNow())));

    /// <summary>Quem está logado, com a cidade e o estado para montar o perfil.</summary>
    internal static async Task<Usuario?> BuscarAsync(ClaimsPrincipal logado, FutMolequeDb db) =>
        IdDe(logado) is { } id
            ? await db.Users.Include(u => u.Cidade).ThenInclude(c => c!.Estado).FirstOrDefaultAsync(u => u.Id == id)
            : null;

    /// <summary>Id de quem está logado, do claim sub do JWT.</summary>
    /// <summary>Outro jogador já tem esse apelido (sem diferenciar maiúsculas e minúsculas)? O índice único garante de novo no banco.</summary>
    private static async Task<bool> ApelidoEmUsoAsync(string? apelido, ClaimsPrincipal logado, FutMolequeDb db)
    {
        var normalizado = Usuario.NormalizarApelido(apelido);
        var id = IdDe(logado);
        return normalizado is not null && await db.Users.AnyAsync(u => u.ApelidoNormalizado == normalizado && u.Id != id);
    }

    internal static Guid? IdDe(ClaimsPrincipal logado) =>
        Guid.TryParse(logado.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id) ? id : null;
}

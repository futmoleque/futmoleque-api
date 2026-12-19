using System.Security.Claims;
using FutMoleque.Api.Infra;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FutMoleque.Api.Funcionalidades.Contas;

/// <summary>Emite o JWT no formato de docs/contrato-contas.md: no login e, renovado, a cada resposta de sucesso.</summary>
public class EmissorDeJwt(JwtOpcoes opcoes, TimeProvider relogio)
{
    private readonly JsonWebTokenHandler manipulador = new();

    public LoginResposta Emitir(Usuario usuario) =>
        Criar(usuario.Id.ToString(), usuario.Email!, usuario.NomeDeExibicao);

    /// <summary>Token novo, com a validade cheia, para quem já está logado (mesmo sub, e-mail e nome).</summary>
    public LoginResposta Renovar(ClaimsPrincipal logado) => Criar(
        logado.FindFirstValue(JwtRegisteredClaimNames.Sub)!,
        logado.FindFirstValue(JwtRegisteredClaimNames.Email)!,
        logado.FindFirstValue(JwtRegisteredClaimNames.Name)!);

    private LoginResposta Criar(string id, string email, string nome)
    {
        var agora = relogio.GetUtcNow();
        var expiraEm = agora.AddMinutes(opcoes.MinutosDeValidade);
        var token = manipulador.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = opcoes.Emissor,
            Audience = opcoes.Publico,
            IssuedAt = agora.UtcDateTime,
            NotBefore = agora.UtcDateTime,
            Expires = expiraEm.UtcDateTime,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = id,
                [JwtRegisteredClaimNames.Email] = email,
                [JwtRegisteredClaimNames.Name] = nome,
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString(),
            },
            SigningCredentials = new SigningCredentials(opcoes.ChaveDeAssinatura(), SecurityAlgorithms.HmacSha256),
        });
        return new LoginResposta(token, expiraEm);
    }
}

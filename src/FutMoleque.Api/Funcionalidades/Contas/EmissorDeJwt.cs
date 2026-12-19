using FutMoleque.Api.Infra;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FutMoleque.Api.Funcionalidades.Contas;

/// <summary>Emite o JWT no formato de docs/contrato-contas.md.</summary>
public class EmissorDeJwt(JwtOpcoes opcoes, TimeProvider relogio)
{
    private readonly JsonWebTokenHandler manipulador = new();

    public LoginResposta Emitir(Usuario usuario)
    {
        var agora = relogio.GetUtcNow();
        var expiraEm = agora.AddHours(opcoes.HorasDeValidade);
        var token = manipulador.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = opcoes.Emissor,
            Audience = opcoes.Publico,
            IssuedAt = agora.UtcDateTime,
            NotBefore = agora.UtcDateTime,
            Expires = expiraEm.UtcDateTime,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = usuario.Id.ToString(),
                [JwtRegisteredClaimNames.Email] = usuario.Email!,
                [JwtRegisteredClaimNames.Name] = usuario.NomeDeExibicao,
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString(),
            },
            SigningCredentials = new SigningCredentials(opcoes.ChaveDeAssinatura(), SecurityAlgorithms.HmacSha256),
        });
        return new LoginResposta(token, expiraEm);
    }
}

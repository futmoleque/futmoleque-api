using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace FutMoleque.Api.Infra;

/// <summary>Configuração do JWT (seção "Jwt"). A chave vem de user-secrets ou da variável Jwt__Chave.</summary>
public class JwtOpcoes
{
    public const string Secao = "Jwt";

    [Required] public string Emissor { get; set; } = "";
    [Required] public string Publico { get; set; } = "";
    [Required, MinLength(32)] public string Chave { get; set; } = "";
    [Range(5, 1440)] public int MinutosDeValidade { get; set; } = 60;

    public SymmetricSecurityKey ChaveDeAssinatura() => new(Encoding.UTF8.GetBytes(Chave));
}

public static class AutenticacaoJwt
{
    public static IServiceCollection AddAutenticacaoJwt(this IServiceCollection services, IConfiguration configuracao)
    {
        var opcoes = configuracao.GetSection(JwtOpcoes.Secao).Get<JwtOpcoes>() ?? new JwtOpcoes();
        Validator.ValidateObject(opcoes, new ValidationContext(opcoes), validateAllProperties: true);
        services.AddSingleton(opcoes);

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(jwt =>
            {
                jwt.MapInboundClaims = false;
                jwt.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = opcoes.Emissor,
                    ValidAudience = opcoes.Publico,
                    IssuerSigningKey = opcoes.ChaveDeAssinatura(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = "name",
                    ClockSkew = TimeSpan.FromMinutes(1),
                };
            });
        services.AddAuthorization();
        return services;
    }
}

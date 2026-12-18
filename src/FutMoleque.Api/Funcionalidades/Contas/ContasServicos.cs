using FutMoleque.Api.Infra.Banco;
using Microsoft.AspNetCore.Identity;

namespace FutMoleque.Api.Funcionalidades.Contas;

public static class ContasServicos
{
    public static IServiceCollection AddContas(this IServiceCollection services)
    {
        services.AddIdentityCore<Usuario>(opcoes =>
            {
                opcoes.User.RequireUniqueEmail = true;
                opcoes.SignIn.RequireConfirmedEmail = true;
                opcoes.Password.RequiredLength = 8;
                opcoes.Password.RequireDigit = true;
                opcoes.Password.RequireLowercase = true;
                opcoes.Password.RequireUppercase = false;
                opcoes.Password.RequireNonAlphanumeric = false;
                opcoes.Lockout.MaxFailedAccessAttempts = 5;
                opcoes.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
            })
            .AddEntityFrameworkStores<FutMolequeDb>()
            .AddErrorDescriber<ErrosDoIdentityEmPortugues>()
            .AddDefaultTokenProviders();
        services.Configure<DataProtectionTokenProviderOptions>(opcoes => opcoes.TokenLifespan = TimeSpan.FromHours(24));
        services.AddDataProtection();

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<EmissorDeJwt>();
        services.AddScoped<EmailsDeConta>();
        return services;
    }
}

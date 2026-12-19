namespace FutMoleque.Api.Infra.Email;

public static class EmailServicos
{
    public const string EnderecoBrevo = "https://api.brevo.com/";

    /// <summary>Com Email:ChaveBrevo envia pelo Brevo; sem ela, grava os e-mails no log.</summary>
    public static IServiceCollection AddEnvioDeEmail(this IServiceCollection services, IConfiguration configuracao)
    {
        var opcoes = configuracao.GetSection(EmailOpcoes.Secao).Get<EmailOpcoes>() ?? new EmailOpcoes();

        if (string.IsNullOrWhiteSpace(opcoes.ChaveBrevo))
            return services.AddSingleton<IEnviadorDeEmail, EnviadorDeEmailEmLog>();

        if (string.IsNullOrWhiteSpace(opcoes.Remetente))
            throw new InvalidOperationException("Configure Email:Remetente com o e-mail de remetente verificado no Brevo.");

        services.AddSingleton(opcoes);
        services.AddHttpClient<IEnviadorDeEmail, EnviadorDeEmailBrevo>(http =>
        {
            http.BaseAddress = new Uri(EnderecoBrevo);
            http.DefaultRequestHeaders.Add("api-key", opcoes.ChaveBrevo);
        });
        return services;
    }
}

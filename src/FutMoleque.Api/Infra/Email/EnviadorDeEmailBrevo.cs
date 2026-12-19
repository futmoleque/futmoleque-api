namespace FutMoleque.Api.Infra.Email;

/// <summary>Configuração da seção "Email". Sem ChaveBrevo, os e-mails vão só para o log.</summary>
public record EmailOpcoes
{
    public const string Secao = "Email";

    public string? ChaveBrevo { get; init; }
    public string Remetente { get; init; } = "";
    public string NomeRemetente { get; init; } = "FutMoleque";
}

/// <summary>
/// Envia pela API transacional do Brevo (POST /v3/smtp/email).
/// Se o Brevo recusar, registra o erro e não derruba a requisição: a conta já foi criada
/// e a pessoa pode pedir o reenvio.
/// </summary>
public class EnviadorDeEmailBrevo(HttpClient http, EmailOpcoes opcoes, ILogger<EnviadorDeEmailBrevo> log) : IEnviadorDeEmail
{
    public async Task EnviarAsync(Email email, CancellationToken cancelamento)
    {
        var corpo = new
        {
            sender = new { name = opcoes.NomeRemetente, email = opcoes.Remetente },
            to = new[] { new { email = email.Para } },
            subject = email.Assunto,
            textContent = email.Texto,
        };

        try
        {
            using var resposta = await http.PostAsJsonAsync("v3/smtp/email", corpo, cancelamento);
            if (!resposta.IsSuccessStatusCode)
                log.LogError("O Brevo recusou o e-mail para {Para}: {Status} {Erro}",
                    email.Para, (int)resposta.StatusCode, await resposta.Content.ReadAsStringAsync(cancelamento));
        }
        catch (HttpRequestException erro)
        {
            log.LogError(erro, "Falha ao falar com o Brevo para enviar o e-mail para {Para}", email.Para);
        }
    }
}

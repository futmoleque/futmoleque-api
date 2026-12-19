namespace FutMoleque.Api.Infra.Email;

/// <summary>Configuração da seção "Email". Sem ChaveBrevo, os e-mails vão só para o log.</summary>
public record EmailOpcoes
{
    public const string Secao = "Email";

    public string? ChaveBrevo { get; init; }
    public string Remetente { get; init; } = "";
    public string NomeRemetente { get; init; } = "FutMoleque";

    /// <summary>URL pública (absoluta) do escudo no topo do e-mail. Sem ela, vai só o nome da marca.</summary>
    public string? UrlDoEscudo { get; init; }

    /// <summary>Teto de envios em 24 h, abaixo dos 300 por dia do plano grátis do Brevo.</summary>
    public int LimiteDiario { get; init; } = 280;
}

/// <summary>
/// Envia pela API transacional do Brevo (POST /v3/smtp/email), só se houver cota (ver CotaDeEmail).
/// Sem cota, ou se o Brevo recusar, lança EmailIndisponivelException: a pessoa recebe 503 com a
/// mensagem de instabilidade e o motivo real fica no log para o administrador.
/// </summary>
public class EnviadorDeEmailBrevo(HttpClient http, EmailOpcoes opcoes, ICotaDeEmail cota, ILogger<EnviadorDeEmailBrevo> log)
    : IEnviadorDeEmail
{
    public async Task EnviarAsync(Email email, CancellationToken cancelamento)
    {
        if (!await cota.ReservarAsync(cancelamento))
        {
            log.LogError("Teto de {Limite} e-mails em 24 h atingido: o e-mail para {Para} não foi enviado.", opcoes.LimiteDiario, email.Para);
            throw new EmailIndisponivelException("Teto diário de e-mails atingido.");
        }

        var corpo = new
        {
            sender = new { name = opcoes.NomeRemetente, email = opcoes.Remetente },
            to = new[] { new { email = email.Para } },
            subject = email.Assunto,
            textContent = email.Texto,
            htmlContent = email.Html,
        };

        try
        {
            using var resposta = await http.PostAsJsonAsync("v3/smtp/email", corpo, cancelamento);
            if (resposta.IsSuccessStatusCode)
                return;

            log.LogError("O Brevo recusou o e-mail para {Para}: {Status} {Erro}",
                email.Para, (int)resposta.StatusCode, await resposta.Content.ReadAsStringAsync(cancelamento));
            throw new EmailIndisponivelException($"O Brevo recusou o e-mail ({(int)resposta.StatusCode}).");
        }
        catch (HttpRequestException erro)
        {
            log.LogError(erro, "Falha ao falar com o Brevo para enviar o e-mail para {Para}", email.Para);
            throw new EmailIndisponivelException("O Brevo não respondeu.");
        }
    }
}

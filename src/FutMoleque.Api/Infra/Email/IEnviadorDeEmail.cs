namespace FutMoleque.Api.Infra.Email;

/// <summary>Um e-mail em texto puro e em HTML; quem não lê HTML recebe o texto.</summary>
public record Email(string Para, string Assunto, string Texto, string Html);

/// <summary>Envia e-mails. Trocar o provedor é trocar só a implementação registrada no Program.</summary>
public interface IEnviadorDeEmail
{
    Task EnviarAsync(Email email, CancellationToken cancelamento);
}

/// <summary>Para desenvolvimento: em vez de enviar, grava o e-mail no log.</summary>
public class EnviadorDeEmailEmLog(ILogger<EnviadorDeEmailEmLog> log) : IEnviadorDeEmail
{
    public Task EnviarAsync(Email email, CancellationToken cancelamento)
    {
        log.LogInformation("E-mail (não enviado, só no log) para {Para}: {Assunto}\n{Texto}", email.Para, email.Assunto, email.Texto);
        return Task.CompletedTask;
    }
}

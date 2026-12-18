namespace FutMoleque.Api.Infra.Email;

public record Email(string Para, string Assunto, string Texto);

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

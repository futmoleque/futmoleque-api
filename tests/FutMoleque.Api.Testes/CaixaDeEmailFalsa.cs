using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using FutMoleque.Api.Infra.Email;

namespace FutMoleque.Api.Testes;

/// <summary>Guarda os e-mails em memória para os testes lerem o token do link.</summary>
public partial class CaixaDeEmailFalsa : IEnviadorDeEmail
{
    private readonly ConcurrentQueue<Email> enviados = new();

    /// <summary>Simula o provedor sem cota ou fora do ar.</summary>
    public bool Indisponivel { get; set; }

    public Task EnviarAsync(Email email, CancellationToken cancelamento)
    {
        if (Indisponivel)
            throw new EmailIndisponivelException("Caixa de teste indisponível.");
        enviados.Enqueue(email);
        return Task.CompletedTask;
    }

    public IReadOnlyList<Email> Para(string endereco) => enviados.Where(email => email.Para == endereco).ToList();

    public string TokenDoUltimoEmail(string endereco) => TokenNoLink().Match(Para(endereco)[^1].Texto).Groups[1].Value;

    [GeneratedRegex(@"[?&]token=([A-Za-z0-9_-]+)")]
    private static partial Regex TokenNoLink();
}

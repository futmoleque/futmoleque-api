using FutMoleque.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Infra.Email;

/// <summary>Cada e-mail entregue ao provedor, para contar os envios das últimas 24 h.</summary>
public class EmailEnviado
{
    public long Id { get; set; }
    public DateTimeOffset EnviadoEm { get; set; }
}

/// <summary>Teto de envios: garante que o provedor nunca passe do plano grátis.</summary>
public interface ICotaDeEmail
{
    /// <summary>Reserva um envio. Falso quando o teto das últimas 24 h já foi atingido.</summary>
    Task<bool> ReservarAsync(CancellationToken cancelamento);
}

/// <summary>
/// Conta os envios numa janela móvel de 24 h, então nunca passa do teto em nenhum dia,
/// seja qual for o fuso em que o provedor zera a conta. Uma trava do Postgres evita que
/// dois envios ao mesmo tempo passem juntos do teto.
/// </summary>
public class CotaDeEmailNoBanco(FutMolequeDb db, EmailOpcoes opcoes) : ICotaDeEmail
{
    private const long ChaveDaTrava = 24_2026_12_18;

    public async Task<bool> ReservarAsync(CancellationToken cancelamento)
    {
        var agora = DateTimeOffset.UtcNow;
        await using var transacao = await db.Database.BeginTransactionAsync(cancelamento);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({ChaveDaTrava})", cancelamento);

        var enviados = await db.EmailsEnviados.CountAsync(e => e.EnviadoEm > agora.AddDays(-1), cancelamento);
        if (enviados >= opcoes.LimiteDiario)
            return false;

        await db.EmailsEnviados.Where(e => e.EnviadoEm < agora.AddDays(-2)).ExecuteDeleteAsync(cancelamento);
        db.EmailsEnviados.Add(new EmailEnviado { EnviadoEm = agora });
        await db.SaveChangesAsync(cancelamento);
        await transacao.CommitAsync(cancelamento);
        return true;
    }
}

using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Infra.Email;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Infra.Banco;

public class FutMolequeDb(DbContextOptions<FutMolequeDb> opcoes) : IdentityUserContext<Usuario, Guid>(opcoes)
{
    public DbSet<EmailEnviado> EmailsEnviados => Set<EmailEnviado>();

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        base.OnModelCreating(modelo);

        modelo.Entity<Usuario>(usuario =>
        {
            usuario.ToTable("usuario");
            usuario.Property(u => u.Nome).HasMaxLength(80).IsRequired();
        });
        modelo.Entity<IdentityUserClaim<Guid>>().ToTable("usuario_claim");
        modelo.Entity<IdentityUserLogin<Guid>>().ToTable("usuario_login");
        modelo.Entity<IdentityUserToken<Guid>>().ToTable("usuario_token");
        modelo.Entity<EmailEnviado>(enviado =>
        {
            enviado.ToTable("email_enviado");
            enviado.HasIndex(e => e.EnviadoEm);
        });

        NomesDoBanco.Aplicar(modelo);
    }
}

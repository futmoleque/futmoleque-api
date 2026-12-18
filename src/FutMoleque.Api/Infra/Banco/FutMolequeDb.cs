using FutMoleque.Api.Funcionalidades.Contas;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Infra.Banco;

public class FutMolequeDb(DbContextOptions<FutMolequeDb> opcoes) : IdentityUserContext<Usuario, Guid>(opcoes)
{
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

        NomesDoBanco.Aplicar(modelo);
    }
}

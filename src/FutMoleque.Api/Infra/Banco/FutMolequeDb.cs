using FutMoleque.Api.Funcionalidades.Contas;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Infra.Banco;

public class FutMolequeDb(DbContextOptions<FutMolequeDb> opcoes) : IdentityUserContext<Usuario, Guid>(opcoes)
{
    protected override void OnModelCreating(ModelBuilder modelo)
    {
        base.OnModelCreating(modelo);
        modelo.Entity<Usuario>().Property(u => u.Nome).HasMaxLength(80).IsRequired();
    }
}

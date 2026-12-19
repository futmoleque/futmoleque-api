using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Funcionalidades.Localidades;
using FutMoleque.Api.Infra.Email;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FutMoleque.Api.Infra.Banco;

public class FutMolequeDb(DbContextOptions<FutMolequeDb> opcoes)
    : IdentityUserContext<Usuario, Guid>(opcoes), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    public DbSet<EmailEnviado> EmailsEnviados => Set<EmailEnviado>();
    public DbSet<Estado> Estados => Set<Estado>();
    public DbSet<Cidade> Cidades => Set<Cidade>();
    public DbSet<FotoDoUsuario> FotosDosUsuarios => Set<FotoDoUsuario>();

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        base.OnModelCreating(modelo);

        modelo.Entity<Usuario>(usuario =>
        {
            usuario.ToTable("usuario");
            usuario.Property(u => u.Nome).HasMaxLength(100);
            usuario.Property(u => u.Apelido).HasMaxLength(20);
            usuario.Property(u => u.ApelidoNormalizado).HasMaxLength(20);
            usuario.HasIndex(u => u.ApelidoNormalizado).IsUnique();
            usuario.Property(u => u.Celular).HasMaxLength(11);
            usuario.HasOne(u => u.Cidade).WithMany().HasForeignKey(u => u.CidadeId).OnDelete(DeleteBehavior.Restrict);
            usuario.Property(u => u.PeDominante).HasConversion<string>().HasMaxLength(10);
            usuario.Property(u => u.PosicaoPrincipal).HasConversion<string>().HasMaxLength(3);
            usuario.Property(u => u.PosicaoSecundaria).HasConversion<string>().HasMaxLength(3);
        });
        modelo.Entity<FotoDoUsuario>(foto =>
        {
            foto.ToTable("usuario_foto");
            foto.HasKey(f => f.UsuarioId);
            foto.Property(f => f.Tipo).HasMaxLength(20);
            foto.HasOne<Usuario>().WithOne().HasForeignKey<FotoDoUsuario>(f => f.UsuarioId).OnDelete(DeleteBehavior.Cascade);
        });
        modelo.Entity<IdentityUserClaim<Guid>>().ToTable("usuario_claim");
        modelo.Entity<IdentityUserLogin<Guid>>().ToTable("usuario_login");
        modelo.Entity<IdentityUserToken<Guid>>().ToTable("usuario_token");
        modelo.Entity<EmailEnviado>(enviado =>
        {
            enviado.ToTable("email_enviado");
            enviado.HasIndex(e => e.EnviadoEm);
        });

        modelo.Entity<Estado>(estado =>
        {
            estado.ToTable("estado");
            estado.Property(e => e.Id).ValueGeneratedNever();
            estado.Property(e => e.Uf).HasMaxLength(2);
            estado.Property(e => e.Nome).HasMaxLength(30);
            estado.HasIndex(e => e.Uf).IsUnique();
        });
        modelo.Entity<Cidade>(cidade =>
        {
            cidade.ToTable("cidade");
            cidade.Property(c => c.Id).ValueGeneratedNever();
            cidade.Property(c => c.Nome).HasMaxLength(60);
            cidade.HasOne(c => c.Estado).WithMany().HasForeignKey(c => c.EstadoId).OnDelete(DeleteBehavior.Restrict);
        });

        modelo.Entity<DataProtectionKey>().ToTable("chave_protecao_dados");

        NomesDoBanco.Aplicar(modelo);
    }
}

using FutMoleque.Api.Funcionalidades.Contas;
using FutMoleque.Api.Funcionalidades.Jogos;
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
    public DbSet<Mensal> Mensais => Set<Mensal>();
    public DbSet<Jogo> Jogos => Set<Jogo>();
    public DbSet<DiaSemana> DiasDaSemana => Set<DiaSemana>();
    public DbSet<EstatisticaDoJogo> EstatisticasDosJogos => Set<EstatisticaDoJogo>();
    public DbSet<NotaDoJogo> NotasDosJogos => Set<NotaDoJogo>();
    public DbSet<ExperienciaDoJogo> ExperienciasDosJogos => Set<ExperienciaDoJogo>();
    public DbSet<Solicitacao> Solicitacoes => Set<Solicitacao>();
    public DbSet<AvaliacaoEnviada> AvaliacoesEnviadas => Set<AvaliacaoEnviada>();

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        base.OnModelCreating(modelo);

        modelo.Entity<Usuario>(usuario =>
        {
            usuario.ToTable("usuario", tabela => tabela.HasCheckConstraint("ck_usuario_sem_conta",
                "num_nonnulls(mensal_de_origem_id, jogo_de_origem_id) = sem_conta::int AND (NOT sem_conta OR (email IS NULL AND senha_hash IS NULL AND nome IS NOT NULL))"));
            usuario.HasOne<Mensal>().WithMany().HasForeignKey(u => u.MensalDeOrigemId).OnDelete(DeleteBehavior.Cascade);
            usuario.HasOne<Jogo>().WithMany().HasForeignKey(u => u.JogoDeOrigemId).OnDelete(DeleteBehavior.Cascade);
            // Sem conta: o mesmo nome na mesma pelada é a mesma pessoa.
            usuario.HasIndex(u => new { u.MensalDeOrigemId, u.NomeNormalizado }).IsUnique();
            usuario.HasIndex(u => new { u.JogoDeOrigemId, u.NomeNormalizado }).IsUnique();
            usuario.Property(u => u.Nome).HasMaxLength(100);
            usuario.Property(u => u.Apelido).HasMaxLength(20);
            usuario.Property(u => u.ApelidoNormalizado).HasMaxLength(20);
            usuario.HasIndex(u => u.ApelidoNormalizado).IsUnique();
            usuario.Property(u => u.NomeNormalizado).HasMaxLength(100).HasComputedColumnSql(NomeSemAcento, stored: true);
            usuario.Property(u => u.NomeNaCarta).HasConversion<string>().HasMaxLength(10);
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

        ConfigurarJogos(modelo);

        DatasDoRegistro.Aplicar(modelo);
        NomesDoBanco.Aplicar(modelo);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        DatasDoRegistro.Preencher(ChangeTracker, DateTimeOffset.UtcNow);
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        DatasDoRegistro.Preencher(ChangeTracker, DateTimeOffset.UtcNow);
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>Mensais e jogos (plano em docs/plano-jogos.md da pasta do projeto). Enums guardados como texto.</summary>
    private static void ConfigurarJogos(ModelBuilder modelo)
    {
        modelo.Entity<Mensal>(mensal =>
        {
            mensal.ToTable("mensal");
            CaracteristicasDoJogo(mensal);
            mensal.Property(m => m.PrecoMensal).HasPrecision(6, 2);
            mensal.Property(m => m.Fuso).HasMaxLength(40);
            mensal.Property(m => m.CodigoConvite).HasMaxLength(8);
            mensal.HasIndex(m => m.CodigoConvite).IsUnique();
            mensal.Ignore(m => m.FusoHorario);
            mensal.Ignore(m => m.HorariosEmOrdem);
            mensal.Ignore(m => m.MembrosEmOrdem);
            mensal.Navigation(m => m.Horarios).AutoInclude();
        });
        modelo.Entity<DiaSemana>(dia =>
        {
            dia.ToTable("dia_semana");
            dia.Property(d => d.Id).ValueGeneratedNever();
            dia.Property(d => d.Nome).HasMaxLength(15);
            dia.HasData(DiaSemana.Todos);
        });
        modelo.Entity<MensalHorario>(horario =>
        {
            horario.ToTable("mensal_horario");
            horario.Property(h => h.Id).ValueGeneratedNever(); // criado pela coleção do mensal: entra como novo
            horario.HasOne<Mensal>().WithMany(m => m.Horarios).HasForeignKey(h => h.MensalId).OnDelete(DeleteBehavior.Cascade);
            horario.HasOne<DiaSemana>().WithMany().HasForeignKey(h => h.DiaSemanaId).OnDelete(DeleteBehavior.Restrict);
        });
        modelo.Entity<Membro>(membro =>
        {
            membro.ToTable("mensal_membro");
            membro.HasKey(m => new { m.MensalId, m.UsuarioId });
            membro.Property(m => m.Papel).HasConversion<string>().HasMaxLength(15);
            membro.HasOne<Mensal>().WithMany(m => m.Membros).HasForeignKey(m => m.MensalId).OnDelete(DeleteBehavior.Cascade);
            membro.HasOne(m => m.Usuario).WithMany().HasForeignKey(m => m.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            membro.HasIndex(m => m.UsuarioId);
        });
        modelo.Entity<Jogo>(jogo =>
        {
            jogo.ToTable("jogo");
            CaracteristicasDoJogo(jogo);
            jogo.Property(j => j.Tipo).HasConversion<string>().HasMaxLength(10);
            jogo.Property(j => j.Situacao).HasConversion<string>().HasMaxLength(10);
            jogo.Property(j => j.Fuso).HasMaxLength(40);
            jogo.HasOne(j => j.Mensal).WithMany().HasForeignKey(j => j.MensalId).OnDelete(DeleteBehavior.Cascade);
            jogo.HasOne<MensalHorario>().WithMany().HasForeignKey(j => j.MensalHorarioId).OnDelete(DeleteBehavior.SetNull);
            jogo.HasIndex(j => new { j.MensalHorarioId, j.Ocorrencia }).IsUnique();
            jogo.HasIndex(j => j.Inicio);
            jogo.Property(j => j.CodigoConvite).HasMaxLength(8);
            jogo.HasIndex(j => j.CodigoConvite).IsUnique();
            jogo.Ignore(j => j.FusoHorario);
            jogo.Ignore(j => j.Ativos);
            jogo.Ignore(j => j.Espera);
            jogo.Ignore(j => j.Participantes);
        });
        modelo.Entity<JogadorDoJogo>(jogador =>
        {
            jogador.ToTable("jogo_jogador", tabela => tabela.HasCheckConstraint("ck_jogo_jogador_time", "\"time\" BETWEEN 1 AND 6"));
            jogador.HasKey(j => new { j.JogoId, j.UsuarioId });
            jogador.Property(j => j.Origem).HasConversion<string>().HasMaxLength(15);
            jogador.Property(j => j.Resposta).HasConversion<string>().HasMaxLength(10);
            jogador.HasOne<Jogo>().WithMany(j => j.Jogadores).HasForeignKey(j => j.JogoId).OnDelete(DeleteBehavior.Cascade);
            jogador.HasOne(j => j.Usuario).WithMany().HasForeignKey(j => j.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            jogador.HasIndex(j => j.UsuarioId);
        });
        modelo.Entity<EstatisticaDoJogo>(estatistica =>
        {
            estatistica.ToTable("jogo_estatistica");
            estatistica.HasKey(e => new { e.JogoId, e.UsuarioId });
            estatistica.HasOne<Jogo>().WithMany().HasForeignKey(e => e.JogoId).OnDelete(DeleteBehavior.Cascade);
            estatistica.HasOne<Usuario>().WithMany().HasForeignKey(e => e.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            estatistica.HasIndex(e => e.UsuarioId);
        });
        modelo.Entity<NotaDoJogo>(nota =>
        {
            nota.ToTable("jogo_nota", tabela => tabela.HasCheckConstraint("ck_jogo_nota_estrelas", "estrelas BETWEEN 0.5 AND 5 AND estrelas * 2 = trunc(estrelas * 2)"));
            nota.Property(n => n.Estrelas).HasPrecision(2, 1);
            nota.HasKey(n => new { n.JogoId, n.AvaliadorId, n.AvaliadoId });
            nota.HasOne<Jogo>().WithMany().HasForeignKey(n => n.JogoId).OnDelete(DeleteBehavior.Cascade);
            nota.HasOne<Usuario>().WithMany().HasForeignKey(n => n.AvaliadorId).OnDelete(DeleteBehavior.Cascade);
            nota.HasOne<Usuario>().WithMany().HasForeignKey(n => n.AvaliadoId).OnDelete(DeleteBehavior.Cascade);
            nota.HasIndex(n => n.AvaliadorId);
            nota.HasIndex(n => n.AvaliadoId);
        });
        modelo.Entity<ExperienciaDoJogo>(experiencia =>
        {
            experiencia.ToTable("jogo_experiencia");
            experiencia.HasKey(e => new { e.JogoId, e.UsuarioId });
            experiencia.Property(e => e.Comentario).HasMaxLength(ExperienciaDoJogo.TamanhoDoComentario);
            experiencia.HasOne<Jogo>().WithMany().HasForeignKey(e => e.JogoId).OnDelete(DeleteBehavior.Cascade);
            experiencia.HasOne<Usuario>().WithMany().HasForeignKey(e => e.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            experiencia.HasIndex(e => e.UsuarioId);
        });
        modelo.Entity<Solicitacao>(solicitacao =>
        {
            solicitacao.ToTable("solicitacao", tabela => tabela.HasCheckConstraint("ck_solicitacao_pelada", "(mensal_id IS NULL) <> (jogo_id IS NULL)"));
            solicitacao.Property(s => s.Situacao).HasConversion<string>().HasMaxLength(10).IsConcurrencyToken(); // a primeira resposta vale
            solicitacao.HasOne(s => s.Mensal).WithMany().HasForeignKey(s => s.MensalId).OnDelete(DeleteBehavior.Cascade);
            solicitacao.HasOne(s => s.Jogo).WithMany().HasForeignKey(s => s.JogoId).OnDelete(DeleteBehavior.Cascade);
            solicitacao.HasOne(s => s.Usuario).WithMany().HasForeignKey(s => s.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            solicitacao.HasOne<Usuario>().WithMany().HasForeignKey(s => s.RespondidaPorId).OnDelete(DeleteBehavior.SetNull);
            // No máximo um pedido pendente por pessoa em cada pelada.
            solicitacao.HasIndex(s => new { s.MensalId, s.UsuarioId }).IsUnique().HasFilter("situacao = 'Pendente'");
            solicitacao.HasIndex(s => new { s.JogoId, s.UsuarioId }).IsUnique().HasFilter("situacao = 'Pendente'");
        });
        modelo.Entity<AvaliacaoEnviada>(avaliacao =>
        {
            avaliacao.ToTable("jogo_avaliacao");
            avaliacao.HasKey(a => new { a.JogoId, a.UsuarioId });
            avaliacao.HasOne<Jogo>().WithMany().HasForeignKey(a => a.JogoId).OnDelete(DeleteBehavior.Cascade);
            avaliacao.HasOne<Usuario>().WithMany().HasForeignKey(a => a.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            avaliacao.HasIndex(a => a.UsuarioId);
        });
    }

    private static void CaracteristicasDoJogo<T>(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<T> entidade) where T : class, ICaracteristicasDoJogo
    {
        entidade.Property(e => e.Nome).HasMaxLength(60);
        entidade.Property<string>("NomeNormalizado").HasMaxLength(60).HasComputedColumnSql(NomeSemAcento, stored: true);
        entidade.Property(e => e.Local).HasMaxLength(80);
        entidade.Property(e => e.Piso).HasConversion<string>().HasMaxLength(10);
        entidade.Property(e => e.Intensidade).HasConversion<string>().HasMaxLength(10);
        entidade.Property(e => e.PrecoAvulso).HasPrecision(6, 2);
    }

    /// <summary>
    /// O nome em maiúsculas e sem acento, para a busca: translate troca as letras acentuadas pela letra sem acento antes
    /// do upper. Sem a extensão unaccent, que nem todo Postgres gerenciado tem.
    /// </summary>
    private const string NomeSemAcento =
        "upper(translate(nome, 'áàâãäéèêëíìîïóòôõöúùûüçñÁÀÂÃÄÉÈÊËÍÌÎÏÓÒÔÕÖÚÙÛÜÇÑ', 'aaaaaeeeeiiiiooooouuuucnAAAAAEEEEIIIIOOOOOUUUUCN'))";
}

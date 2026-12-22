using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <summary>
/// data_criacao e data_atualizacao em todas as tabelas. Escrita à mão: onde já havia a data de criação (criado_em), a coluna
/// só muda de nome; as outras usam a data mais próxima que o registro tem ou, sem nenhuma, a da migração.
/// </summary>
public partial class _20261222141259_AdicionaDatasDoRegistro : Migration
{
    private static readonly string[] TabelasNovas =
    [
        "chave_protecao_dados", "cidade", "dia_semana", "email_enviado", "estado", "jogo_avaliacao", "jogo_jogador",
        "mensal_horario", "mensal_membro", "usuario", "usuario_claim", "usuario_foto", "usuario_login", "usuario_token",
    ];

    /// <summary>Tabela e a coluna antiga que vira data_criacao.</summary>
    private static readonly (string Tabela, string Coluna)[] Renomeadas =
        [("jogo", "criado_em"), ("jogo_estatistica", "atualizado_em"), ("jogo_nota", "criado_em"), ("mensal", "criado_em")];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        foreach (var (tabela, coluna) in Renomeadas)
        {
            migrationBuilder.RenameColumn(name: coluna, table: tabela, newName: "data_criacao");
            migrationBuilder.Sql($"ALTER TABLE {tabela} ALTER COLUMN data_criacao SET DEFAULT now();");
            AdicionarAtualizacao(migrationBuilder, tabela);
        }

        foreach (var tabela in TabelasNovas)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "data_criacao", table: tabela, type: "timestamp with time zone", nullable: false, defaultValueSql: "now()");
            AdicionarAtualizacao(migrationBuilder, tabela);
        }

        migrationBuilder.Sql("""
            UPDATE email_enviado SET data_criacao = enviado_em;
            UPDATE jogo_avaliacao SET data_criacao = enviada_em;
            UPDATE jogo_jogador SET data_criacao = convidado_em;
            UPDATE mensal_membro SET data_criacao = entrou_em;
            UPDATE mensal_horario h SET data_criacao = m.data_criacao FROM mensal m WHERE m.id = h.mensal_id;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        foreach (var tabela in TabelasNovas)
        {
            migrationBuilder.DropColumn(name: "data_atualizacao", table: tabela);
            migrationBuilder.DropColumn(name: "data_criacao", table: tabela);
        }

        foreach (var (tabela, coluna) in Renomeadas)
        {
            migrationBuilder.DropColumn(name: "data_atualizacao", table: tabela);
            migrationBuilder.Sql($"ALTER TABLE {tabela} ALTER COLUMN data_criacao DROP DEFAULT;");
            migrationBuilder.RenameColumn(name: "data_criacao", table: tabela, newName: coluna);
        }
    }

    private static void AdicionarAtualizacao(MigrationBuilder migrationBuilder, string tabela) =>
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "data_atualizacao", table: tabela, type: "timestamp with time zone", nullable: true);
}

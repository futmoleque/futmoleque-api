using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <inheritdoc />
public partial class _20261222141812_AdicionaSolicitacao : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "nome_normalizado",
            table: "mensal",
            type: "character varying(60)",
            maxLength: 60,
            nullable: false,
            computedColumnSql: "upper(translate(nome, 'áàâãäéèêëíìîïóòôõöúùûüçñÁÀÂÃÄÉÈÊËÍÌÎÏÓÒÔÕÖÚÙÛÜÇÑ', 'aaaaaeeeeiiiiooooouuuucnAAAAAEEEEIIIIOOOOOUUUUCN'))",
            stored: true);

        migrationBuilder.AddColumn<string>(
            name: "nome_normalizado",
            table: "jogo",
            type: "character varying(60)",
            maxLength: 60,
            nullable: false,
            computedColumnSql: "upper(translate(nome, 'áàâãäéèêëíìîïóòôõöúùûüçñÁÀÂÃÄÉÈÊËÍÌÎÏÓÒÔÕÖÚÙÛÜÇÑ', 'aaaaaeeeeiiiiooooouuuucnAAAAAEEEEIIIIOOOOOUUUUCN'))",
            stored: true);

        migrationBuilder.CreateTable(
            name: "solicitacao",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                mensal_id = table.Column<Guid>(type: "uuid", nullable: true),
                jogo_id = table.Column<Guid>(type: "uuid", nullable: true),
                usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                situacao = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                respondida_por_id = table.Column<Guid>(type: "uuid", nullable: true),
                data_atualizacao = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                data_criacao = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_solicitacao", x => x.id);
                table.CheckConstraint("ck_solicitacao_pelada", "(mensal_id IS NULL) <> (jogo_id IS NULL)");
                table.ForeignKey(
                    name: "fk_solicitacao_jogo_id",
                    column: x => x.jogo_id,
                    principalTable: "jogo",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_solicitacao_mensal_id",
                    column: x => x.mensal_id,
                    principalTable: "mensal",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_solicitacao_respondida_por_id",
                    column: x => x.respondida_por_id,
                    principalTable: "usuario",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "fk_solicitacao_usuario_id",
                    column: x => x.usuario_id,
                    principalTable: "usuario",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_solicitacao_jogo_id_usuario_id",
            table: "solicitacao",
            columns: new[] { "jogo_id", "usuario_id" },
            unique: true,
            filter: "situacao = 'Pendente'");

        migrationBuilder.CreateIndex(
            name: "ix_solicitacao_mensal_id_usuario_id",
            table: "solicitacao",
            columns: new[] { "mensal_id", "usuario_id" },
            unique: true,
            filter: "situacao = 'Pendente'");

        migrationBuilder.CreateIndex(
            name: "ix_solicitacao_respondida_por_id",
            table: "solicitacao",
            column: "respondida_por_id");

        migrationBuilder.CreateIndex(
            name: "ix_solicitacao_usuario_id",
            table: "solicitacao",
            column: "usuario_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "solicitacao");

        migrationBuilder.DropColumn(
            name: "nome_normalizado",
            table: "mensal");

        migrationBuilder.DropColumn(
            name: "nome_normalizado",
            table: "jogo");
    }
}

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <inheritdoc />
public partial class _20261219200022_AdicionaAvaliacao : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "avaliacao_encerrada_em",
            table: "jogo",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "ranking_publicado_em",
            table: "jogo",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "jogo_avaliacao",
            columns: table => new
            {
                jogo_id = table.Column<Guid>(type: "uuid", nullable: false),
                usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                enviada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_jogo_avaliacao", x => new { x.jogo_id, x.usuario_id });
                table.ForeignKey(
                    name: "fk_jogo_avaliacao_jogo_id",
                    column: x => x.jogo_id,
                    principalTable: "jogo",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_jogo_avaliacao_usuario_id",
                    column: x => x.usuario_id,
                    principalTable: "usuario",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "jogo_nota",
            columns: table => new
            {
                jogo_id = table.Column<Guid>(type: "uuid", nullable: false),
                avaliador_id = table.Column<Guid>(type: "uuid", nullable: false),
                avaliado_id = table.Column<Guid>(type: "uuid", nullable: false),
                estrelas = table.Column<int>(type: "integer", nullable: false),
                criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_jogo_nota", x => new { x.jogo_id, x.avaliador_id, x.avaliado_id });
                table.CheckConstraint("ck_jogo_nota_estrelas", "estrelas BETWEEN 1 AND 5");
                table.ForeignKey(
                    name: "fk_jogo_nota_avaliado_id",
                    column: x => x.avaliado_id,
                    principalTable: "usuario",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_jogo_nota_avaliador_id",
                    column: x => x.avaliador_id,
                    principalTable: "usuario",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_jogo_nota_jogo_id",
                    column: x => x.jogo_id,
                    principalTable: "jogo",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_jogo_avaliacao_usuario_id",
            table: "jogo_avaliacao",
            column: "usuario_id");

        migrationBuilder.CreateIndex(
            name: "ix_jogo_nota_avaliado_id",
            table: "jogo_nota",
            column: "avaliado_id");

        migrationBuilder.CreateIndex(
            name: "ix_jogo_nota_avaliador_id",
            table: "jogo_nota",
            column: "avaliador_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "jogo_avaliacao");

        migrationBuilder.DropTable(
            name: "jogo_nota");

        migrationBuilder.DropColumn(
            name: "avaliacao_encerrada_em",
            table: "jogo");

        migrationBuilder.DropColumn(
            name: "ranking_publicado_em",
            table: "jogo");
    }
}

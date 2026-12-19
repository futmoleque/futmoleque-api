using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <inheritdoc />
public partial class _20261219194903_AdicionaSumula : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "encerrado_em",
            table: "jogo",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "jogo_estatistica",
            columns: table => new
            {
                jogo_id = table.Column<Guid>(type: "uuid", nullable: false),
                usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                gols = table.Column<int>(type: "integer", nullable: false),
                assistencias = table.Column<int>(type: "integer", nullable: false),
                defesas = table.Column<int>(type: "integer", nullable: false),
                desarmes = table.Column<int>(type: "integer", nullable: false),
                atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_jogo_estatistica", x => new { x.jogo_id, x.usuario_id });
                table.ForeignKey(
                    name: "fk_jogo_estatistica_jogo_id",
                    column: x => x.jogo_id,
                    principalTable: "jogo",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_jogo_estatistica_usuario_id",
                    column: x => x.usuario_id,
                    principalTable: "usuario",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_jogo_estatistica_usuario_id",
            table: "jogo_estatistica",
            column: "usuario_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "jogo_estatistica");

        migrationBuilder.DropColumn(
            name: "encerrado_em",
            table: "jogo");
    }
}

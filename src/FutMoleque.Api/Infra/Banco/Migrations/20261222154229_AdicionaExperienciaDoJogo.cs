using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <inheritdoc />
public partial class _20261222154229_AdicionaExperienciaDoJogo : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "jogo_experiencia",
            columns: table => new
            {
                jogo_id = table.Column<Guid>(type: "uuid", nullable: false),
                usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                positiva = table.Column<bool>(type: "boolean", nullable: false),
                comentario = table.Column<string>(type: "character varying(280)", maxLength: 280, nullable: true),
                data_atualizacao = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                data_criacao = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_jogo_experiencia", x => new { x.jogo_id, x.usuario_id });
                table.ForeignKey(
                    name: "fk_jogo_experiencia_jogo_id",
                    column: x => x.jogo_id,
                    principalTable: "jogo",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_jogo_experiencia_usuario_id",
                    column: x => x.usuario_id,
                    principalTable: "usuario",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_jogo_experiencia_usuario_id",
            table: "jogo_experiencia",
            column: "usuario_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "jogo_experiencia");
    }
}

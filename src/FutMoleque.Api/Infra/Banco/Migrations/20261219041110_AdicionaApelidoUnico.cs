using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <inheritdoc />
public partial class _20261219041110_AdicionaApelidoUnico : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "apelido_normalizado",
            table: "usuario",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        // Quem já tinha apelido: preenche o normalizado antes do índice único (com repetidos, a migração para).
        migrationBuilder.Sql("UPDATE usuario SET apelido_normalizado = upper(trim(apelido)) WHERE apelido IS NOT NULL;");

        migrationBuilder.CreateIndex(
            name: "ix_usuario_apelido_normalizado",
            table: "usuario",
            column: "apelido_normalizado",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_usuario_apelido_normalizado",
            table: "usuario");

        migrationBuilder.DropColumn(
            name: "apelido_normalizado",
            table: "usuario");
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <inheritdoc />
public partial class _20261219170530_AdicionaConviteDoAvulso : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "codigo_convite",
            table: "jogo",
            type: "character varying(8)",
            maxLength: 8,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_jogo_codigo_convite",
            table: "jogo",
            column: "codigo_convite",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_jogo_codigo_convite",
            table: "jogo");

        migrationBuilder.DropColumn(
            name: "codigo_convite",
            table: "jogo");
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <inheritdoc />
public partial class _20261222155256_AdicionaTimeDoJogador : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "time",
            table: "jogo_jogador",
            type: "integer",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_jogo_jogador_time",
            table: "jogo_jogador",
            sql: "\"time\" BETWEEN 1 AND 6");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_jogo_jogador_time",
            table: "jogo_jogador");

        migrationBuilder.DropColumn(
            name: "time",
            table: "jogo_jogador");
    }
}

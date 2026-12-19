using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <inheritdoc />
public partial class _20261219020426_AdicionaAtributosDoJogador : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "chute",
            table: "usuario",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "defesa",
            table: "usuario",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "drible",
            table: "usuario",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "fisico",
            table: "usuario",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "passe",
            table: "usuario",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "velocidade",
            table: "usuario",
            type: "integer",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "chute",
            table: "usuario");

        migrationBuilder.DropColumn(
            name: "defesa",
            table: "usuario");

        migrationBuilder.DropColumn(
            name: "drible",
            table: "usuario");

        migrationBuilder.DropColumn(
            name: "fisico",
            table: "usuario");

        migrationBuilder.DropColumn(
            name: "passe",
            table: "usuario");

        migrationBuilder.DropColumn(
            name: "velocidade",
            table: "usuario");
    }
}

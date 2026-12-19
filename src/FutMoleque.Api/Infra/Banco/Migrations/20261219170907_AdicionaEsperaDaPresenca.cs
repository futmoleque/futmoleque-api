using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <inheritdoc />
public partial class _20261219170907_AdicionaEsperaDaPresenca : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "na_espera",
            table: "jogo_jogador",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "respondido_em",
            table: "jogo_jogador",
            type: "timestamp with time zone",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "na_espera",
            table: "jogo_jogador");

        migrationBuilder.DropColumn(
            name: "respondido_em",
            table: "jogo_jogador");
    }
}

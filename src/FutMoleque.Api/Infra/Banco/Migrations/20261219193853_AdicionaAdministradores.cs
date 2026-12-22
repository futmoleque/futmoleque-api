using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <inheritdoc />
public partial class _20261219193853_AdicionaAdministradores : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // mensal_membro.papel já é texto: passa a aceitar "Administrador" sem mudar a coluna.
        migrationBuilder.AddColumn<bool>(
            name: "administrador",
            table: "jogo_jogador",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        // Quem um admin tirou do jogo fica marcado (a linha não sai), para nada o convidar de novo sozinho.
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "removido_em",
            table: "jogo_jogador",
            type: "timestamp with time zone",
            nullable: true);

        // Coluna calculada e guardada pelo Postgres: as contas que já existem ganham o nome normalizado na hora.
        migrationBuilder.AddColumn<string>(
            name: "nome_normalizado",
            table: "usuario",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true,
            computedColumnSql: "upper(translate(nome, 'áàâãäéèêëíìîïóòôõöúùûüçñÁÀÂÃÄÉÈÊËÍÌÎÏÓÒÔÕÖÚÙÛÜÇÑ', 'aaaaaeeeeiiiiooooouuuucnAAAAAEEEEIIIIOOOOOUUUUCN'))",
            stored: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "nome_normalizado",
            table: "usuario");

        migrationBuilder.DropColumn(
            name: "removido_em",
            table: "jogo_jogador");

        migrationBuilder.DropColumn(
            name: "administrador",
            table: "jogo_jogador");
    }
}

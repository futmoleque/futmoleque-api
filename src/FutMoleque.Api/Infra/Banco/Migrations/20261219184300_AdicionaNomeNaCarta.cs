using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <inheritdoc />
public partial class _20261219184300_AdicionaNomeNaCarta : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "nome_na_carta",
            table: "usuario",
            type: "character varying(10)",
            maxLength: 10,
            nullable: false,
            defaultValue: "Apelido");

        // Quem já salvou o passo 1 sem apelido mostra o nome na carta.
        migrationBuilder.Sql("UPDATE usuario SET nome_na_carta = 'Nome' WHERE apelido IS NULL;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "nome_na_carta",
            table: "usuario");
    }
}

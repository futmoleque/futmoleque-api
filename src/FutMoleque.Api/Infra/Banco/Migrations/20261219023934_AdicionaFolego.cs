using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <summary>7º atributo, Fôlego. Quem já salvou os atributos fica com 0 nele, para o cadastro seguir completo.</summary>
public partial class _20261219023934_AdicionaFolego : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "folego",
            table: "usuario",
            type: "integer",
            nullable: true);

        migrationBuilder.Sql("UPDATE usuario SET folego = 0 WHERE velocidade IS NOT NULL;");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "folego",
            table: "usuario");
    }
}

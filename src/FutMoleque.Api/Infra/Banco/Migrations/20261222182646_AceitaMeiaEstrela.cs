using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <inheritdoc />
public partial class _20261222182646_AceitaMeiaEstrela : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_jogo_nota_estrelas",
            table: "jogo_nota");

        migrationBuilder.AlterColumn<decimal>(
            name: "estrelas",
            table: "jogo_nota",
            type: "numeric(2,1)",
            precision: 2,
            scale: 1,
            nullable: false,
            oldClrType: typeof(int),
            oldType: "integer");

        migrationBuilder.AddCheckConstraint(
            name: "ck_jogo_nota_estrelas",
            table: "jogo_nota",
            sql: "estrelas BETWEEN 0.5 AND 5 AND estrelas * 2 = trunc(estrelas * 2)");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_jogo_nota_estrelas",
            table: "jogo_nota");

        migrationBuilder.AlterColumn<int>(
            name: "estrelas",
            table: "jogo_nota",
            type: "integer",
            nullable: false,
            oldClrType: typeof(decimal),
            oldType: "numeric(2,1)",
            oldPrecision: 2,
            oldScale: 1);

        migrationBuilder.AddCheckConstraint(
            name: "ck_jogo_nota_estrelas",
            table: "jogo_nota",
            sql: "estrelas BETWEEN 1 AND 5");
    }
}

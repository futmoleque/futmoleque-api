using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <inheritdoc />
public partial class _20261222222837_AdicionaNotaComEstatisticas : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "nota_com_estatisticas",
            table: "jogo",
            type: "boolean",
            nullable: false,
            defaultValue: true);

        // Os jogos que já terminaram ficam com a nota da regra em que terminaram (só as estrelas), publicados ou não.
        migrationBuilder.Sql("UPDATE jogo SET nota_com_estatisticas = false WHERE COALESCE(encerrado_em, fim) <= now();");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "nota_com_estatisticas",
            table: "jogo");
    }
}

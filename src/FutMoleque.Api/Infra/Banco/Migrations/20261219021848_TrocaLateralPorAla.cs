using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <summary>A posição Lateral (LAT) passa a se chamar Ala (ALA); os jogadores já salvos acompanham.</summary>
public partial class _20261219021848_TrocaLateralPorAla : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder) => TrocarPosicao(migrationBuilder, "LAT", "ALA");

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder) => TrocarPosicao(migrationBuilder, "ALA", "LAT");

    private static void TrocarPosicao(MigrationBuilder migrationBuilder, string de, string para)
    {
        migrationBuilder.Sql($"UPDATE usuario SET posicao_principal = '{para}' WHERE posicao_principal = '{de}';");
        migrationBuilder.Sql($"UPDATE usuario SET posicao_secundaria = '{para}' WHERE posicao_secundaria = '{de}';");
    }
}

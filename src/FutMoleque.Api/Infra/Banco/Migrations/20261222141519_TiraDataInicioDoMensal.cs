using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <summary>
/// O mensal vale só pelos dias da semana (sai data_inicio) e as vagas são por jogo: vagas_proprias marca o jogo em que um admin
/// mudou o número. Os que hoje têm vagas diferentes das do mensal entram marcados.
/// </summary>
public partial class _20261222141519_TiraDataInicioDoMensal : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "data_inicio",
            table: "mensal");

        migrationBuilder.AddColumn<bool>(
            name: "vagas_proprias",
            table: "jogo",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.Sql("""
            UPDATE jogo j SET vagas_proprias = true
            FROM mensal m WHERE m.id = j.mensal_id AND j.tipo = 'Mensal' AND j.vagas <> m.vagas;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "vagas_proprias",
            table: "jogo");

        migrationBuilder.AddColumn<DateOnly>(
            name: "data_inicio",
            table: "mensal",
            type: "date",
            nullable: false,
            defaultValue: new DateOnly(1, 1, 1));
    }
}

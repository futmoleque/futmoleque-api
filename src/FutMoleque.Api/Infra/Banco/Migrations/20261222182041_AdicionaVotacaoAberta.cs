using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <inheritdoc />
public partial class _20261222182041_AdicionaVotacaoAberta : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "votacao_aberta_em",
            table: "jogo",
            type: "timestamp with time zone",
            nullable: true);

        // Os jogos que já terminaram seguem a regra em que terminaram: a votação deles abriu no fim do jogo. Sem isto, os que estão em
        // avaliação voltariam para o lançamento e os publicados pelo prazo reabririam.
        migrationBuilder.Sql("UPDATE jogo SET votacao_aberta_em = COALESCE(encerrado_em, fim) WHERE COALESCE(encerrado_em, fim) <= now();");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "votacao_aberta_em",
            table: "jogo");
    }
}

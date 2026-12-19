using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <inheritdoc />
public partial class _20261219180822_AdicionaHorariosDoMensal : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "mensal_horario_id",
            table: "jogo",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "dia_semana",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false),
                nome = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_dia_semana", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "mensal_horario",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                mensal_id = table.Column<Guid>(type: "uuid", nullable: false),
                dia_semana_id = table.Column<int>(type: "integer", nullable: false),
                horario_inicio = table.Column<TimeOnly>(type: "time without time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_mensal_horario", x => x.id);
                table.ForeignKey(
                    name: "fk_mensal_horario_dia_semana_id",
                    column: x => x.dia_semana_id,
                    principalTable: "dia_semana",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_mensal_horario_mensal_id",
                    column: x => x.mensal_id,
                    principalTable: "mensal",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.InsertData(
            table: "dia_semana",
            columns: new[] { "id", "nome" },
            values: new object[,]
            {
                { 0, "Domingo" },
                { 1, "Segunda-feira" },
                { 2, "Terça-feira" },
                { 3, "Quarta-feira" },
                { 4, "Quinta-feira" },
                { 5, "Sexta-feira" },
                { 6, "Sábado" }
            });

        migrationBuilder.CreateIndex(
            name: "ix_jogo_mensal_horario_id_ocorrencia",
            table: "jogo",
            columns: new[] { "mensal_horario_id", "ocorrencia" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_jogo_mensal_id",
            table: "jogo",
            column: "mensal_id");

        migrationBuilder.CreateIndex(
            name: "ix_mensal_horario_dia_semana_id",
            table: "mensal_horario",
            column: "dia_semana_id");

        migrationBuilder.CreateIndex(
            name: "ix_mensal_horario_mensal_id",
            table: "mensal_horario",
            column: "mensal_id");

        migrationBuilder.AddForeignKey(
            name: "fk_jogo_mensal_horario_id",
            table: "jogo",
            column: "mensal_horario_id",
            principalTable: "mensal_horario",
            principalColumn: "id",
            onDelete: ReferentialAction.SetNull);

        // Cada mensal que já existe ganha 1 horário com o dia e a hora que tinha; os jogos da semana apontam para ele.
        migrationBuilder.Sql("""
            INSERT INTO mensal_horario (id, mensal_id, dia_semana_id, horario_inicio)
            SELECT gen_random_uuid(), m.id,
                CASE m.dia_semana WHEN 'Domingo' THEN 0 WHEN 'Segunda' THEN 1 WHEN 'Terca' THEN 2 WHEN 'Quarta' THEN 3
                    WHEN 'Quinta' THEN 4 WHEN 'Sexta' THEN 5 ELSE 6 END,
                m.horario_inicio
            FROM mensal m;

            UPDATE jogo j SET mensal_horario_id = h.id
            FROM mensal_horario h
            WHERE j.mensal_id = h.mensal_id AND j.tipo = 'Mensal';
            """);

        migrationBuilder.DropIndex(
            name: "ix_jogo_mensal_id_ocorrencia",
            table: "jogo");

        migrationBuilder.DropColumn(
            name: "dia_semana",
            table: "mensal");

        migrationBuilder.DropColumn(
            name: "genero",
            table: "mensal");

        migrationBuilder.DropColumn(
            name: "horario_inicio",
            table: "mensal");

        migrationBuilder.DropColumn(
            name: "idade_maxima",
            table: "mensal");

        migrationBuilder.DropColumn(
            name: "idade_minima",
            table: "mensal");

        migrationBuilder.DropColumn(
            name: "genero",
            table: "jogo");

        migrationBuilder.DropColumn(
            name: "idade_maxima",
            table: "jogo");

        migrationBuilder.DropColumn(
            name: "idade_minima",
            table: "jogo");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_jogo_mensal_horario_id",
            table: "jogo");

        migrationBuilder.DropTable(
            name: "mensal_horario");

        migrationBuilder.DropTable(
            name: "dia_semana");

        migrationBuilder.DropIndex(
            name: "ix_jogo_mensal_horario_id_ocorrencia",
            table: "jogo");

        migrationBuilder.DropIndex(
            name: "ix_jogo_mensal_id",
            table: "jogo");

        migrationBuilder.DropColumn(
            name: "mensal_horario_id",
            table: "jogo");

        migrationBuilder.AddColumn<string>(
            name: "dia_semana",
            table: "mensal",
            type: "character varying(10)",
            maxLength: 10,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<string>(
            name: "genero",
            table: "mensal",
            type: "character varying(10)",
            maxLength: 10,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<TimeOnly>(
            name: "horario_inicio",
            table: "mensal",
            type: "time without time zone",
            nullable: false,
            defaultValue: new TimeOnly(0, 0, 0));

        migrationBuilder.AddColumn<int>(
            name: "idade_maxima",
            table: "mensal",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "idade_minima",
            table: "mensal",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "genero",
            table: "jogo",
            type: "character varying(10)",
            maxLength: 10,
            nullable: false,
            defaultValue: "");

        migrationBuilder.AddColumn<int>(
            name: "idade_maxima",
            table: "jogo",
            type: "integer",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "idade_minima",
            table: "jogo",
            type: "integer",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_jogo_mensal_id_ocorrencia",
            table: "jogo",
            columns: new[] { "mensal_id", "ocorrencia" },
            unique: true);
    }
}

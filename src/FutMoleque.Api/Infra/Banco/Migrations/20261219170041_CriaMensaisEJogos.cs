using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <inheritdoc />
public partial class _20261219170041_CriaMensaisEJogos : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "mensal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                local = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                dia_semana = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                horario_inicio = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                duracao_minutos = table.Column<int>(type: "integer", nullable: false),
                jogadores_por_lado = table.Column<int>(type: "integer", nullable: false),
                piso = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                genero = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                vagas = table.Column<int>(type: "integer", nullable: false),
                preco_avulso = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                preco_mensal = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                intensidade = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                idade_minima = table.Column<int>(type: "integer", nullable: true),
                idade_maxima = table.Column<int>(type: "integer", nullable: true),
                fuso = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                data_inicio = table.Column<DateOnly>(type: "date", nullable: false),
                codigo_convite = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_mensal", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "jogo",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                mensal_id = table.Column<Guid>(type: "uuid", nullable: true),
                tipo = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                ocorrencia = table.Column<DateOnly>(type: "date", nullable: true),
                nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                local = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                jogadores_por_lado = table.Column<int>(type: "integer", nullable: false),
                piso = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                genero = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                vagas = table.Column<int>(type: "integer", nullable: false),
                preco_avulso = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: true),
                intensidade = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                idade_minima = table.Column<int>(type: "integer", nullable: true),
                idade_maxima = table.Column<int>(type: "integer", nullable: true),
                fuso = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                inicio = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                fim = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                situacao = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_jogo", x => x.id);
                table.ForeignKey(
                    name: "fk_jogo_mensal_id",
                    column: x => x.mensal_id,
                    principalTable: "mensal",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "mensal_membro",
            columns: table => new
            {
                mensal_id = table.Column<Guid>(type: "uuid", nullable: false),
                usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                papel = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                entrou_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_mensal_membro", x => new { x.mensal_id, x.usuario_id });
                table.ForeignKey(
                    name: "fk_mensal_membro_mensal_id",
                    column: x => x.mensal_id,
                    principalTable: "mensal",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_mensal_membro_usuario_id",
                    column: x => x.usuario_id,
                    principalTable: "usuario",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "jogo_jogador",
            columns: table => new
            {
                jogo_id = table.Column<Guid>(type: "uuid", nullable: false),
                usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                origem = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: false),
                resposta = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                convidado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_jogo_jogador", x => new { x.jogo_id, x.usuario_id });
                table.ForeignKey(
                    name: "fk_jogo_jogador_jogo_id",
                    column: x => x.jogo_id,
                    principalTable: "jogo",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "fk_jogo_jogador_usuario_id",
                    column: x => x.usuario_id,
                    principalTable: "usuario",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_jogo_inicio",
            table: "jogo",
            column: "inicio");

        migrationBuilder.CreateIndex(
            name: "ix_jogo_mensal_id_ocorrencia",
            table: "jogo",
            columns: new[] { "mensal_id", "ocorrencia" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_jogo_jogador_usuario_id",
            table: "jogo_jogador",
            column: "usuario_id");

        migrationBuilder.CreateIndex(
            name: "ix_mensal_codigo_convite",
            table: "mensal",
            column: "codigo_convite",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_mensal_membro_usuario_id",
            table: "mensal_membro",
            column: "usuario_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "jogo_jogador");

        migrationBuilder.DropTable(
            name: "mensal_membro");

        migrationBuilder.DropTable(
            name: "jogo");

        migrationBuilder.DropTable(
            name: "mensal");
    }
}

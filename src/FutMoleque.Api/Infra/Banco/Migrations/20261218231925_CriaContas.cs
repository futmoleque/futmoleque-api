using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <inheritdoc />
public partial class _20261218231925_CriaContas : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "usuario",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                nome_usuario = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                nome_usuario_normalizado = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                email_normalizado = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                email_confirmado = table.Column<bool>(type: "boolean", nullable: false),
                senha_hash = table.Column<string>(type: "text", nullable: true),
                carimbo_seguranca = table.Column<string>(type: "text", nullable: true),
                carimbo_concorrencia = table.Column<string>(type: "text", nullable: true),
                telefone = table.Column<string>(type: "text", nullable: true),
                telefone_confirmado = table.Column<bool>(type: "boolean", nullable: false),
                dois_fatores_ativo = table.Column<bool>(type: "boolean", nullable: false),
                bloqueio_fim = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                bloqueio_ativo = table.Column<bool>(type: "boolean", nullable: false),
                tentativas_falhas = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_usuario", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "usuario_claim",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                tipo = table.Column<string>(type: "text", nullable: true),
                valor = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_usuario_claim", x => x.id);
                table.ForeignKey(
                    name: "fk_usuario_claim_usuario_id",
                    column: x => x.usuario_id,
                    principalTable: "usuario",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "usuario_login",
            columns: table => new
            {
                provedor = table.Column<string>(type: "text", nullable: false),
                chave_provedor = table.Column<string>(type: "text", nullable: false),
                nome_provedor = table.Column<string>(type: "text", nullable: true),
                usuario_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_usuario_login", x => new { x.provedor, x.chave_provedor });
                table.ForeignKey(
                    name: "fk_usuario_login_usuario_id",
                    column: x => x.usuario_id,
                    principalTable: "usuario",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "usuario_token",
            columns: table => new
            {
                usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                provedor = table.Column<string>(type: "text", nullable: false),
                nome = table.Column<string>(type: "text", nullable: false),
                valor = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_usuario_token", x => new { x.usuario_id, x.provedor, x.nome });
                table.ForeignKey(
                    name: "fk_usuario_token_usuario_id",
                    column: x => x.usuario_id,
                    principalTable: "usuario",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_usuario_email_normalizado",
            table: "usuario",
            column: "email_normalizado");

        migrationBuilder.CreateIndex(
            name: "ix_usuario_nome_usuario_normalizado",
            table: "usuario",
            column: "nome_usuario_normalizado",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_usuario_claim_usuario_id",
            table: "usuario_claim",
            column: "usuario_id");

        migrationBuilder.CreateIndex(
            name: "ix_usuario_login_usuario_id",
            table: "usuario_login",
            column: "usuario_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "usuario_claim");

        migrationBuilder.DropTable(
            name: "usuario_login");

        migrationBuilder.DropTable(
            name: "usuario_token");

        migrationBuilder.DropTable(
            name: "usuario");
    }
}

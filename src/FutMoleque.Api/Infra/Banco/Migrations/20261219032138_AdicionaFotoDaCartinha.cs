using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <summary>Foto da cartinha: bytes em usuario_foto (fora de usuario) e a data do último envio em usuario.</summary>
public partial class _20261219032138_AdicionaFotoDaCartinha : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "foto_atualizada_em",
            table: "usuario",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "usuario_foto",
            columns: table => new
            {
                usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                conteudo = table.Column<byte[]>(type: "bytea", nullable: false),
                tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_usuario_foto", x => x.usuario_id);
                table.ForeignKey(
                    name: "fk_usuario_foto_usuario_id",
                    column: x => x.usuario_id,
                    principalTable: "usuario",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "usuario_foto");

        migrationBuilder.DropColumn(
            name: "foto_atualizada_em",
            table: "usuario");
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <inheritdoc />
public partial class _20261219013905_CriaEstadoECidade : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "cidade",
            table: "usuario");

        migrationBuilder.DropColumn(
            name: "uf",
            table: "usuario");

        migrationBuilder.AddColumn<int>(
            name: "cidade_id",
            table: "usuario",
            type: "integer",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "estado",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false),
                uf = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                nome = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_estado", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "cidade",
            columns: table => new
            {
                id = table.Column<int>(type: "integer", nullable: false),
                nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                estado_id = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_cidade", x => x.id);
                table.ForeignKey(
                    name: "fk_cidade_estado_id",
                    column: x => x.estado_id,
                    principalTable: "estado",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_usuario_cidade_id",
            table: "usuario",
            column: "cidade_id");

        migrationBuilder.CreateIndex(
            name: "ix_cidade_estado_id",
            table: "cidade",
            column: "estado_id");

        migrationBuilder.CreateIndex(
            name: "ix_estado_uf",
            table: "estado",
            column: "uf",
            unique: true);

        // Os 27 estados e os municípios do IBGE (Infra/Banco/Dados). Quem salvou o passo 1 com a cidade em texto refaz o passo.
        migrationBuilder.Sql(CargaDeLocalidades.Sql());
        migrationBuilder.Sql("UPDATE usuario SET pe_dominante = 'Ambidestro' WHERE pe_dominante = 'Ambos';");

        migrationBuilder.AddForeignKey(
            name: "fk_usuario_cidade_id",
            table: "usuario",
            column: "cidade_id",
            principalTable: "cidade",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_usuario_cidade_id",
            table: "usuario");

        migrationBuilder.Sql("UPDATE usuario SET pe_dominante = 'Ambos' WHERE pe_dominante = 'Ambidestro';");

        migrationBuilder.DropTable(
            name: "cidade");

        migrationBuilder.DropTable(
            name: "estado");

        migrationBuilder.DropIndex(
            name: "ix_usuario_cidade_id",
            table: "usuario");

        migrationBuilder.DropColumn(
            name: "cidade_id",
            table: "usuario");

        migrationBuilder.AddColumn<string>(
            name: "cidade",
            table: "usuario",
            type: "character varying(60)",
            maxLength: 60,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "uf",
            table: "usuario",
            type: "character varying(2)",
            maxLength: 2,
            nullable: true);
    }
}

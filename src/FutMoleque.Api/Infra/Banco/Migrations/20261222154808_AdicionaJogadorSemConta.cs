using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <inheritdoc />
public partial class _20261222154808_AdicionaJogadorSemConta : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "jogo_de_origem_id",
            table: "usuario",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "mensal_de_origem_id",
            table: "usuario",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "sem_conta",
            table: "usuario",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.CreateIndex(
            name: "ix_usuario_jogo_de_origem_id_nome_normalizado",
            table: "usuario",
            columns: new[] { "jogo_de_origem_id", "nome_normalizado" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_usuario_mensal_de_origem_id_nome_normalizado",
            table: "usuario",
            columns: new[] { "mensal_de_origem_id", "nome_normalizado" },
            unique: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_usuario_sem_conta",
            table: "usuario",
            sql: "num_nonnulls(mensal_de_origem_id, jogo_de_origem_id) = sem_conta::int AND (NOT sem_conta OR (email IS NULL AND senha_hash IS NULL AND nome IS NOT NULL))");

        migrationBuilder.AddForeignKey(
            name: "fk_usuario_jogo_de_origem_id",
            table: "usuario",
            column: "jogo_de_origem_id",
            principalTable: "jogo",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);

        migrationBuilder.AddForeignKey(
            name: "fk_usuario_mensal_de_origem_id",
            table: "usuario",
            column: "mensal_de_origem_id",
            principalTable: "mensal",
            principalColumn: "id",
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_usuario_jogo_de_origem_id",
            table: "usuario");

        migrationBuilder.DropForeignKey(
            name: "fk_usuario_mensal_de_origem_id",
            table: "usuario");

        migrationBuilder.DropIndex(
            name: "ix_usuario_jogo_de_origem_id_nome_normalizado",
            table: "usuario");

        migrationBuilder.DropIndex(
            name: "ix_usuario_mensal_de_origem_id_nome_normalizado",
            table: "usuario");

        migrationBuilder.DropCheckConstraint(
            name: "ck_usuario_sem_conta",
            table: "usuario");

        migrationBuilder.DropColumn(
            name: "jogo_de_origem_id",
            table: "usuario");

        migrationBuilder.DropColumn(
            name: "mensal_de_origem_id",
            table: "usuario");

        migrationBuilder.DropColumn(
            name: "sem_conta",
            table: "usuario");
    }
}

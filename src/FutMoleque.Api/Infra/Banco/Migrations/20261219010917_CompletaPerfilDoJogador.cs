using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FutMoleque.Api.Infra.Banco.Migrations;

/// <inheritdoc />
public partial class _20261219010917_CompletaPerfilDoJogador : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "nome",
            table: "usuario",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true,
            oldClrType: typeof(string),
            oldType: "character varying(80)",
            oldMaxLength: 80);

        migrationBuilder.AddColumn<string>(
            name: "apelido",
            table: "usuario",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "celular",
            table: "usuario",
            type: "character varying(11)",
            maxLength: 11,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "cidade",
            table: "usuario",
            type: "character varying(60)",
            maxLength: 60,
            nullable: true);

        migrationBuilder.AddColumn<DateOnly>(
            name: "data_nascimento",
            table: "usuario",
            type: "date",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "pe_dominante",
            table: "usuario",
            type: "character varying(10)",
            maxLength: 10,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "posicao_principal",
            table: "usuario",
            type: "character varying(3)",
            maxLength: 3,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "posicao_secundaria",
            table: "usuario",
            type: "character varying(3)",
            maxLength: 3,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "uf",
            table: "usuario",
            type: "character varying(2)",
            maxLength: 2,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "apelido",
            table: "usuario");

        migrationBuilder.DropColumn(
            name: "celular",
            table: "usuario");

        migrationBuilder.DropColumn(
            name: "cidade",
            table: "usuario");

        migrationBuilder.DropColumn(
            name: "data_nascimento",
            table: "usuario");

        migrationBuilder.DropColumn(
            name: "pe_dominante",
            table: "usuario");

        migrationBuilder.DropColumn(
            name: "posicao_principal",
            table: "usuario");

        migrationBuilder.DropColumn(
            name: "posicao_secundaria",
            table: "usuario");

        migrationBuilder.DropColumn(
            name: "uf",
            table: "usuario");

        migrationBuilder.AlterColumn<string>(
            name: "nome",
            table: "usuario",
            type: "character varying(80)",
            maxLength: 80,
            nullable: false,
            defaultValue: "",
            oldClrType: typeof(string),
            oldType: "character varying(100)",
            oldMaxLength: 100,
            oldNullable: true);
    }
}

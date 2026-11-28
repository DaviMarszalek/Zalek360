using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zalek360.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NotaFiscalPedido : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "data_emissao_nota_fiscal",
                table: "pedidos",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "numero_nota_fiscal",
                table: "pedidos",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // O código anterior não conhece a etapa: pedidos com NF voltam a Pronto (o histórico mantém o registro da NF).
            migrationBuilder.Sql("UPDATE pedidos SET situacao = 'Pronto' WHERE situacao = 'NotaFiscalEmitida';");

            migrationBuilder.DropColumn(
                name: "data_emissao_nota_fiscal",
                table: "pedidos");

            migrationBuilder.DropColumn(
                name: "numero_nota_fiscal",
                table: "pedidos");
        }
    }
}

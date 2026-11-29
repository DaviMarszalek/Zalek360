using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zalek360.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EnderecosEContatosCliente : Migration
    {
        private const string ComAcentoMaiusculo = "ÁÀÂÃÄÅÉÈÊËÍÌÎÏÓÒÔÕÖÚÙÛÜÇÑÝ";
        private const string SemAcentoMaiusculo = "AAAAAAEEEEIIIIOOOOOUUUUCNY";
        private const string ComAcento = "áàâãäåéèêëíìîïóòôõöúùûüçñý";
        private const string SemAcento = "aaaaaaeeeeiiiiooooouuuucny";

        /// <summary>zalek_normalizar(x) do contrato (docs/11 §5), escrita por extenso.</summary>
        private static string N(string coluna) =>
            $"translate(lower(translate(btrim({coluna}), '{ComAcentoMaiusculo}', '{SemAcentoMaiusculo}')), '{ComAcento}', '{SemAcento}')";

        private static string T(string expressao) => $"NULLIF({expressao}, '')";

        /// <summary>Termos da composição anterior (M1), na mesma ordem.</summary>
        private static string TermosAnteriores(string c) =>
            $"{T(N($"{c}.nome_razao_social"))}, {T(N($"{c}.nome_fantasia"))}, {T(N($"{c}.contato_nome"))}, {T($"{c}.email")}, " +
            $"{T($"{c}.cpf_cnpj")}, {T($"{c}.telefone")}, {T($"{c}.whatsapp")}, {T(N($"{c}.inscricao_estadual"))}, {T(N($"{c}.endereco_cidade"))}";

        // Cada cliente ganha o endereço principal (se tiver algum campo de endereço) e o contato principal (nome, cargo,
        // telefone, WhatsApp, e-mail atuais). Nada é apagado: as colunas de clientes continuam como espelho do principal.
        // telefone/whatsapp com 15 caracteres, como em clientes: dado legado mais longo que 11 não pode abortar a cópia.
        private static readonly string BackfillUp = $"""
            INSERT INTO clientes_enderecos (id, cliente_id, tipo, apelido, cep, logradouro, numero, complemento, bairro, cidade, uf, principal, ordem)
            SELECT gen_random_uuid(), c.id, 'Principal', NULL, c.endereco_cep, c.endereco_logradouro, c.endereco_numero, c.endereco_complemento,
                   c.endereco_bairro, c.endereco_cidade, c.endereco_uf, true, 0
            FROM clientes c
            WHERE COALESCE(c.endereco_cep, c.endereco_logradouro, c.endereco_numero, c.endereco_complemento, c.endereco_bairro, c.endereco_cidade, c.endereco_uf) IS NOT NULL;

            INSERT INTO clientes_contatos (id, cliente_id, nome, cargo, telefone, whatsapp, email, principal, ordem)
            SELECT gen_random_uuid(), c.id, c.contato_nome, c.contato_cargo, c.telefone, c.whatsapp, c.email, true, 0
            FROM clientes c
            WHERE COALESCE(c.contato_nome, c.contato_cargo, c.telefone, c.whatsapp, c.email) IS NOT NULL;

            UPDATE clientes c SET busca_normalizada = concat_ws(' ', {TermosAnteriores("c")},
                NULLIF(regexp_replace(COALESCE(c.inscricao_estadual, ''), '[^0-9]', '', 'g'), ''),
                (SELECT string_agg(v.t, ' ' ORDER BY e.ordem, v.k) FROM clientes_enderecos e
                    CROSS JOIN LATERAL (VALUES (1, {T(N("e.logradouro"))}), (2, {T(N("e.bairro"))}), (3, {T(N("e.cidade"))})) v(k, t)
                    WHERE e.cliente_id = c.id),
                (SELECT string_agg(v.t, ' ' ORDER BY x.ordem, v.k) FROM clientes_contatos x
                    CROSS JOIN LATERAL (VALUES (1, {T(N("x.nome"))}), (2, {T("x.email")}), (3, {T("x.telefone")}), (4, {T("x.whatsapp")})) v(k, t)
                    WHERE x.cliente_id = c.id));
            """;

        /// <summary>Volta a busca à composição da M1 (cabe em varchar(1000)) antes de reduzir a coluna.</summary>
        private static readonly string BackfillDown = $"UPDATE clientes c SET busca_normalizada = concat_ws(' ', {TermosAnteriores("c")});";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "contato_cliente_id",
                table: "orcamentos",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "endereco_entrega_id",
                table: "orcamentos",
                type: "uuid",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "busca_normalizada",
                table: "clientes",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(1000)",
                oldMaxLength: 1000);

            migrationBuilder.CreateTable(
                name: "clientes_contatos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    cargo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    telefone = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: true),
                    whatsapp = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: true),
                    email = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    principal = table.Column<bool>(type: "boolean", nullable: false),
                    ordem = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_clientes_contatos", x => x.id);
                    table.ForeignKey(
                        name: "fk_clientes_contatos_cliente_id",
                        column: x => x.cliente_id,
                        principalTable: "clientes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "clientes_enderecos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    apelido = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    cep = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    logradouro = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    numero = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    complemento = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    bairro = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    cidade = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    uf = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    principal = table.Column<bool>(type: "boolean", nullable: false),
                    ordem = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_clientes_enderecos", x => x.id);
                    table.ForeignKey(
                        name: "fk_clientes_enderecos_cliente_id",
                        column: x => x.cliente_id,
                        principalTable: "clientes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql(BackfillUp);

            migrationBuilder.CreateIndex(
                name: "ix_orcamentos_contato_cliente_id",
                table: "orcamentos",
                column: "contato_cliente_id");

            migrationBuilder.CreateIndex(
                name: "ix_orcamentos_endereco_entrega_id",
                table: "orcamentos",
                column: "endereco_entrega_id");

            migrationBuilder.CreateIndex(
                name: "ix_clientes_contatos_cliente_id_ordem",
                table: "clientes_contatos",
                columns: new[] { "cliente_id", "ordem" });

            migrationBuilder.CreateIndex(
                name: "ux_clientes_contatos_cliente_id",
                table: "clientes_contatos",
                column: "cliente_id",
                unique: true,
                filter: "principal");

            migrationBuilder.CreateIndex(
                name: "ix_clientes_enderecos_cliente_id_ordem",
                table: "clientes_enderecos",
                columns: new[] { "cliente_id", "ordem" });

            migrationBuilder.CreateIndex(
                name: "ux_clientes_enderecos_cliente_id",
                table: "clientes_enderecos",
                column: "cliente_id",
                unique: true,
                filter: "principal");

            migrationBuilder.AddForeignKey(
                name: "fk_orcamentos_contato_cliente_id",
                table: "orcamentos",
                column: "contato_cliente_id",
                principalTable: "clientes_contatos",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "fk_orcamentos_endereco_entrega_id",
                table: "orcamentos",
                column: "endereco_entrega_id",
                principalTable: "clientes_enderecos",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_orcamentos_contato_cliente_id",
                table: "orcamentos");

            migrationBuilder.DropForeignKey(
                name: "fk_orcamentos_endereco_entrega_id",
                table: "orcamentos");

            migrationBuilder.DropTable(
                name: "clientes_contatos");

            migrationBuilder.DropTable(
                name: "clientes_enderecos");

            migrationBuilder.DropIndex(
                name: "ix_orcamentos_contato_cliente_id",
                table: "orcamentos");

            migrationBuilder.DropIndex(
                name: "ix_orcamentos_endereco_entrega_id",
                table: "orcamentos");

            migrationBuilder.DropColumn(
                name: "contato_cliente_id",
                table: "orcamentos");

            migrationBuilder.DropColumn(
                name: "endereco_entrega_id",
                table: "orcamentos");

            migrationBuilder.Sql(BackfillDown);

            migrationBuilder.AlterColumn<string>(
                name: "busca_normalizada",
                table: "clientes",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");
        }
    }
}

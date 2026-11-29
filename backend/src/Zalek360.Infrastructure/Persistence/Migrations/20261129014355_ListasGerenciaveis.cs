using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zalek360.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ListasGerenciaveis : Migration
    {
        private const string ComAcentoMaiusculo = "ÁÀÂÃÄÅÉÈÊËÍÌÎÏÓÒÔÕÖÚÙÛÜÇÑÝ";
        private const string SemAcentoMaiusculo = "AAAAAAEEEEIIIIOOOOOUUUUCNY";
        private const string ComAcento = "áàâãäåéèêëíìîïóòôõöúùûüçñý";
        private const string SemAcento = "aaaaaaeeeeiiiiooooouuuucny";

        /// <summary>zalek_normalizar(x) do contrato (docs/11 §5) com espaços internos colapsados = TextoBusca.Chave.</summary>
        private static string K(string coluna) =>
            $"regexp_replace(translate(lower(translate(btrim({coluna}), '{ComAcentoMaiusculo}', '{SemAcentoMaiusculo}')), '{ComAcento}', '{SemAcento}'), '\\s+', ' ', 'g')";

        /// <summary>Mesmo valor de OpcaoCatalogo.NomeNormalizado (ToUpperInvariant), sem depender do ctype do banco.</summary>
        private static string Maiusculo(string coluna) => $"upper(translate({coluna}, '{ComAcento}', '{ComAcentoMaiusculo}'))";

        /// <summary>
        /// Agrupamento conservador (item 9): textos de cor da peça, cores da arte e local de aplicação dos itens de orçamento e de
        /// pedido, por tipo e chave; nome = grafia (sem espaços nas pontas) mais frequente, empate em ordem alfabética COLLATE "C";
        /// ordem sequencial por nome. Os textos dos itens nunca são alterados; só as referências *_opcao_id são preenchidas.
        /// </summary>
        private static readonly string BackfillUp = $"""
            WITH textos AS (
                SELECT 'CorPeca' AS tipo, cor_peca AS texto FROM itens_orcamento
                UNION ALL SELECT 'CorPeca', cor_peca FROM itens_pedido
                UNION ALL SELECT 'CorArte', cores_arte FROM itens_orcamento
                UNION ALL SELECT 'CorArte', cores_arte FROM itens_pedido
                UNION ALL SELECT 'LocalAplicacao', local_aplicacao FROM itens_orcamento
                UNION ALL SELECT 'LocalAplicacao', local_aplicacao FROM itens_pedido),
            limpos AS (SELECT tipo, btrim(texto) AS texto, {K("texto")} AS chave FROM textos WHERE btrim(texto) <> ''),
            grafias AS (SELECT tipo, chave, texto, count(*) AS linhas FROM limpos GROUP BY tipo, chave, texto),
            escolhidas AS (SELECT DISTINCT ON (tipo, chave) tipo, chave, texto FROM grafias ORDER BY tipo, chave, linhas DESC, texto COLLATE "C"),
            numeradas AS (SELECT tipo, texto, row_number() OVER (PARTITION BY tipo ORDER BY texto COLLATE "C") - 1 AS ordem FROM escolhidas)
            INSERT INTO opcoes_catalogo (id, tipo, nome, nome_normalizado, ativo, ordem, versao)
            SELECT gen_random_uuid(), tipo, texto, {Maiusculo("texto")}, true, ordem, 1 FROM numeradas
            ON CONFLICT (tipo, nome_normalizado) DO NOTHING;

            UPDATE itens_orcamento i SET cor_peca_opcao_id = o.id FROM opcoes_catalogo o WHERE o.tipo = 'CorPeca' AND {K("o.nome")} = {K("i.cor_peca")};
            UPDATE itens_pedido i SET cor_peca_opcao_id = o.id FROM opcoes_catalogo o WHERE o.tipo = 'CorPeca' AND {K("o.nome")} = {K("i.cor_peca")};
            UPDATE itens_orcamento i SET cor_arte_opcao_id = o.id FROM opcoes_catalogo o WHERE o.tipo = 'CorArte' AND {K("o.nome")} = {K("i.cores_arte")};
            UPDATE itens_pedido i SET cor_arte_opcao_id = o.id FROM opcoes_catalogo o WHERE o.tipo = 'CorArte' AND {K("o.nome")} = {K("i.cores_arte")};
            UPDATE itens_orcamento i SET local_aplicacao_opcao_id = o.id FROM opcoes_catalogo o WHERE o.tipo = 'LocalAplicacao' AND {K("o.nome")} = {K("i.local_aplicacao")};
            UPDATE itens_pedido i SET local_aplicacao_opcao_id = o.id FROM opcoes_catalogo o WHERE o.tipo = 'LocalAplicacao' AND {K("o.nome")} = {K("i.local_aplicacao")};
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "categoria",
                table: "materias_primas",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "categoria_opcao_id",
                table: "materias_primas",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "cor_arte_opcao_id",
                table: "itens_pedido",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "cor_peca_opcao_id",
                table: "itens_pedido",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "local_aplicacao_opcao_id",
                table: "itens_pedido",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "cor_arte_opcao_id",
                table: "itens_orcamento",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "cor_peca_opcao_id",
                table: "itens_orcamento",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "local_aplicacao_opcao_id",
                table: "itens_orcamento",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_materias_primas_categoria_opcao_id",
                table: "materias_primas",
                column: "categoria_opcao_id");

            migrationBuilder.CreateIndex(
                name: "ix_itens_pedido_cor_arte_opcao_id",
                table: "itens_pedido",
                column: "cor_arte_opcao_id");

            migrationBuilder.CreateIndex(
                name: "ix_itens_pedido_cor_peca_opcao_id",
                table: "itens_pedido",
                column: "cor_peca_opcao_id");

            migrationBuilder.CreateIndex(
                name: "ix_itens_pedido_local_aplicacao_opcao_id",
                table: "itens_pedido",
                column: "local_aplicacao_opcao_id");

            migrationBuilder.CreateIndex(
                name: "ix_itens_orcamento_cor_arte_opcao_id",
                table: "itens_orcamento",
                column: "cor_arte_opcao_id");

            migrationBuilder.CreateIndex(
                name: "ix_itens_orcamento_cor_peca_opcao_id",
                table: "itens_orcamento",
                column: "cor_peca_opcao_id");

            migrationBuilder.CreateIndex(
                name: "ix_itens_orcamento_local_aplicacao_opcao_id",
                table: "itens_orcamento",
                column: "local_aplicacao_opcao_id");

            migrationBuilder.AddForeignKey(
                name: "fk_itens_orcamento_cor_arte_opcao_id",
                table: "itens_orcamento",
                column: "cor_arte_opcao_id",
                principalTable: "opcoes_catalogo",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_itens_orcamento_cor_peca_opcao_id",
                table: "itens_orcamento",
                column: "cor_peca_opcao_id",
                principalTable: "opcoes_catalogo",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_itens_orcamento_local_aplicacao_opcao_id",
                table: "itens_orcamento",
                column: "local_aplicacao_opcao_id",
                principalTable: "opcoes_catalogo",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_itens_pedido_cor_arte_opcao_id",
                table: "itens_pedido",
                column: "cor_arte_opcao_id",
                principalTable: "opcoes_catalogo",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_itens_pedido_cor_peca_opcao_id",
                table: "itens_pedido",
                column: "cor_peca_opcao_id",
                principalTable: "opcoes_catalogo",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_itens_pedido_local_aplicacao_opcao_id",
                table: "itens_pedido",
                column: "local_aplicacao_opcao_id",
                principalTable: "opcoes_catalogo",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_materias_primas_categoria_opcao_id",
                table: "materias_primas",
                column: "categoria_opcao_id",
                principalTable: "opcoes_catalogo",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql(BackfillUp);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_itens_orcamento_cor_arte_opcao_id",
                table: "itens_orcamento");

            migrationBuilder.DropForeignKey(
                name: "fk_itens_orcamento_cor_peca_opcao_id",
                table: "itens_orcamento");

            migrationBuilder.DropForeignKey(
                name: "fk_itens_orcamento_local_aplicacao_opcao_id",
                table: "itens_orcamento");

            migrationBuilder.DropForeignKey(
                name: "fk_itens_pedido_cor_arte_opcao_id",
                table: "itens_pedido");

            migrationBuilder.DropForeignKey(
                name: "fk_itens_pedido_cor_peca_opcao_id",
                table: "itens_pedido");

            migrationBuilder.DropForeignKey(
                name: "fk_itens_pedido_local_aplicacao_opcao_id",
                table: "itens_pedido");

            migrationBuilder.DropForeignKey(
                name: "fk_materias_primas_categoria_opcao_id",
                table: "materias_primas");

            migrationBuilder.DropIndex(
                name: "ix_materias_primas_categoria_opcao_id",
                table: "materias_primas");

            migrationBuilder.DropIndex(
                name: "ix_itens_pedido_cor_arte_opcao_id",
                table: "itens_pedido");

            migrationBuilder.DropIndex(
                name: "ix_itens_pedido_cor_peca_opcao_id",
                table: "itens_pedido");

            migrationBuilder.DropIndex(
                name: "ix_itens_pedido_local_aplicacao_opcao_id",
                table: "itens_pedido");

            migrationBuilder.DropIndex(
                name: "ix_itens_orcamento_cor_arte_opcao_id",
                table: "itens_orcamento");

            migrationBuilder.DropIndex(
                name: "ix_itens_orcamento_cor_peca_opcao_id",
                table: "itens_orcamento");

            migrationBuilder.DropIndex(
                name: "ix_itens_orcamento_local_aplicacao_opcao_id",
                table: "itens_orcamento");

            migrationBuilder.DropColumn(
                name: "categoria",
                table: "materias_primas");

            migrationBuilder.DropColumn(
                name: "categoria_opcao_id",
                table: "materias_primas");

            migrationBuilder.DropColumn(
                name: "cor_arte_opcao_id",
                table: "itens_pedido");

            migrationBuilder.DropColumn(
                name: "cor_peca_opcao_id",
                table: "itens_pedido");

            migrationBuilder.DropColumn(
                name: "local_aplicacao_opcao_id",
                table: "itens_pedido");

            migrationBuilder.DropColumn(
                name: "cor_arte_opcao_id",
                table: "itens_orcamento");

            migrationBuilder.DropColumn(
                name: "cor_peca_opcao_id",
                table: "itens_orcamento");

            migrationBuilder.DropColumn(
                name: "local_aplicacao_opcao_id",
                table: "itens_orcamento");

            // O código anterior não conhece estes tipos (enum gravado como texto): as opções deles saem junto.
            migrationBuilder.Sql("DELETE FROM opcoes_catalogo WHERE tipo IN ('CorPeca', 'CorArte', 'LocalAplicacao', 'CategoriaMateriaPrima');");
        }
    }
}

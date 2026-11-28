using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zalek360.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReferenciasProdutosMateriasPrimas : Migration
    {
        private const string ComAcentoMaiusculo = "ÁÀÂÃÄÅÉÈÊËÍÌÎÏÓÒÔÕÖÚÙÛÜÇÑÝ";
        private const string SemAcentoMaiusculo = "AAAAAAEEEEIIIIOOOOOUUUUCNY";
        private const string ComAcento = "áàâãäåéèêëíìîïóòôõöúùûüçñý";
        private const string SemAcento = "aaaaaaeeeeiiiiooooouuuucny";

        /// <summary>zalek_normalizar(x) do contrato (docs/11 §5), escrita por extenso.</summary>
        private static string N(string coluna) =>
            $"translate(lower(translate(btrim({coluna}), '{ComAcentoMaiusculo}', '{SemAcentoMaiusculo}')), '{ComAcento}', '{SemAcento}')";

        private static string T(string expressao) => $"NULLIF({expressao}, '')";

        /// <summary>PRD-0001: quatro dígitos com zero à esquerda; acima de 9999 cresce naturalmente (lpad sozinho truncaria).</summary>
        private static string Formatar(string prefixo, string numero) =>
            $"'{prefixo}' || lpad({numero}::text, greatest(4, length({numero}::text)), '0')";

        // Produtos e matérias-primas não têm data de criação gravada. Ordem usada como aproximação, determinística:
        // produtos pelo primeiro orçamento em que aparecem; matérias-primas pelo primeiro movimento de estoque (o cadastro
        // registra o saldo inicial); os nunca usados/movimentados vêm depois; desempate por nome (COLLATE "C") e por id.
        private static readonly string BackfillUp = $"""
            WITH uso AS (
                SELECT i.produto_id, min(o.criado_em) AS primeiro
                FROM itens_orcamento i JOIN orcamentos o ON o.id = i.orcamento_id
                GROUP BY i.produto_id),
            ordem AS (
                SELECT p.id, row_number() OVER (ORDER BY u.primeiro NULLS LAST, p.nome COLLATE "C", p.id) AS n
                FROM produtos p LEFT JOIN uso u ON u.produto_id = p.id)
            UPDATE produtos p SET referencia = {Formatar("PRD-", "ordem.n")} FROM ordem WHERE ordem.id = p.id;

            WITH movimento AS (
                SELECT materia_prima_id, min(criado_em) AS primeiro
                FROM movimentos_materias_primas GROUP BY materia_prima_id),
            ordem AS (
                SELECT m.id, row_number() OVER (ORDER BY v.primeiro NULLS LAST, m.nome COLLATE "C", m.id) AS n
                FROM materias_primas m LEFT JOIN movimento v ON v.materia_prima_id = m.id)
            UPDATE materias_primas m SET referencia = {Formatar("MP-", "ordem.n")} FROM ordem WHERE ordem.id = m.id;

            UPDATE itens_orcamento i SET produto_referencia = p.referencia FROM produtos p WHERE p.id = i.produto_id;
            UPDATE itens_pedido i SET produto_referencia = p.referencia FROM produtos p WHERE p.id = i.produto_id;

            UPDATE produtos SET busca_normalizada = concat_ws(' ', {T(N("nome"))}, {T(N("descricao_base"))}, {T(N("referencia"))});
            UPDATE materias_primas SET busca_normalizada = concat_ws(' ', {T(N("nome"))}, {T(N("referencia"))});

            SELECT setval('seq_referencia_produto', GREATEST((SELECT count(*) FROM produtos), 1), (SELECT count(*) > 0 FROM produtos));
            SELECT setval('seq_referencia_materia_prima', GREATEST((SELECT count(*) FROM materias_primas), 1), (SELECT count(*) > 0 FROM materias_primas));
            """;

        /// <summary>Volta a busca à composição da M1 (sem referência).</summary>
        private static readonly string BackfillDown = $"""
            UPDATE produtos SET busca_normalizada = concat_ws(' ', {T(N("nome"))}, {T(N("descricao_base"))});
            UPDATE materias_primas SET busca_normalizada = concat_ws(' ', {T(N("nome"))});
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence<int>(
                name: "seq_referencia_materia_prima");

            migrationBuilder.CreateSequence<int>(
                name: "seq_referencia_produto");

            // Referência nasce nula, é preenchida pelo backfill e só então vira NOT NULL com índice único.
            migrationBuilder.AddColumn<string>(
                name: "referencia",
                table: "produtos",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "referencia",
                table: "materias_primas",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "produto_referencia",
                table: "itens_pedido",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "produto_referencia",
                table: "itens_orcamento",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.Sql(BackfillUp);

            migrationBuilder.AlterColumn<string>(
                name: "referencia",
                table: "produtos",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "referencia",
                table: "materias_primas",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_produtos_referencia",
                table: "produtos",
                column: "referencia",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_materias_primas_referencia",
                table: "materias_primas",
                column: "referencia",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_produtos_referencia",
                table: "produtos");

            migrationBuilder.DropIndex(
                name: "ux_materias_primas_referencia",
                table: "materias_primas");

            migrationBuilder.Sql(BackfillDown);

            migrationBuilder.DropColumn(
                name: "referencia",
                table: "produtos");

            migrationBuilder.DropColumn(
                name: "referencia",
                table: "materias_primas");

            migrationBuilder.DropColumn(
                name: "produto_referencia",
                table: "itens_pedido");

            migrationBuilder.DropColumn(
                name: "produto_referencia",
                table: "itens_orcamento");

            migrationBuilder.DropSequence(
                name: "seq_referencia_materia_prima");

            migrationBuilder.DropSequence(
                name: "seq_referencia_produto");
        }
    }
}

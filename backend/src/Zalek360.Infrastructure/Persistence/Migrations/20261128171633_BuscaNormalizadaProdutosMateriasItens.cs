using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zalek360.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BuscaNormalizadaProdutosMateriasItens : Migration
    {
        private const string ComAcentoMaiusculo = "ÁÀÂÃÄÅÉÈÊËÍÌÎÏÓÒÔÕÖÚÙÛÜÇÑÝ";
        private const string SemAcentoMaiusculo = "AAAAAAEEEEIIIIOOOOOUUUUCNY";
        private const string ComAcento = "áàâãäåéèêëíìîïóòôõöúùûüçñý";
        private const string SemAcento = "aaaaaaeeeeiiiiooooouuuucny";

        /// <summary>zalek_normalizar(x) do contrato, escrita por extenso (literal, sem depender de código que possa mudar).</summary>
        private static string N(string coluna) =>
            $"translate(lower(translate(btrim({coluna}), '{ComAcentoMaiusculo}', '{SemAcentoMaiusculo}')), '{ComAcento}', '{SemAcento}')";

        /// <summary>Termo omitido quando nulo ou vazio, como o string.Join do domínio sobre termos não vazios.</summary>
        private static string T(string expressao) => $"NULLIF({expressao}, '')";

        private static readonly string BackfillUp = $"""
            UPDATE produtos SET busca_normalizada = concat_ws(' ', {T(N("nome"))}, {T(N("descricao_base"))});
            UPDATE materias_primas SET busca_normalizada = concat_ws(' ', {T(N("nome"))});
            UPDATE itens_orcamento SET produto_nome_normalizado = coalesce({N("produto_nome")}, '');
            UPDATE clientes SET busca_normalizada = concat_ws(' ',
                {T(N("nome_razao_social"))}, {T(N("nome_fantasia"))}, {T(N("contato_nome"))},
                {T("email")}, {T("cpf_cnpj")}, {T("telefone")}, {T("whatsapp")},
                {T(N("inscricao_estadual"))}, {T(N("endereco_cidade"))});
            """;

        private static readonly string BackfillDown = $"""
            UPDATE clientes SET busca_normalizada = concat_ws(' ',
                {T(N("nome_razao_social"))}, {T(N("nome_fantasia"))}, {T(N("contato_nome"))},
                {T("email")}, {T("cpf_cnpj")}, {T("telefone")}, {T("whatsapp")});
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:pg_trgm", ",,");

            migrationBuilder.AddColumn<string>(
                name: "busca_normalizada",
                table: "produtos",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "busca_normalizada",
                table: "materias_primas",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "produto_nome_normalizado",
                table: "itens_orcamento",
                type: "text",
                nullable: false,
                defaultValue: "");

            // Backfill com a expressão obrigatória da seção 5 do docs/11 (maiúsculas acentuadas traduzidas antes do lower,
            // pois o banco pode ter ctype C). Mesma composição do domínio; testado em BuscaNormalizadaPostgresTests.
            // Só as colunas de busca são gravadas: versao e auditoria ficam intactas.
            migrationBuilder.Sql(BackfillUp);

            migrationBuilder.CreateIndex(
                name: "ix_produtos_busca_normalizada",
                table: "produtos",
                column: "busca_normalizada")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_materias_primas_busca_normalizada",
                table: "materias_primas",
                column: "busca_normalizada")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_itens_orcamento_produto_nome_normalizado",
                table: "itens_orcamento",
                column: "produto_nome_normalizado")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "ix_clientes_busca_normalizada",
                table: "clientes",
                column: "busca_normalizada")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_produtos_busca_normalizada",
                table: "produtos");

            migrationBuilder.DropIndex(
                name: "ix_materias_primas_busca_normalizada",
                table: "materias_primas");

            migrationBuilder.DropIndex(
                name: "ix_itens_orcamento_produto_nome_normalizado",
                table: "itens_orcamento");

            migrationBuilder.DropIndex(
                name: "ix_clientes_busca_normalizada",
                table: "clientes");

            // Clientes voltam à composição anterior (sem inscrição estadual e cidade).
            migrationBuilder.Sql(BackfillDown);

            migrationBuilder.DropColumn(
                name: "busca_normalizada",
                table: "produtos");

            migrationBuilder.DropColumn(
                name: "busca_normalizada",
                table: "materias_primas");

            migrationBuilder.DropColumn(
                name: "produto_nome_normalizado",
                table: "itens_orcamento");

            migrationBuilder.AlterDatabase()
                .OldAnnotation("Npgsql:PostgresExtension:pg_trgm", ",,");
        }
    }
}

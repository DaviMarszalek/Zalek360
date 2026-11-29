using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zalek360.Application.Dtos;
using Zalek360.Domain.Common;
using Zalek360.Domain.Entities;
using Zalek360.Infrastructure.Persistence;

namespace Zalek360.Tests.Integracao;

/// <summary>Item 8 (M2): referências de produto e matéria-prima, sequências, snapshots nos itens e busca.</summary>
public sealed class ReferenciasPostgresTests
{
    private const string MigrationAnterior = "20261128171633_BuscaNormalizadaProdutosMateriasItens";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    [PostgresFact]
    public async Task Upgrade_gera_referencias_por_ordem_de_uso_preenche_snapshots_busca_e_sequencias()
    {
        await using var banco = await BancoTemporario.CriarAsync("referencias_upgrade_test_");
        await using (var antes = banco.Contexto()) await antes.GetService<IMigrator>().MigrateAsync(MigrationAnterior);

        var usuario = Guid.NewGuid(); var cliente = Guid.NewGuid();
        // Produtos: "Zeta" usado primeiro, "Alfa" usado depois, "Beta" e "Gama" nunca usados (desempate por nome).
        var zeta = Guid.NewGuid(); var alfa = Guid.NewGuid(); var beta = Guid.NewGuid(); var gama = Guid.NewGuid();
        // Matérias: "Linha" movimentada primeiro, "Agulha" depois, "Botão" sem movimento.
        var linha = Guid.NewGuid(); var agulha = Guid.NewGuid(); var botao = Guid.NewGuid();
        var orcAntigo = Guid.NewGuid(); var orcNovo = Guid.NewGuid(); var pedido = Guid.NewGuid();
        var itemZeta = Guid.NewGuid(); var itemAlfa = Guid.NewGuid(); var itemPedido = Guid.NewGuid();
        await using (var conexao = new NpgsqlConnection(banco.Conexao))
        {
            await conexao.OpenAsync();
            await using var cmd = new NpgsqlCommand("""
                INSERT INTO usuarios (id, nome, email, senha_hash, perfil, ativo, criado_em)
                VALUES (@usuario, 'Legado', 'legado@teste.local', 'x', 'Gestor', true, now());
                INSERT INTO clientes (id, tipo_pessoa, cpf_cnpj, nome_razao_social, busca_normalizada, versao, data_cadastro)
                VALUES (@cliente, 'PessoaJuridica', '38221907000153', 'Cliente', 'cliente', 1, now());
                INSERT INTO produtos (id, nome, categoria, descricao_base, ativo, versao, busca_normalizada) VALUES
                    (@zeta, 'Zeta Polo', 'Camiseta', 'Piquet', true, 3, 'zeta polo piquet'),
                    (@alfa, 'Alfa Caneca', 'Caneca', NULL, true, 1, 'alfa caneca'),
                    (@gama, 'Gama Boné', 'Boné', NULL, false, 1, 'gama bone'),
                    (@beta, 'Beta Squeeze', 'Squeeze', NULL, true, 2, 'beta squeeze');
                INSERT INTO materias_primas (id, nome, unidade, quantidade_disponivel, saldo_reservado, estoque_minimo, ativo, versao, busca_normalizada) VALUES
                    (@linha, 'Linha Branca', 'un', 5, 0, 0, true, 4, 'linha branca'),
                    (@agulha, 'Agulha', 'un', 5, 0, 0, true, 1, 'agulha'),
                    (@botao, 'Botão', 'un', 0, 0, 0, true, 1, 'botao');
                INSERT INTO movimentos_materias_primas (id, materia_prima_id, variacao, tipo, criado_em) VALUES
                    (gen_random_uuid(), @linha, 5, 'Ajuste', TIMESTAMPTZ '2026-01-01 10:00Z'),
                    (gen_random_uuid(), @agulha, 5, 'Ajuste', TIMESTAMPTZ '2026-02-01 10:00Z');
                INSERT INTO orcamentos (id, numero, cliente_id, responsavel_id, data_criacao, validade, prazo_estimado, situacao,
                    subtotal_produtos, valor_personalizacao, desconto, valor_total, versao, criado_em) VALUES
                    (@orcAntigo, 1, @cliente, @usuario, DATE '2026-01-01', DATE '2026-01-15', 5, 'Aprovado', 10, 0, 0, 10, 2, TIMESTAMPTZ '2026-01-01 09:00Z'),
                    (@orcNovo, 2, @cliente, @usuario, DATE '2026-03-01', DATE '2026-03-15', 5, 'EmElaboracao', 10, 0, 0, 10, 1, TIMESTAMPTZ '2026-03-01 09:00Z');
                INSERT INTO itens_orcamento (id, orcamento_id, ordem, produto_id, produto_nome, produto_nome_normalizado, quantidade, valor_unitario,
                    valor_personalizacao_unit, subtotal_produto, total_personalizacao, valor_total, tipo_personalizacao, cor_peca) VALUES
                    (@itemZeta, @orcAntigo, 1, @zeta, 'Zeta Polo (nome antigo)', 'zeta polo (nome antigo)', 1, 10, 0, 10, 0, 10, 'Bordado', 'Azul'),
                    (@itemAlfa, @orcNovo, 1, @alfa, 'Alfa Caneca', 'alfa caneca', 1, 10, 0, 10, 0, 10, 'Laser', 'Branca');
                INSERT INTO pedidos (id, numero, orcamento_origem_id, cliente_id, responsavel_id, situacao, data_pedido, prazo_estimado, prazo_entrega,
                    subtotal_produtos, valor_personalizacao, desconto, valor_total, versao, data_criacao)
                VALUES (@pedido, 1, @orcAntigo, @cliente, @usuario, 'Aberto', DATE '2026-01-02', 5, DATE '2026-01-10', 10, 0, 0, 10, 1, TIMESTAMPTZ '2026-01-02 09:00Z');
                INSERT INTO itens_pedido (id, pedido_id, item_orcamento_origem_id, ordem, produto_id, produto_nome, quantidade, valor_unitario,
                    valor_personalizacao_unit, subtotal_produto, total_personalizacao, valor_total, tipo_personalizacao, cor_peca)
                VALUES (@itemPedido, @pedido, @itemZeta, 1, @zeta, 'Zeta Polo (nome antigo)', 1, 10, 0, 10, 0, 10, 'Bordado', 'Azul');
                """, conexao);
            foreach (var (nome, valor) in new (string, Guid)[]
            {
                ("usuario", usuario), ("cliente", cliente), ("zeta", zeta), ("alfa", alfa), ("beta", beta), ("gama", gama),
                ("linha", linha), ("agulha", agulha), ("botao", botao), ("orcAntigo", orcAntigo), ("orcNovo", orcNovo),
                ("pedido", pedido), ("itemZeta", itemZeta), ("itemAlfa", itemAlfa), ("itemPedido", itemPedido)
            }) cmd.Parameters.AddWithValue(nome, valor);
            await cmd.ExecuteNonQueryAsync();
        }

        await using (var db = banco.Contexto())
        {
            await db.GetService<IMigrator>().MigrateAsync();
            var produtos = await db.Produtos.AsNoTracking().ToDictionaryAsync(x => x.Id);
            Assert.Equal("PRD-0001", produtos[zeta].Referencia);
            Assert.Equal("PRD-0002", produtos[alfa].Referencia);
            Assert.Equal("PRD-0003", produtos[beta].Referencia);
            Assert.Equal("PRD-0004", produtos[gama].Referencia);
            Assert.Equal(new[] { 1, 1, 2, 3 }, produtos.Values.Select(x => x.Versao).OrderBy(x => x));
            foreach (var p in produtos.Values)
                Assert.Equal(Produto.Criar(p.Nome, p.Categoria, p.DescricaoBase, referencia: p.Referencia).BuscaNormalizada, p.BuscaNormalizada);
            Assert.Equal("zeta polo piquet prd-0001", produtos[zeta].BuscaNormalizada);

            var materias = await db.MateriasPrimas.AsNoTracking().ToDictionaryAsync(x => x.Id);
            Assert.Equal("MP-0001", materias[linha].Referencia);
            Assert.Equal("MP-0002", materias[agulha].Referencia);
            Assert.Equal("MP-0003", materias[botao].Referencia);
            Assert.Equal("linha branca mp-0001", materias[linha].BuscaNormalizada);
            Assert.Equal(4, materias[linha].Versao);

            var itens = await db.ItensOrcamento.AsNoTracking().ToDictionaryAsync(x => x.Id);
            Assert.Equal("PRD-0001", itens[itemZeta].ProdutoReferencia);
            Assert.Equal("Zeta Polo (nome antigo)", itens[itemZeta].ProdutoNome);
            Assert.Equal("PRD-0002", itens[itemAlfa].ProdutoReferencia);
            Assert.Equal("PRD-0001", (await db.ItensPedido.AsNoTracking().SingleAsync()).ProdutoReferencia);
        }

        await using var verificacao = new NpgsqlConnection(banco.Conexao);
        await verificacao.OpenAsync();
        Assert.Equal(5L, await EscalarAsync(verificacao, "SELECT nextval('seq_referencia_produto')"));
        Assert.Equal(4L, await EscalarAsync(verificacao, "SELECT nextval('seq_referencia_materia_prima')"));
        Assert.Equal(2L, await EscalarAsync(verificacao, """
            SELECT count(*) FROM pg_indexes WHERE indexname IN ('ux_produtos_referencia', 'ux_materias_primas_referencia') AND indexdef LIKE 'CREATE UNIQUE%'
            """));
        Assert.Equal(2L, await EscalarAsync(verificacao, """
            SELECT count(*) FROM information_schema.columns
            WHERE column_name = 'referencia' AND table_name IN ('produtos', 'materias_primas') AND is_nullable = 'NO' AND column_default IS NULL
            """));
    }

    [PostgresFact]
    public async Task Api_gera_referencia_pela_sequencia_aceita_editada_recusa_duplicada_e_guarda_snapshot_no_item()
    {
        await using var banco = await BancoTemporario.CriarAsync("referencias_api_test_");
        await using (var db = banco.Contexto()) await db.Database.MigrateAsync();
        await using var f = new ApiPdfFactory(postgres: banco.Conexao);
        await f.PrepararSeedAsync();
        using var c = await PropostaApiTests.Login(f);

        // O seed grava PRD-0001..PRD-0008 sem usar a sequência: a geração pula as ocupadas.
        var gerado = await Ler<ProdutoDto>(await c.PostAsJsonAsync("/api/produtos", new ProdutoRequest("Produto gerado", "Caneca", null)));
        Assert.Equal("PRD-0009", gerado.Referencia);
        var editado = await Ler<ProdutoDto>(await c.PostAsJsonAsync("/api/produtos", new ProdutoRequest("Produto editado", "Caneca", null, Referencia: " cn-01 ")));
        Assert.Equal("CN-01", editado.Referencia);

        var duplicada = await c.PostAsJsonAsync("/api/produtos", new ProdutoRequest("Outro produto", "Caneca", null, Referencia: "prd-0009"));
        Assert.Equal(HttpStatusCode.Conflict, duplicada.StatusCode);
        using (var erro = JsonDocument.Parse(await duplicada.Content.ReadAsStringAsync()))
        {
            Assert.Equal(CodigosErro.ReferenciaDuplicada, erro.RootElement.GetProperty("code").GetString());
            Assert.True(erro.RootElement.GetProperty("errors").TryGetProperty("referencia", out _));
        }
        var invalida = await c.PostAsJsonAsync("/api/produtos", new ProdutoRequest("Outro produto", "Caneca", null, Referencia: "PRD 10"));
        Assert.Equal(HttpStatusCode.BadRequest, invalida.StatusCode);
        Assert.Contains("referencia", await invalida.Content.ReadAsStringAsync());

        // Edição sem referência mantém a atual; com referência, troca (e a busca acompanha).
        var mantido = await Ler<ProdutoDto>(await c.PutAsJsonAsync($"/api/produtos/{gerado.Id}",
            new ProdutoRequest("Produto gerado", "Caneca", "Nova descrição", Versao: gerado.Versao)));
        Assert.Equal("PRD-0009", mantido.Referencia);
        var trocado = await Ler<ProdutoDto>(await c.PutAsJsonAsync($"/api/produtos/{gerado.Id}",
            new ProdutoRequest("Produto gerado", "Caneca", "Nova descrição", Versao: mantido.Versao, Referencia: "ABC-123")));
        Assert.Equal("ABC-123", trocado.Referencia);
        Assert.Equal(HttpStatusCode.Conflict, (await c.PutAsJsonAsync($"/api/produtos/{editado.Id}",
            new ProdutoRequest("Produto editado", "Caneca", null, Versao: editado.Versao, Referencia: "abc-123"))).StatusCode);
        var copia = await Ler<ProdutoDto>(await c.PostAsJsonAsync($"/api/produtos/{trocado.Id}/duplicar", new DuplicarProdutoRequest("Cópia gerada")));
        Assert.Equal("PRD-0010", copia.Referencia);

        var mp1 = await Ler<MateriaPrimaDto>(await c.PostAsJsonAsync("/api/estoque/materias-primas", new MateriaPrimaRequest("Material A", "un", 1, 0)));
        var mp2 = await Ler<MateriaPrimaDto>(await c.PostAsJsonAsync("/api/estoque/materias-primas", new MateriaPrimaRequest("Material B", "un", 1, 0, "mp-0002")));
        var mp3 = await Ler<MateriaPrimaDto>(await c.PostAsJsonAsync("/api/estoque/materias-primas", new MateriaPrimaRequest("Material C", "un", 1, 0)));
        Assert.Equal(("MP-0001", "MP-0002", "MP-0003"), (mp1.Referencia, mp2.Referencia, mp3.Referencia));
        var mpDuplicada = await c.PostAsJsonAsync("/api/estoque/materias-primas", new MateriaPrimaRequest("Material D", "un", 1, 0, "MP-0001"));
        Assert.Equal(HttpStatusCode.Conflict, mpDuplicada.StatusCode);
        Assert.Contains(CodigosErro.ReferenciaDuplicada, await mpDuplicada.Content.ReadAsStringAsync());
        var mpMantida = await Ler<MateriaPrimaDto>(await c.PutAsJsonAsync($"/api/estoque/materias-primas/{mp1.Id}", new MateriaPrimaRequest("Material A1", "un", 1, 0)));
        Assert.Equal("MP-0001", mpMantida.Referencia);

        Guid clienteId;
        using (var scope = f.Services.CreateScope())
            clienteId = await scope.ServiceProvider.GetRequiredService<ZalekDbContext>().Clientes.Select(x => x.Id).FirstAsync();
        var item = new ItemOrcamentoRequest(null, trocado.Id, null, 2, 40, 5, "DTF", "Preta", null, null, null, null, null, []);
        var orcamento = await Ler<OrcamentoDetalheDto>(await c.PostAsJsonAsync("/api/orcamentos",
            new OrcamentoRequest(clienteId, null, f.Relogio.HojeLocal.AddDays(10), 5, null, null, 0, [item], null)));
        Assert.Equal("ABC-123", Assert.Single(orcamento.Itens).ProdutoReferencia);

        // Snapshot: trocar a referência do produto não altera o item já incluído.
        var depois = await Ler<ProdutoDto>(await c.GetAsync($"/api/produtos/{trocado.Id}"));
        await Ler<ProdutoDto>(await c.PutAsJsonAsync($"/api/produtos/{trocado.Id}",
            new ProdutoRequest("Produto gerado", "Caneca", null, Versao: depois.Versao, Referencia: "XYZ-9")));
        var relido = await Ler<OrcamentoDetalheDto>(await c.GetAsync($"/api/orcamentos/{orcamento.Id}"));
        Assert.Equal("ABC-123", Assert.Single(relido.Itens).ProdutoReferencia);
    }

    private static async Task<T> Ler<T>(HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, $"HTTP {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private static async Task<long> EscalarAsync(NpgsqlConnection conexao, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, conexao);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync());
    }

    private sealed class BancoTemporario : IAsyncDisposable
    {
        private readonly string _administracao;
        private readonly string _nome;
        public string Conexao { get; }

        private BancoTemporario(string administracao, string nome)
        {
            _administracao = administracao;
            _nome = nome;
            Conexao = new NpgsqlConnectionStringBuilder(administracao) { Database = nome }.ConnectionString;
        }

        public static async Task<BancoTemporario> CriarAsync(string prefixo)
        {
            var banco = new BancoTemporario(Environment.GetEnvironmentVariable("ZALEK_TEST_POSTGRES")!, prefixo + Guid.NewGuid().ToString("N"));
            await using var conexao = new NpgsqlConnection(banco._administracao);
            await conexao.OpenAsync();
            // Nome gerado internamente; nunca usa o banco da conexão de administração.
            await using var cmd = new NpgsqlCommand($"CREATE DATABASE {banco._nome}", conexao) { CommandTimeout = 120 };
            await cmd.ExecuteNonQueryAsync();
            return banco;
        }

        public ZalekDbContext Contexto() => new(new DbContextOptionsBuilder<ZalekDbContext>().UseNpgsql(Conexao).Options);

        public async ValueTask DisposeAsync()
        {
            await using var conexao = new NpgsqlConnection(_administracao);
            await conexao.OpenAsync();
            await using var cmd = new NpgsqlCommand($"DROP DATABASE IF EXISTS {_nome} WITH (FORCE)", conexao) { CommandTimeout = 120 };
            await cmd.ExecuteNonQueryAsync();
        }
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Zalek360.Domain.Common;
using Zalek360.Domain.Entities;
using Zalek360.Domain.Enums;
using Zalek360.Infrastructure.Persistence;
using Zalek360.Tests.Suporte;

namespace Zalek360.Tests.Integracao;

/// <summary>Paridade C# × SQL da normalização de busca (docs/11 §5) e backfill da migration BuscaNormalizadaProdutosMateriasItens.</summary>
public sealed class BuscaNormalizadaPostgresTests
{
    private const string MigrationAnterior = "20261125001901_ModelosEEnviosProposta";

    /// <summary>Cópia literal da expressão obrigatória do contrato (docs/11-plano-agentes.md, seção 5).</summary>
    private const string ExpressaoContrato =
        "translate(lower(translate(btrim(@x), 'ÁÀÂÃÄÅÉÈÊËÍÌÎÏÓÒÔÕÖÚÙÛÜÇÑÝ', 'AAAAAAEEEEIIIIOOOOOUUUUCNY')), " +
        "'áàâãäåéèêëíìîïóòôõöúùûüçñý', 'aaaaaaeeeeiiiiooooouuuucny')";

    private static readonly string[] Amostras =
    {
        "ÁÀÂÃÄÅ ÉÈÊË ÍÌÎÏ ÓÒÔÕÖ ÚÙÛÜ Ç Ñ Ý",
        "áàâãäå éèêë íìîï óòôõö úùûü ç ñ ý",
        "AÇAÍ & CIA. ÑANDU",
        "  São José dos Pinhais  ",
        "   ",
        "",
        "Camiseta Polo 100% algodão",
        "texto sem acento",
        "TEXTO SEM ACENTO 123-ABC/SC",
        "Coração, maçã e PIÑA colada",
    };

    [PostgresFact]
    public async Task Expressao_sql_do_contrato_equivale_a_TextoBusca_em_banco_utf8_e_em_ctype_C()
    {
        await using var utf8 = await BancoTemporario.CriarAsync("busca_utf8_test_", null);
        await using var ctypeC = await BancoTemporario.CriarAsync("busca_ctypec_test_", "TEMPLATE template0 ENCODING 'UTF8' LC_COLLATE 'C' LC_CTYPE 'C'");
        foreach (var banco in new[] { utf8, ctypeC })
        {
            await using var conexao = new NpgsqlConnection(banco.Conexao);
            await conexao.OpenAsync();
            foreach (var amostra in Amostras)
            {
                await using var cmd = new NpgsqlCommand("SELECT " + ExpressaoContrato, conexao);
                cmd.Parameters.AddWithValue("x", amostra);
                Assert.Equal(TextoBusca.Normalizar(amostra), (string)(await cmd.ExecuteScalarAsync())!);
            }
        }
    }

    [PostgresFact]
    public async Task Upgrade_preenche_colunas_de_busca_igual_ao_dominio_sem_alterar_versao_nem_dados()
    {
        await using var banco = await BancoTemporario.CriarAsync("busca_upgrade_test_", null);
        await using (var antes = banco.Contexto())
            await antes.GetService<IMigrator>().MigrateAsync(MigrationAnterior);

        var usuario = Guid.NewGuid();
        var pj = Guid.NewGuid(); var pf = Guid.NewGuid();
        var produtoComDescricao = Guid.NewGuid(); var produtoSemDescricao = Guid.NewGuid();
        var materia = Guid.NewGuid(); var orcamento = Guid.NewGuid();
        var itemA = Guid.NewGuid(); var itemB = Guid.NewGuid();
        await using (var conexao = new NpgsqlConnection(banco.Conexao))
        {
            await conexao.OpenAsync();
            await using var cmd = new NpgsqlCommand("""
                INSERT INTO usuarios (id, nome, email, senha_hash, perfil, ativo, criado_em)
                VALUES (@usuario, 'Legado', 'legado@teste.local', 'x', 'Gestor', true, now());
                INSERT INTO clientes (id, tipo_pessoa, cpf_cnpj, nome_razao_social, nome_fantasia, inscricao_estadual, contato_nome,
                    contato_cargo, telefone, whatsapp, email, endereco_cidade, endereco_uf, busca_normalizada, versao, data_cadastro)
                VALUES (@pj, 'PessoaJuridica', @cnpj, 'AÇAÍ & CIA. ÑANDU Ltda.', 'Ótica Ímpar', '254.123.ABC', 'José Conceição',
                        'Compras', '4730001122', '47999887766', 'compras@acai.com.br', 'SÃO JOSÉ', 'SC', 'valor antigo', 7, now()),
                       (@pf, 'PessoaFisica', @cpf, 'João Martins', NULL, NULL, NULL,
                        NULL, NULL, '47996547781', NULL, NULL, NULL, 'joao martins', 3, now());
                INSERT INTO produtos (id, nome, categoria, descricao_base, ativo, versao)
                VALUES (@produtoComDescricao, 'CANECA Térmica', 'Caneca', 'Inox 473 ml, TAMPA Rosqueável', true, 4),
                       (@produtoSemDescricao, 'Boné Trucker', 'Boné', NULL, false, 2);
                INSERT INTO materias_primas (id, nome, unidade, quantidade_disponivel, saldo_reservado, estoque_minimo, ativo, versao)
                VALUES (@materia, 'Tinta ÁGUA Ñ', 'un', 5, 0, 1, true, 9);
                INSERT INTO orcamentos (id, numero, cliente_id, responsavel_id, data_criacao, validade, prazo_estimado, situacao,
                    subtotal_produtos, valor_personalizacao, desconto, valor_total, versao, criado_em)
                VALUES (@orcamento, 900, @pj, @usuario, DATE '2026-11-01', DATE '2026-11-15', 10, 'EmElaboracao', 20, 0, 0, 20, 5, now());
                INSERT INTO itens_orcamento (id, orcamento_id, ordem, produto_id, produto_nome, quantidade, valor_unitario,
                    valor_personalizacao_unit, subtotal_produto, total_personalizacao, valor_total, tipo_personalizacao, cor_peca)
                VALUES (@itemA, @orcamento, 1, @produtoComDescricao, '  CANECA Térmica', 1, 10, 0, 10, 0, 10, 'Laser', 'Preta'),
                       (@itemB, @orcamento, 2, @produtoSemDescricao, 'Boné Trucker', 1, 10, 0, 10, 0, 10, 'Bordado', 'Azul');
                """, conexao);
            foreach (var (nome, valor) in new (string, object)[]
            {
                ("usuario", usuario), ("pj", pj), ("pf", pf), ("cnpj", Dados.CnpjAcademia), ("cpf", Dados.CpfJoao),
                ("produtoComDescricao", produtoComDescricao), ("produtoSemDescricao", produtoSemDescricao), ("materia", materia),
                ("orcamento", orcamento), ("itemA", itemA), ("itemB", itemB)
            }) cmd.Parameters.AddWithValue(nome, valor);
            await cmd.ExecuteNonQueryAsync();
        }

        await using var db = banco.Contexto();
        await db.GetService<IMigrator>().MigrateAsync();

        var clientes = await db.Clientes.AsNoTracking().OrderBy(x => x.Versao).ToListAsync();
        Assert.Equal(new[] { 3, 7 }, clientes.Select(x => x.Versao));
        foreach (var c in clientes)
            Assert.Equal(Cliente.Criar(DadosDe(c), Dados.Agora, Dados.UsuarioId).BuscaNormalizada, c.BuscaNormalizada);
        // Depois da M5 a composição continua com dígitos da IE, endereços e contatos (o valor da M1 é prefixo).
        Assert.StartsWith("acai & cia. nandu ltda. otica impar jose conceicao compras@acai.com.br 38221907000153 4730001122 47999887766 254.123.abc sao jose 254123 sao jose jose conceicao",
            clientes.Single(x => x.Id == pj).BuscaNormalizada);
        Assert.Equal($"joao martins {Dados.CpfJoao} 47996547781 47996547781", clientes.Single(x => x.Id == pf).BuscaNormalizada);

        var produtos = await db.Produtos.AsNoTracking().ToListAsync();
        foreach (var p in produtos)
            Assert.Equal(Produto.Criar(p.Nome, p.Categoria, p.DescricaoBase, referencia: p.Referencia).BuscaNormalizada, p.BuscaNormalizada);
        // Depois da M2 a referência entra por último (os dois produtos são usados no mesmo orçamento: desempate por nome).
        Assert.Equal("caneca termica inox 473 ml, tampa rosqueavel prd-0002", produtos.Single(x => x.Id == produtoComDescricao).BuscaNormalizada);
        Assert.Equal("bone trucker prd-0001", produtos.Single(x => x.Id == produtoSemDescricao).BuscaNormalizada);
        Assert.Equal(new[] { 2, 4 }, produtos.Select(x => x.Versao).OrderBy(x => x));

        var mp = await db.MateriasPrimas.AsNoTracking().SingleAsync();
        Assert.Equal(MateriaPrima.Criar(mp.Nome, mp.Unidade, 0, 0, mp.Referencia).BuscaNormalizada, mp.BuscaNormalizada);
        Assert.Equal("tinta agua n mp-0001", mp.BuscaNormalizada);
        Assert.Equal(9, mp.Versao);

        var itens = await db.ItensOrcamento.AsNoTracking().OrderBy(x => x.Ordem).ToListAsync();
        foreach (var i in itens) Assert.Equal(TextoBusca.Normalizar(i.ProdutoNome), i.ProdutoNomeNormalizado);
        Assert.Equal(new[] { "caneca termica", "bone trucker" }, itens.Select(x => x.ProdutoNomeNormalizado));
        Assert.Equal(5, await db.Orcamentos.Select(x => x.Versao).SingleAsync());

        await using var verificacao = new NpgsqlConnection(banco.Conexao);
        await verificacao.OpenAsync();
        await using (var ext = new NpgsqlCommand("SELECT count(*) FROM pg_extension WHERE extname = 'pg_trgm'", verificacao))
            Assert.Equal(1L, (long)(await ext.ExecuteScalarAsync())!);
        await using var indices = new NpgsqlCommand("""
            SELECT indexname FROM pg_indexes
            WHERE schemaname = 'public' AND indexdef LIKE '%USING gin%gin_trgm_ops%' ORDER BY indexname
            """, verificacao);
        var nomes = new List<string>();
        await using (var leitor = await indices.ExecuteReaderAsync())
            while (await leitor.ReadAsync()) nomes.Add(leitor.GetString(0));
        Assert.Equal(new[]
        {
            "ix_clientes_busca_normalizada", "ix_itens_orcamento_produto_nome_normalizado",
            "ix_materias_primas_busca_normalizada", "ix_produtos_busca_normalizada"
        }, nomes);
    }

    private static DadosCliente DadosDe(Cliente c) => new(
        c.TipoPessoa, c.Documento, c.NomeRazaoSocial, c.NomeFantasia, c.InscricaoEstadual, c.ContatoNome, c.ContatoCargo,
        c.Telefone, c.WhatsApp, c.Email, c.EnderecoCep, c.EnderecoLogradouro, c.EnderecoNumero, c.EnderecoComplemento,
        c.EnderecoBairro, c.EnderecoCidade, c.EnderecoUf);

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

        public static async Task<BancoTemporario> CriarAsync(string prefixo, string? opcoes)
        {
            var banco = new BancoTemporario(Environment.GetEnvironmentVariable("ZALEK_TEST_POSTGRES")!, prefixo + Guid.NewGuid().ToString("N"));
            await using var conexao = new NpgsqlConnection(banco._administracao);
            await conexao.OpenAsync();
            // Nome e opções gerados internamente; nunca usa o banco da conexão de administração.
            await using var cmd = new NpgsqlCommand($"CREATE DATABASE {banco._nome} {opcoes}", conexao) { CommandTimeout = 120 };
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

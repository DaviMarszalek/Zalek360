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
using Zalek360.Domain.Entities;
using Zalek360.Infrastructure.Persistence;

namespace Zalek360.Tests.Integracao;

/// <summary>Item 9 (M6): agrupamento conservador dos textos existentes e associação dos itens às listas gerenciáveis.</summary>
public sealed class ListasGerenciaveisPostgresTests
{
    private const string MigrationAnterior = "20261129012805_EnderecosEContatosCliente";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    [PostgresFact]
    public async Task Upgrade_agrupa_textos_por_chave_escolhe_grafia_mais_frequente_e_liga_itens_sem_alterar_textos()
    {
        await using var banco = await BancoTemporario.CriarAsync("listas_upgrade_test_");
        await using (var antes = banco.Contexto()) await antes.GetService<IMigrator>().MigrateAsync(MigrationAnterior);
        var ids = Enumerable.Range(0, 12).Select(_ => Guid.NewGuid()).ToArray();
        // ids: 0 usuário, 1 cliente, 2 produto, 3 orçamento, 4 pedido, 5..10 itens de orçamento, 11 item de pedido.
        await using (var conexao = new NpgsqlConnection(banco.Conexao))
        {
            await conexao.OpenAsync();
            await using var cmd = new NpgsqlCommand("""
                INSERT INTO usuarios (id, nome, email, senha_hash, perfil, ativo, criado_em) VALUES (@i0, 'Legado', 'm6@teste.local', 'x', 'Gestor', true, now());
                INSERT INTO clientes (id, tipo_pessoa, cpf_cnpj, nome_razao_social, busca_normalizada, versao, data_cadastro)
                VALUES (@i1, 'PessoaJuridica', '38221907000153', 'Cliente', 'cliente', 1, now());
                INSERT INTO produtos (id, nome, categoria, ativo, versao, busca_normalizada, referencia) VALUES (@i2, 'Camiseta', 'Camiseta', true, 1, 'camiseta', 'PRD-0001');
                INSERT INTO orcamentos (id, numero, cliente_id, responsavel_id, data_criacao, validade, prazo_estimado, situacao,
                    subtotal_produtos, valor_personalizacao, desconto, valor_total, versao, criado_em)
                VALUES (@i3, 1, @i1, @i0, DATE '2026-11-01', DATE '2026-11-15', 5, 'Aprovado', 60, 0, 0, 60, 2, now());
                INSERT INTO itens_orcamento (id, orcamento_id, ordem, produto_id, produto_nome, quantidade, valor_unitario, valor_personalizacao_unit,
                    subtotal_produto, total_personalizacao, valor_total, tipo_personalizacao, cor_peca, cores_arte, local_aplicacao) VALUES
                    (@i5, @i3, 1, @i2, 'Camiseta', 1, 10, 0, 10, 0, 10, 'DTF', 'Preto', '2 cores', 'Peito esquerdo'),
                    (@i6, @i3, 2, @i2, 'Camiseta', 1, 10, 0, 10, 0, 10, 'DTF', 'Preto', '2 Cores', 'peito  ESQUERDO'),
                    (@i7, @i3, 3, @i2, 'Camiseta', 1, 10, 0, 10, 0, 10, 'DTF', 'preto', NULL, NULL),
                    (@i8, @i3, 4, @i2, 'Camiseta', 1, 10, 0, 10, 0, 10, 'DTF', ' PRETO ', '', 'Costas'),
                    (@i9, @i3, 5, @i2, 'Camiseta', 1, 10, 0, 10, 0, 10, 'DTF', 'Preta', '2 cores', NULL),
                    (@i10, @i3, 6, @i2, 'Camiseta', 1, 10, 0, 10, 0, 10, 'DTF', 'azul marinho', NULL, NULL);
                INSERT INTO pedidos (id, numero, orcamento_origem_id, cliente_id, responsavel_id, situacao, data_pedido, prazo_estimado, prazo_entrega,
                    subtotal_produtos, valor_personalizacao, desconto, valor_total, versao, data_criacao)
                VALUES (@i4, 1, @i3, @i1, @i0, 'Aberto', DATE '2026-11-02', 5, DATE '2026-11-10', 10, 0, 0, 10, 1, now());
                INSERT INTO itens_pedido (id, pedido_id, item_orcamento_origem_id, ordem, produto_id, produto_nome, quantidade, valor_unitario,
                    valor_personalizacao_unit, subtotal_produto, total_personalizacao, valor_total, tipo_personalizacao, cor_peca, cores_arte, local_aplicacao)
                VALUES (@i11, @i4, @i5, 1, @i2, 'Camiseta', 1, 10, 0, 10, 0, 10, 'DTF', 'Azul  Marinho', '2 cores', 'Peito esquerdo');
                """, conexao);
            for (var i = 0; i < ids.Length; i++) cmd.Parameters.AddWithValue($"i{i}", ids[i]);
            await cmd.ExecuteNonQueryAsync();
        }

        await using var db = banco.Contexto();
        await db.GetService<IMigrator>().MigrateAsync();
        var opcoes = await db.OpcoesCatalogo.AsNoTracking()
            .Where(o => o.Tipo == TipoOpcaoCatalogo.CorPeca || o.Tipo == TipoOpcaoCatalogo.CorArte || o.Tipo == TipoOpcaoCatalogo.LocalAplicacao)
            .ToListAsync();
        string[] Nomes(TipoOpcaoCatalogo t) => opcoes.Where(o => o.Tipo == t).OrderBy(o => o.Ordem).Select(o => o.Nome).ToArray();
        // Empate (1 × 1): ordem alfabética COLLATE "C" ("A" antes de "a"); "Preta" fica separada de "Preto".
        Assert.Equal(new[] { "Azul  Marinho", "Preta", "Preto" }, Nomes(TipoOpcaoCatalogo.CorPeca));
        Assert.Equal(new[] { "2 cores" }, Nomes(TipoOpcaoCatalogo.CorArte));
        Assert.Equal(new[] { "Costas", "Peito esquerdo" }, Nomes(TipoOpcaoCatalogo.LocalAplicacao));
        Assert.All(opcoes, o => Assert.True(o.Ativo));
        Assert.Equal(new[] { 0, 1, 2 }, opcoes.Where(o => o.Tipo == TipoOpcaoCatalogo.CorPeca).Select(o => o.Ordem).OrderBy(x => x));
        Assert.Equal("PRETO", opcoes.Single(o => o.Nome == "Preto").NomeNormalizado);

        Guid Id(TipoOpcaoCatalogo t, string nome) => opcoes.Single(o => o.Tipo == t && o.Nome == nome).Id;
        var itens = await db.ItensOrcamento.AsNoTracking().OrderBy(i => i.Ordem).ToListAsync();
        Assert.Equal(new[] { "Preto", "Preto", "preto", " PRETO ", "Preta", "azul marinho" }, itens.Select(i => i.CorPeca));
        Assert.Equal(Enumerable.Repeat(Id(TipoOpcaoCatalogo.CorPeca, "Preto"), 4), itens.Take(4).Select(i => i.CorPecaOpcaoId!.Value));
        Assert.Equal(Id(TipoOpcaoCatalogo.CorPeca, "Preta"), itens[4].CorPecaOpcaoId);
        Assert.Equal(Id(TipoOpcaoCatalogo.CorPeca, "Azul  Marinho"), itens[5].CorPecaOpcaoId);
        Assert.Equal(new Guid?[] { Id(TipoOpcaoCatalogo.CorArte, "2 cores"), Id(TipoOpcaoCatalogo.CorArte, "2 cores"), null, null, Id(TipoOpcaoCatalogo.CorArte, "2 cores"), null },
            itens.Select(i => i.CorArteOpcaoId));
        Assert.Equal(Id(TipoOpcaoCatalogo.LocalAplicacao, "Peito esquerdo"), itens[1].LocalAplicacaoOpcaoId);
        Assert.Equal("peito  ESQUERDO", itens[1].LocalAplicacao);
        var itemPedido = await db.ItensPedido.AsNoTracking().SingleAsync();
        Assert.Equal((Id(TipoOpcaoCatalogo.CorPeca, "Azul  Marinho"), Id(TipoOpcaoCatalogo.LocalAplicacao, "Peito esquerdo")),
            (itemPedido.CorPecaOpcaoId!.Value, itemPedido.LocalAplicacaoOpcaoId!.Value));
        Assert.Equal("Azul  Marinho", itemPedido.CorPeca);
    }

    [PostgresFact]
    public async Task Api_associa_itens_e_materias_primas_as_opcoes_e_recusa_opcao_inativa_ou_de_outro_tipo()
    {
        await using var banco = await BancoTemporario.CriarAsync("listas_api_test_");
        await using (var db = banco.Contexto()) await db.Database.MigrateAsync();
        await using var f = new ApiPdfFactory(postgres: banco.Conexao);
        await f.PrepararSeedAsync();
        using var admin = await PropostaApiTests.Login(f, "admin@zalekpersonalizados.com.br");
        async Task<OpcaoCatalogoDto> Opcao(TipoOpcaoCatalogo tipo, string nome, bool ativo = true) =>
            await Ler<OpcaoCatalogoDto>(await admin.PostAsJsonAsync("/api/configuracoes/opcoes", new OpcaoCatalogoRequest(tipo, nome, ativo)));
        var preto = await Opcao(TipoOpcaoCatalogo.CorPeca, "Preto");
        var cinza = await Opcao(TipoOpcaoCatalogo.CorPeca, "Cinza", ativo: false);
        var peito = await Opcao(TipoOpcaoCatalogo.LocalAplicacao, "Peito esquerdo");
        var tecidos = await Opcao(TipoOpcaoCatalogo.CategoriaMateriaPrima, "Tecidos");
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/configuracoes/opcoes",
            new OpcaoCatalogoRequest(TipoOpcaoCatalogo.CorPeca, new string('x', 51)))).StatusCode);

        using var c = await PropostaApiTests.Login(f);
        Guid cliente; Guid produto;
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ZalekDbContext>();
            cliente = await db.Clientes.Select(x => x.Id).FirstAsync(); produto = await db.Produtos.Select(x => x.Id).FirstAsync();
        }
        ItemOrcamentoRequest Item(Guid? cor, string corTexto, string? local, Guid? localId = null) =>
            new(null, produto, null, 2, 40, 5, "DTF", corTexto, "Logo branco", null, local, null, null, [], cor, null, localId);
        OrcamentoRequest Orcamento(ItemOrcamentoRequest item) => new(cliente, null, f.Relogio.HojeLocal.AddDays(10), 5, null, null, 0, [item], null);

        var o = await Ler<OrcamentoDetalheDto>(await c.PostAsJsonAsync("/api/orcamentos", Orcamento(Item(preto.Id, "texto ignorado", " PEITO  esquerdo "))));
        var p = Assert.Single(o.Itens).Personalizacao;
        Assert.Equal(("Preto", preto.Id), (p.CorPeca, p.CorPecaOpcaoId));
        Assert.Equal(("PEITO  esquerdo", peito.Id), (p.LocalAplicacao, p.LocalAplicacaoOpcaoId));
        Assert.Null(p.CorArteOpcaoId);

        var inativa = await c.PostAsJsonAsync("/api/orcamentos", Orcamento(Item(cinza.Id, "Cinza", null)));
        Assert.Equal(HttpStatusCode.BadRequest, inativa.StatusCode);
        Assert.Contains("itens[0].corPecaOpcaoId", await inativa.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/orcamentos", Orcamento(Item(peito.Id, "x", null)))).StatusCode);
        var semOpcao = await Ler<OrcamentoDetalheDto>(await c.PostAsJsonAsync("/api/orcamentos", Orcamento(Item(null, "cinza", "Manga"))));
        Assert.Equal(("cinza", (Guid?)null, (Guid?)null), (semOpcao.Itens[0].Personalizacao.CorPeca, semOpcao.Itens[0].Personalizacao.CorPecaOpcaoId,
            semOpcao.Itens[0].Personalizacao.LocalAplicacaoOpcaoId));

        var porTexto = await Ler<MateriaPrimaDto>(await c.PostAsJsonAsync("/api/estoque/materias-primas",
            new MateriaPrimaRequest("Malha PV", "un", 1, 0, Categoria: " TECIDOS ")));
        Assert.Equal(("TECIDOS", tecidos.Id), (porTexto.Categoria, porTexto.CategoriaOpcaoId));
        var porId = await Ler<MateriaPrimaDto>(await c.PostAsJsonAsync("/api/estoque/materias-primas",
            new MateriaPrimaRequest("Malha PP", "un", 1, 0, CategoriaOpcaoId: tecidos.Id)));
        Assert.Equal(("Tecidos", tecidos.Id), (porId.Categoria, porId.CategoriaOpcaoId));
        var mantida = await Ler<MateriaPrimaDto>(await c.PutAsJsonAsync($"/api/estoque/materias-primas/{porId.Id}", new MateriaPrimaRequest("Malha PP2", "un", 1, 0)));
        Assert.Equal(("Tecidos", tecidos.Id), (mantida.Categoria, mantida.CategoriaOpcaoId));
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PostAsJsonAsync("/api/estoque/materias-primas",
            new MateriaPrimaRequest("Malha X", "un", 1, 0, CategoriaOpcaoId: preto.Id))).StatusCode);
    }

    private static async Task<T> Ler<T>(HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, $"HTTP {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<T>(Json))!;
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

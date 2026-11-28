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
using Zalek360.Domain.Enums;
using Zalek360.Infrastructure.Persistence;

namespace Zalek360.Tests.Integracao;

/// <summary>Item 7 (M3): etapa "Nota fiscal emitida" entre Pronto e Entregue, com número e data opcionais.</summary>
public sealed class NotaFiscalPostgresTests
{
    private const string MigrationAnterior = "20261128181902_ReferenciasProdutosMateriasPrimas";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    [PostgresFact]
    public async Task Upgrade_preserva_pedido_pronto_que_passa_a_exigir_a_nota_fiscal()
    {
        await using var banco = await BancoTemporario.CriarAsync("nf_upgrade_test_");
        await using (var antes = banco.Contexto()) await antes.GetService<IMigrator>().MigrateAsync(MigrationAnterior);
        var usuario = Guid.NewGuid(); var cliente = Guid.NewGuid(); var orcamento = Guid.NewGuid(); var pedido = Guid.NewGuid();
        await using (var conexao = new NpgsqlConnection(banco.Conexao))
        {
            await conexao.OpenAsync();
            await using var cmd = new NpgsqlCommand("""
                INSERT INTO usuarios (id, nome, email, senha_hash, perfil, ativo, criado_em) VALUES (@usuario, 'Legado', 'nf@teste.local', 'x', 'Gestor', true, now());
                INSERT INTO clientes (id, tipo_pessoa, cpf_cnpj, nome_razao_social, busca_normalizada, versao, data_cadastro)
                VALUES (@cliente, 'PessoaJuridica', '38221907000153', 'Cliente', 'cliente', 1, now());
                INSERT INTO orcamentos (id, numero, cliente_id, responsavel_id, data_criacao, validade, prazo_estimado, situacao,
                    subtotal_produtos, valor_personalizacao, desconto, valor_total, versao, criado_em)
                VALUES (@orcamento, 1, @cliente, @usuario, DATE '2026-11-01', DATE '2026-11-15', 5, 'Aprovado', 10, 0, 0, 10, 2, now());
                INSERT INTO pedidos (id, numero, orcamento_origem_id, cliente_id, responsavel_id, situacao, data_pedido, prazo_estimado, prazo_entrega,
                    subtotal_produtos, valor_personalizacao, desconto, valor_total, versao, data_criacao)
                VALUES (@pedido, 1, @orcamento, @cliente, @usuario, 'Pronto', DATE '2026-11-02', 5, DATE '2026-11-10', 10, 0, 0, 10, 4, now());
                """, conexao);
            cmd.Parameters.AddWithValue("usuario", usuario); cmd.Parameters.AddWithValue("cliente", cliente);
            cmd.Parameters.AddWithValue("orcamento", orcamento); cmd.Parameters.AddWithValue("pedido", pedido);
            await cmd.ExecuteNonQueryAsync();
        }

        await using var db = banco.Contexto();
        await db.GetService<IMigrator>().MigrateAsync();
        var p = await db.Pedidos.SingleAsync();
        Assert.Equal(SituacaoPedido.Pronto, p.Situacao);
        Assert.Equal(4, p.Versao);
        Assert.Null(p.NumeroNotaFiscal); Assert.Null(p.DataEmissaoNotaFiscal);
        Assert.Equal(SituacaoPedido.NotaFiscalEmitida, p.ProximaSituacao);

        p.AtualizarSituacao(SituacaoPedido.NotaFiscalEmitida, null, DateTime.UtcNow, usuario, "000123", new DateOnly(2026, 11, 27), new DateOnly(2026, 11, 28));
        await db.SaveChangesAsync();
        await using var conferencia = new NpgsqlConnection(banco.Conexao);
        await conferencia.OpenAsync();
        await using var ler = new NpgsqlCommand("SELECT situacao, numero_nota_fiscal, data_emissao_nota_fiscal FROM pedidos", conferencia);
        await using var r = await ler.ExecuteReaderAsync();
        Assert.True(await r.ReadAsync());
        Assert.Equal("NotaFiscalEmitida", r.GetString(0));
        Assert.Equal("000123", r.GetString(1));
        Assert.Equal(new DateOnly(2026, 11, 27), r.GetFieldValue<DateOnly>(2));
    }

    [PostgresFact]
    public async Task Api_exige_etapa_da_nota_fiscal_valida_dados_e_conta_como_pedido_ativo()
    {
        await using var banco = await BancoTemporario.CriarAsync("nf_api_test_");
        await using (var db = banco.Contexto()) await db.Database.MigrateAsync();
        await using var f = new ApiPdfFactory(postgres: banco.Conexao);
        await f.PrepararSeedAsync();
        using var c = await PropostaApiTests.Login(f);

        Guid id;
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ZalekDbContext>();
            id = await db.Pedidos.Where(x => x.Situacao == SituacaoPedido.Pronto).Select(x => x.Id).FirstAsync();
            // Pedidos entregues do seed passaram pela etapa da nota fiscal.
            Assert.True(await db.Pedidos.AnyAsync(x => x.Situacao == SituacaoPedido.Entregue && x.NumeroNotaFiscal != null));
        }
        var url = $"/api/pedidos/{id}/status";
        var antes = await Ler<PedidoDetalheDto>(await c.GetAsync($"/api/pedidos/{id}"));
        var painelAntes = await Ler<DashboardDto>(await c.GetAsync("/api/dashboard"));
        Assert.Equal(SituacaoPedido.NotaFiscalEmitida, antes.ProximaSituacao);

        Assert.Equal(HttpStatusCode.Conflict, (await c.PatchAsJsonAsync(url, new AtualizarSituacaoPedidoRequest(SituacaoPedido.Entregue, null, antes.Versao))).StatusCode);
        var futura = await c.PatchAsJsonAsync(url, new AtualizarSituacaoPedidoRequest(SituacaoPedido.NotaFiscalEmitida, null, antes.Versao, "123", f.Relogio.HojeLocal.AddDays(1)));
        Assert.Equal(HttpStatusCode.BadRequest, futura.StatusCode);
        Assert.Contains("dataEmissaoNotaFiscal", await futura.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await c.PatchAsJsonAsync(url,
            new AtualizarSituacaoPedidoRequest(SituacaoPedido.NotaFiscalEmitida, null, antes.Versao, new string('1', 21)))).StatusCode);

        var nf = await Ler<PedidoDetalheDto>(await c.PatchAsJsonAsync(url,
            new AtualizarSituacaoPedidoRequest(SituacaoPedido.NotaFiscalEmitida, null, antes.Versao, " 4567 ", f.Relogio.HojeLocal)));
        Assert.Equal(SituacaoPedido.NotaFiscalEmitida, nf.Situacao);
        Assert.Equal("4567", nf.NumeroNotaFiscal);
        Assert.Equal(f.Relogio.HojeLocal, nf.DataEmissaoNotaFiscal);
        Assert.Equal(SituacaoPedido.Entregue, nf.ProximaSituacao);
        Assert.True(nf.PodeCancelar);

        var historico = await c.GetStringAsync($"/api/pedidos/{id}/historico");
        Assert.Contains($"NF 4567 emitida em {Formatos.Data(f.Relogio.HojeLocal)}", historico);
        var lista = await Ler<ListaComContagemDto<PedidoListaItemDto>>(await c.GetAsync("/api/pedidos?status=NotaFiscalEmitida"));
        Assert.Contains(lista.Itens, x => x.Id == id);
        Assert.Equal(1, lista.ContagemPorSituacao["NotaFiscalEmitida"]);
        var painel = await Ler<DashboardDto>(await c.GetAsync("/api/dashboard"));
        Assert.Equal(painelAntes.Indicadores.PedidosEmAndamento, painel.Indicadores.PedidosEmAndamento);

        // Dados da NF fora da etapa: 400, sem alterar o pedido.
        var fora = await c.PatchAsJsonAsync(url, new AtualizarSituacaoPedidoRequest(SituacaoPedido.Entregue, null, nf.Versao, "999"));
        Assert.Equal(HttpStatusCode.BadRequest, fora.StatusCode);
        var entregue = await Ler<PedidoDetalheDto>(await c.PatchAsJsonAsync(url, new AtualizarSituacaoPedidoRequest(SituacaoPedido.Entregue, null, nf.Versao)));
        Assert.Equal(SituacaoPedido.Entregue, entregue.Situacao);
        Assert.Equal("4567", entregue.NumeroNotaFiscal);
        Assert.NotNull(entregue.EntregueEm);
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

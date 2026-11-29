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
using Zalek360.Application.Interfaces;
using Zalek360.Domain.Entities;
using Zalek360.Domain.Enums;
using Zalek360.Infrastructure.Documentos;
using Zalek360.Infrastructure.Persistence;
using Zalek360.Tests.Suporte;

namespace Zalek360.Tests.Integracao;

/// <summary>Item 1 (M5): endereços e contatos em PostgreSQL — upgrade, índice único parcial do principal e orçamento.</summary>
public sealed class EnderecosClientePostgresTests
{
    private const string MigrationAnterior = "20261128201131_DadosEmpresa";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private sealed class PdfCapturado : IGeradorDocumentoOrcamento
    {
        public OrcamentoDocumentoDto? Documento { get; private set; }
        public Task<byte[]> GerarAsync(OrcamentoDocumentoDto documento, CancellationToken ct)
        { Documento = documento; return new GeradorDocumentoOrcamento().GerarAsync(documento, ct); }
    }

    [PostgresFact]
    public async Task Upgrade_copia_endereco_e_contato_principais_sem_apagar_e_recalcula_a_busca()
    {
        await using var banco = await BancoTemporario.CriarAsync("enderecos_upgrade_test_");
        await using (var antes = banco.Contexto()) await antes.GetService<IMigrator>().MigrateAsync(MigrationAnterior);
        var usuario = Guid.NewGuid(); var pj = Guid.NewGuid(); var pf = Guid.NewGuid(); var sem = Guid.NewGuid(); var orcamento = Guid.NewGuid();
        await using (var conexao = new NpgsqlConnection(banco.Conexao))
        {
            await conexao.OpenAsync();
            await using var cmd = new NpgsqlCommand("""
                INSERT INTO usuarios (id, nome, email, senha_hash, perfil, ativo, criado_em) VALUES (@usuario, 'Legado', 'm5@teste.local', 'x', 'Gestor', true, now());
                INSERT INTO clientes (id, tipo_pessoa, cpf_cnpj, nome_razao_social, nome_fantasia, inscricao_estadual, contato_nome, contato_cargo,
                    telefone, whatsapp, email, endereco_cep, endereco_logradouro, endereco_numero, endereco_complemento, endereco_bairro,
                    endereco_cidade, endereco_uf, busca_normalizada, versao, data_cadastro) VALUES
                    (@pj, 'PessoaJuridica', '38221907000153', 'Metalúrgica ÁGUA Ltda.', 'Água', '254.123-9', 'José Ñ', 'Compras',
                     '4730001122', '47999887766', 'compras@agua.com.br', '89201000', 'Rua Dona Francisca', '8300', 'Galpão 4', 'Zona Industrial',
                     'Joinville', 'SC', 'antiga', 7, now()),
                    (@pf, 'PessoaFisica', '31844296016', 'João Martins', NULL, NULL, NULL, NULL,
                     NULL, '47996547781', NULL, NULL, NULL, NULL, NULL, NULL, 'São José', 'SC', 'antiga', 3, now()),
                    (@sem, 'PessoaFisica', '52998224725', 'Sem Endereço', NULL, NULL, NULL, NULL,
                     NULL, NULL, 'sem@exemplo.com', NULL, NULL, NULL, NULL, NULL, NULL, NULL, 'antiga', 1, now());
                INSERT INTO orcamentos (id, numero, cliente_id, responsavel_id, data_criacao, validade, prazo_estimado, situacao,
                    subtotal_produtos, valor_personalizacao, desconto, valor_total, versao, criado_em)
                VALUES (@orcamento, 1, @pj, @usuario, DATE '2026-11-01', DATE '2026-11-15', 5, 'EmElaboracao', 10, 0, 0, 10, 2, now());
                """, conexao);
            foreach (var (n, v) in new (string, Guid)[] { ("usuario", usuario), ("pj", pj), ("pf", pf), ("sem", sem), ("orcamento", orcamento) })
                cmd.Parameters.AddWithValue(n, v);
            await cmd.ExecuteNonQueryAsync();
        }

        await using var db = banco.Contexto();
        await db.GetService<IMigrator>().MigrateAsync();
        var clientes = await db.Clientes.AsNoTracking().Include(c => c.Enderecos).Include(c => c.Contatos).AsSplitQuery().ToDictionaryAsync(c => c.Id);
        Assert.Equal((7, 3, 1), (clientes[pj].Versao, clientes[pf].Versao, clientes[sem].Versao));

        var e = Assert.Single(clientes[pj].Enderecos);
        Assert.Equal((TipoEnderecoCliente.Principal, true, 0), (e.Tipo, e.Principal, e.Ordem));
        Assert.Equal(("89201000", "Rua Dona Francisca", "8300", "Galpão 4", "Zona Industrial", "Joinville", "SC"),
            (e.Cep, e.Logradouro, e.Numero, e.Complemento, e.Bairro, e.Cidade, e.Uf));
        var c = Assert.Single(clientes[pj].Contatos);
        Assert.Equal(("José Ñ", "Compras", "4730001122", "47999887766", "compras@agua.com.br", true), (c.Nome, c.Cargo, c.Telefone, c.WhatsApp, c.Email, c.Principal));
        // Colunas planas preservadas.
        Assert.Equal(("Rua Dona Francisca", "José Ñ"), (clientes[pj].EnderecoLogradouro, clientes[pj].ContatoNome));

        Assert.Equal(("São José", null), (Assert.Single(clientes[pf].Enderecos).Cidade, clientes[pf].Enderecos.Single().Logradouro));
        Assert.Equal("47996547781", Assert.Single(clientes[pf].Contatos).WhatsApp);
        Assert.Empty(clientes[sem].Enderecos);
        Assert.Equal("sem@exemplo.com", Assert.Single(clientes[sem].Contatos).Email);

        // Busca do backfill = composição do domínio (os campos planos montam os mesmos principais).
        foreach (var cliente in clientes.Values)
            Assert.Equal(Cliente.Criar(DadosDe(cliente), Dados.Agora, Dados.UsuarioId).BuscaNormalizada, cliente.BuscaNormalizada);
        Assert.Contains(" 2541239 rua dona francisca zona industrial joinville jose n compras@agua.com.br", clientes[pj].BuscaNormalizada);

        var o = await db.Orcamentos.AsNoTracking().SingleAsync();
        Assert.Null(o.EnderecoEntregaId); Assert.Null(o.ContatoClienteId);
        await using var conferencia = new NpgsqlConnection(banco.Conexao);
        await conferencia.OpenAsync();
        await using var tipo = new NpgsqlCommand("""
            SELECT data_type FROM information_schema.columns WHERE table_name = 'clientes' AND column_name = 'busca_normalizada'
            """, conferencia);
        Assert.Equal("text", (string)(await tipo.ExecuteScalarAsync())!);
    }

    [PostgresFact]
    public async Task Api_mantem_listas_troca_principal_sob_indice_unico_e_orcamento_usa_endereco_e_contato_do_cliente()
    {
        await using var banco = await BancoTemporario.CriarAsync("enderecos_api_test_");
        await using (var db = banco.Contexto()) await db.Database.MigrateAsync();
        var pdf = new PdfCapturado();
        await using var f = new ApiPdfFactory(pdf, postgres: banco.Conexao);
        await f.PrepararSeedAsync();
        using var c = await PropostaApiTests.Login(f);

        var request = new ClienteRequest(TipoPessoa.PessoaJuridica, "11.444.777/0001-61", "Cliente Listas Ltda", "Listas", null, null, null,
            null, null, null, null, null, null, null, null, null, null, null, null,
            [new(null, TipoEnderecoCliente.Principal, null, "89201000", "Rua A", "1", null, "Centro", "Joinville", "SC", true),
             new(null, TipoEnderecoCliente.Entrega, "Depósito", "88300000", "Rua B", "2", null, "Centro", "Itajaí", "SC", false)],
            [new(null, "Ana", "Compras", null, "47999990001", "ana@listas.com", true),
             new(null, "Bruno", "Financeiro", "4733330002", null, null, false)]);
        var criado = await Ler<ClienteDetalheDto>(await c.PostAsJsonAsync("/api/clientes", request));
        Assert.Equal(2, criado.Enderecos!.Count); Assert.Equal(2, criado.Contatos!.Count);
        Assert.Equal(("Joinville", "Ana", "ana@listas.com"), (criado.Endereco.Cidade, criado.ContatoNome, criado.Email));
        var deposito = criado.Enderecos.Single(e => e.Apelido == "Depósito");
        var bruno = criado.Contatos.Single(x => x.Nome == "Bruno");

        // Troca de principal nas duas listas (índice único parcial (cliente_id) WHERE principal).
        var trocado = await Ler<ClienteDetalheDto>(await c.PutAsJsonAsync($"/api/clientes/{criado.Id}", request with
        {
            Versao = criado.Versao,
            Enderecos = criado.Enderecos.Select(e => new EnderecoClienteRequest(e.Id, e.Tipo, e.Apelido, e.Cep, e.Logradouro, e.Numero,
                e.Complemento, e.Bairro, e.Cidade, e.Uf, e.Id == deposito.Id)).ToList(),
            Contatos = criado.Contatos.Select(x => new ContatoClienteRequest(x.Id, x.Nome, x.Cargo, x.Telefone, x.WhatsApp, x.Email, x.Id == bruno.Id)).ToList()
        }));
        Assert.Equal(("Itajaí", "Bruno", "4733330002", null), (trocado.Endereco.Cidade, trocado.ContatoNome, trocado.Telefone, trocado.Email));
        Assert.Single(trocado.Enderecos!, e => e.Principal);

        // Erros por item com as chaves das listas.
        var invalido = await c.PutAsJsonAsync($"/api/clientes/{criado.Id}", request with
        {
            Versao = trocado.Versao,
            Enderecos = [new(null, null, null, "123", "Rua", null, null, null, null, "XX", true)],
            Contatos = [new(null, "Sem meio", null, null, null, null, true)]
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);
        var erros = await invalido.Content.ReadAsStringAsync();
        foreach (var chave in new[] { "enderecos[0].cep", "enderecos[0].uf", "\"contatos\"" }) Assert.Contains(chave, erros);

        // Orçamento: endereço/contato de outro cliente → 400; do próprio cliente → resolvidos no detalhe e no PDF.
        Guid outroEndereco;
        using (var scope = f.Services.CreateScope())
            outroEndereco = await scope.ServiceProvider.GetRequiredService<ZalekDbContext>().EnderecosCliente
                .Where(x => x.ClienteId != criado.Id).Select(x => x.Id).FirstAsync();
        var produto = await Ler<List<ProdutoDto>>(await c.GetAsync("/api/produtos"));
        var item = new ItemOrcamentoRequest(null, produto[0].Id, null, 2, 40, 5, "DTF", "Preta", null, null, null, null, null, []);
        OrcamentoRequest Orcamento(Guid? endereco, Guid? contato, int? versao = null) =>
            new(criado.Id, null, f.Relogio.HojeLocal.AddDays(10), 5, null, null, 0, [item], versao, endereco, contato);
        var recusado = await c.PostAsJsonAsync("/api/orcamentos", Orcamento(outroEndereco, Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.BadRequest, recusado.StatusCode);
        var corpo = await recusado.Content.ReadAsStringAsync();
        Assert.Contains("enderecoEntregaId", corpo); Assert.Contains("contatoClienteId", corpo);

        var semEscolha = await Ler<OrcamentoDetalheDto>(await c.PostAsJsonAsync("/api/orcamentos", Orcamento(null, null)));
        Assert.Equal(("Itajaí", "Bruno"), (semEscolha.EnderecoEntrega!.Cidade, semEscolha.ContatoCliente!.Nome));
        var ana = trocado.Contatos!.Single(x => x.Nome == "Ana");
        var joinville = trocado.Enderecos.Single(x => x.Cidade == "Joinville");
        var escolhido = await Ler<OrcamentoDetalheDto>(await c.PostAsJsonAsync("/api/orcamentos", Orcamento(joinville.Id, ana.Id)));
        Assert.Equal((joinville.Id, ana.Id), (escolhido.EnderecoEntregaId, escolhido.ContatoClienteId));
        Assert.Equal(("Joinville", "ana@listas.com"), (escolhido.EnderecoEntrega!.Cidade, escolhido.ContatoCliente!.Email));
        Assert.Equal(HttpStatusCode.OK, (await c.PostAsync($"/api/orcamentos/{escolhido.Id}/exportacoes", null)).StatusCode);
        Assert.Contains(pdf.Documento!.DadosCliente, x => x.Rotulo == "Contato" && x.Valor == "Ana");
        Assert.Contains(pdf.Documento.DadosCliente, x => x.Rotulo == "Endereço de entrega" && x.Valor.StartsWith("Rua A, 1"));
        var preparo = await Ler<PreparacaoPropostaDto>(await c.GetAsync($"/api/orcamentos/{escolhido.Id}/proposta"));
        Assert.Equal("ana@listas.com", preparo.Email);

        // Remover do cadastro o endereço escolhido: o orçamento volta ao principal (FK ON DELETE SET NULL).
        var cadastro = await Ler<ClienteDetalheDto>(await c.GetAsync($"/api/clientes/{criado.Id}"));
        await Ler<ClienteDetalheDto>(await c.PutAsJsonAsync($"/api/clientes/{criado.Id}", request with
        {
            Versao = cadastro.Versao,
            Enderecos = cadastro.Enderecos!.Where(e => e.Id != joinville.Id).Select(e => new EnderecoClienteRequest(e.Id, e.Tipo, e.Apelido, e.Cep,
                e.Logradouro, e.Numero, e.Complemento, e.Bairro, e.Cidade, e.Uf, e.Principal)).ToList(),
            Contatos = cadastro.Contatos!.Select(x => new ContatoClienteRequest(x.Id, x.Nome, x.Cargo, x.Telefone, x.WhatsApp, x.Email, x.Principal)).ToList()
        }));
        var depois = await Ler<OrcamentoDetalheDto>(await c.GetAsync($"/api/orcamentos/{escolhido.Id}"));
        Assert.Null(depois.EnderecoEntregaId);
        Assert.Equal("Itajaí", depois.EnderecoEntrega!.Cidade);

        // Compatibilidade: PUT só com campos planos altera o principal e mantém os demais contatos.
        var atual = await Ler<ClienteDetalheDto>(await c.GetAsync($"/api/clientes/{criado.Id}"));
        var plano = await Ler<ClienteDetalheDto>(await c.PutAsJsonAsync($"/api/clientes/{criado.Id}",
            new ClienteRequest(TipoPessoa.PessoaJuridica, "11444777000161", "Cliente Listas Ltda", "Listas", null, "Bruno B.", "Financeiro",
                "4733330002", null, null, "88300000", "Rua B", "2", null, "Centro", "Itajaí", "SC", null, atual.Versao)));
        Assert.Equal(2, plano.Contatos!.Count); Assert.Equal("Bruno B.", plano.ContatoNome);
        Assert.Contains(plano.Contatos, x => x.Nome == "Ana" && !x.Principal);
    }

    private static DadosCliente DadosDe(Cliente c) => new(
        c.TipoPessoa, c.Documento, c.NomeRazaoSocial, c.NomeFantasia, c.InscricaoEstadual, c.ContatoNome, c.ContatoCargo,
        c.Telefone, c.WhatsApp, c.Email, c.EnderecoCep, c.EnderecoLogradouro, c.EnderecoNumero, c.EnderecoComplemento,
        c.EnderecoBairro, c.EnderecoCidade, c.EnderecoUf);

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

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zalek360.Application.Dtos;
using Zalek360.Application.Interfaces;
using Zalek360.Domain.Common;
using Zalek360.Domain.Entities;
using Zalek360.Domain.Enums;
using Zalek360.Infrastructure.Persistence;
using Zalek360.Tests.Suporte;

namespace Zalek360.Tests.Integracao;

/// <summary>
/// QA da Onda 2, com PostgreSQL real e migrations aplicadas:
/// matriz 200/401/403 dos endpoints novos (dados da empresa, PATCH de status com NF, referências de produto e
/// matéria-prima) conforme a R1; e a regressão orçamento → pedido → NF → entregue → estoque/vendas, com o snapshot da
/// referência e o custo fora do PDF e da proposta.
/// </summary>
public sealed class AceiteOnda2PostgresTests
{
    private const string Gestor = "gestao@zalekpersonalizados.com.br";
    private const string Admin = "admin@zalekpersonalizados.com.br";

    /// <summary>Guarda o documento montado (o PDF real é coberto por outros testes).</summary>
    private sealed class PdfCapturado : IGeradorDocumentoOrcamento
    {
        public OrcamentoDocumentoDto? Documento { get; private set; }
        public Task<byte[]> GerarAsync(OrcamentoDocumentoDto documento, CancellationToken ct)
        { Documento = documento; return Task.FromResult("%PDF-1.4 QA"u8.ToArray()); }
    }

    private static async Task BancoTemporarioAsync(string prefixo, Func<string, Task> corpo)
    {
        var admin = Environment.GetEnvironmentVariable("ZALEK_TEST_POSTGRES")!;
        var nome = prefixo + Guid.NewGuid().ToString("N");
        await using var conexao = new NpgsqlConnection(admin); await conexao.OpenAsync();
        await using (var cmd = new NpgsqlCommand($"CREATE DATABASE {nome}", conexao) { CommandTimeout = 120 }) await cmd.ExecuteNonQueryAsync();
        try
        {
            var cs = new NpgsqlConnectionStringBuilder(admin) { Database = nome }.ConnectionString;
            await using (var db = new ZalekDbContext(new DbContextOptionsBuilder<ZalekDbContext>().UseNpgsql(cs).Options)) await db.Database.MigrateAsync();
            await corpo(cs);
        }
        finally
        {
            await using var cmd = new NpgsqlCommand($"DROP DATABASE {nome} WITH (FORCE)", conexao) { CommandTimeout = 120 };
            await cmd.ExecuteNonQueryAsync();
        }
    }

    private static async Task<HttpClient> LoginAsync(WebApplicationFactory<Program> f, string email)
    {
        var c = f.CreateClient();
        var r = await c.PostAsJsonAsync("/api/auth/login", new { email, senha = "Zalek@2026" });
        Assert.True(r.StatusCode == HttpStatusCode.OK, $"login {email}: {(int)r.StatusCode}");
        return c;
    }

    private static HttpClient Token(WebApplicationFactory<Program> f, PerfilUsuario perfil)
    {
        var c = f.CreateClient();
        using var scope = f.Services.CreateScope();
        var u = Usuario.Criar("Legado QA", $"legado.qa2.{perfil.ToString().ToLowerInvariant()}@example.test", "hash", perfil, DateTime.UtcNow);
        c.DefaultRequestHeaders.Authorization = new("Bearer", scope.ServiceProvider.GetRequiredService<ITokenService>().Gerar(u, false).Token);
        return c;
    }

    private static async Task<HttpResponseMessage> Enviar(HttpClient c, HttpMethod metodo, string caminho, object? corpo)
    {
        using var req = new HttpRequestMessage(metodo, caminho);
        if (corpo is not null) req.Content = JsonContent.Create(corpo);
        return await c.SendAsync(req);
    }

    private static async Task Envelope(HttpResponseMessage r, HttpStatusCode status, string? codigo, string contexto)
    {
        var corpo = await r.Content.ReadAsStringAsync();
        Assert.True(r.StatusCode == status, $"{contexto}: esperado {(int)status}, recebido {(int)r.StatusCode} {corpo}");
        using var json = JsonDocument.Parse(corpo);
        var raiz = json.RootElement;
        Assert.Equal((int)status, raiz.GetProperty("status").GetInt32());
        var code = raiz.GetProperty("code").GetString();
        if (codigo is null) Assert.False(string.IsNullOrWhiteSpace(code), contexto); else Assert.Equal(codigo, code);
        Assert.False(string.IsNullOrWhiteSpace(raiz.GetProperty("message").GetString()), contexto);
        Assert.Equal(JsonValueKind.Object, raiz.GetProperty("errors").ValueKind);
    }

    private static async Task<JsonElement> Ler(HttpResponseMessage r, HttpStatusCode? esperado = null)
    {
        var corpo = await r.Content.ReadAsStringAsync();
        Assert.True(esperado is null ? r.IsSuccessStatusCode : r.StatusCode == esperado, $"HTTP {(int)r.StatusCode}: {corpo}");
        return JsonDocument.Parse(corpo).RootElement.Clone();
    }

    private static async Task<T> Ler<T>(HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, $"HTTP {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<T>(PropostaApiTests.Json))!;
    }

    /// <summary>Orçamento em elaboração com um item do produto.</summary>
    private static async Task<JsonElement> CriarOrcamentoAsync(HttpClient c, RelogioFixo relogio, Guid clienteId, Guid produtoId, int quantidade)
    {
        var tipo = (await Ler(await c.GetAsync("/api/produtos/opcoes"))).GetProperty("tiposPersonalizacao")[0].GetString();
        return await Ler(await c.PostAsJsonAsync("/api/orcamentos", new
        {
            clienteId, validade = relogio.HojeLocal.AddDays(15), prazoEstimadoDiasUteis = 5, desconto = 0,
            itens = new[] { new { produtoId, quantidade, valorUnitario = 40, valorPersonalizacaoUnitario = 0, tipoPersonalizacao = tipo, corPeca = "Preta", anexoIds = Array.Empty<Guid>() } }
        }));
    }

    /// <summary>Orçamento → aguardando retorno → aprovado; devolve (orçamento, pedido).</summary>
    private static async Task<(Guid Orcamento, Guid Pedido)> AprovarAsync(HttpClient c, RelogioFixo relogio, Guid clienteId, Guid produtoId, int quantidade)
    {
        var o = await CriarOrcamentoAsync(c, relogio, clienteId, produtoId, quantidade);
        var id = o.GetProperty("id").GetGuid();
        var ag = await Ler(await c.PostAsJsonAsync($"/api/orcamentos/{id}/aguardando-retorno", new { meioApresentacao = "Email", versao = o.GetProperty("versao").GetInt32() }));
        var d = await Ler(await c.PostAsJsonAsync($"/api/orcamentos/{id}/decisao",
            new { resultado = "Aprovado", meioContato = "Email", dataHora = relogio.AgoraUtc, versao = ag.GetProperty("versao").GetInt32() }));
        return (id, d.GetProperty("pedidoGerado").GetProperty("id").GetGuid());
    }

    private static async Task<HttpResponseMessage> MudarAsync(HttpClient c, Guid pedido, string situacao, string? numeroNf = null, DateOnly? dataNf = null, string? observacao = null)
    {
        var versao = (await Ler(await c.GetAsync($"/api/pedidos/{pedido}"))).GetProperty("versao").GetInt32();
        return await c.PatchAsJsonAsync($"/api/pedidos/{pedido}/status",
            new { novaSituacao = situacao, observacao, versao, numeroNotaFiscal = numeroNf, dataEmissaoNotaFiscal = dataNf });
    }

    /// <summary>Material com saldo, produto com ficha e um pedido aprovado já em "Pronto".</summary>
    private static async Task<Guid> PedidoProntoAsync(HttpClient c, RelogioFixo relogio, Guid clienteId, Guid produtoId)
    {
        var (_, pedido) = await AprovarAsync(c, relogio, clienteId, produtoId, 1);
        foreach (var s in new[] { "EmProducao", "Pronto" }) Assert.Equal(HttpStatusCode.OK, (await MudarAsync(c, pedido, s)).StatusCode);
        return pedido;
    }

    [PostgresFact]
    public async Task Matriz_R1_dados_da_empresa_nota_fiscal_e_referencias()
    {
        await BancoTemporarioAsync("qa2_matriz_test_", async cs =>
        {
            await using var f = new ApiPdfFactory(postgres: cs);
            await f.PrepararSeedAsync();
            using var anonimo = f.CreateClient();
            using var gestor = await LoginAsync(f, Gestor);
            using var administrador = await LoginAsync(f, Admin);
            using var atendente = Token(f, PerfilUsuario.Atendente);
            using var operador = Token(f, PerfilUsuario.Operador);
            var hoje = f.Relogio.HojeLocal;

            // Base comum: cliente, material com saldo, produto com ficha e um pedido em "Pronto" por perfil.
            var clienteId = (await Ler(await gestor.PostAsJsonAsync("/api/clientes", new
                { tipoPessoa = "PessoaFisica", documento = "52998224725", nomeRazaoSocial = "Cliente Matriz QA2", email = "matriz.qa2@example.test" }))).GetProperty("id").GetGuid();
            var material = await Ler<MateriaPrimaDto>(await gestor.PostAsJsonAsync("/api/estoque/materias-primas", new MateriaPrimaRequest("Material matriz QA2", "un", 100, 0)));
            Assert.StartsWith(Referencias.PrefixoMateriaPrima, material.Referencia);
            var produto = await Ler<ProdutoDto>(await gestor.PostAsJsonAsync("/api/produtos", new ProdutoRequest("Produto matriz QA2", "Caneca", null, 40, 12,
                [new FichaTecnicaLinhaRequest(material.Id, 1)])));
            Assert.StartsWith(Referencias.PrefixoProduto, produto.Referencia);
            var prontoGestor = await PedidoProntoAsync(gestor, f.Relogio, clienteId, produto.Id);
            var prontoAdmin = await PedidoProntoAsync(administrador, f.Relogio, clienteId, produto.Id);
            var config = await Ler(await administrador.GetAsync("/api/configuracoes/empresa"));
            var versaoEmpresa = config.GetProperty("versao").GetInt32();
            var corpoEmpresa = new
            {
                nomeFantasia = "Empresa QA2", razaoSocial = "Empresa QA2 Ltda", cnpj = "11.222.333/0001-81", inscricaoEstadual = "123",
                cep = (string?)null, logradouro = (string?)null, numero = (string?)null, complemento = (string?)null, bairro = (string?)null,
                cidade = (string?)null, uf = (string?)null, telefone = "(47) 3000-1122", whatsApp = (string?)null, email = "contato@qa2.example",
                site = (string?)null, logoAnexoId = (Guid?)null, versao = versaoEmpresa
            };
            var naoExiste = Guid.NewGuid();

            // Sem sessão: 401; perfis legados: 403 — em todos os endpoints novos ou alterados da onda.
            var rotas = new (HttpMethod Metodo, string Caminho, object? Corpo)[]
            {
                (HttpMethod.Get, "/api/configuracoes/empresa", null),
                (HttpMethod.Put, "/api/configuracoes/empresa", corpoEmpresa),
                (HttpMethod.Get, "/api/empresa", null),
                (HttpMethod.Patch, $"/api/pedidos/{prontoGestor}/status", new { novaSituacao = "NotaFiscalEmitida", versao = 1, numeroNotaFiscal = "1" }),
                (HttpMethod.Get, "/api/produtos", null),
                (HttpMethod.Post, "/api/produtos", new { nome = "Indevido", categoria = "Caneca", referencia = "QA2-X" }),
                (HttpMethod.Put, $"/api/produtos/{produto.Id}", new { nome = "Indevido", categoria = "Caneca", referencia = "QA2-X", versao = produto.Versao }),
                (HttpMethod.Get, "/api/estoque/materias-primas", null),
                (HttpMethod.Post, "/api/estoque/materias-primas", new { nome = "Indevido", unidade = "un", quantidadeDisponivel = 0, estoqueMinimo = 0, referencia = "QA2-X" }),
                (HttpMethod.Put, $"/api/estoque/materias-primas/{material.Id}", new { nome = "Indevido", unidade = "un", quantidadeDisponivel = 100, estoqueMinimo = 0, referencia = "QA2-X" }),
                (HttpMethod.Delete, $"/api/produtos/{naoExiste}?versao=1", null)
            };
            foreach (var (metodo, caminho, corpo) in rotas)
            {
                await Envelope(await Enviar(anonimo, metodo, caminho, corpo), HttpStatusCode.Unauthorized, CodigosErro.NaoAutenticado, $"anônimo {metodo} {caminho}");
                await Envelope(await Enviar(atendente, metodo, caminho, corpo), HttpStatusCode.Forbidden, CodigosErro.AcessoNegado, $"Atendente {metodo} {caminho}");
                await Envelope(await Enviar(operador, metodo, caminho, corpo), HttpStatusCode.Forbidden, CodigosErro.AcessoNegado, $"Operador {metodo} {caminho}");
            }
            // Nada mudou pelas chamadas recusadas.
            Assert.Equal(versaoEmpresa, (await Ler(await administrador.GetAsync("/api/configuracoes/empresa"))).GetProperty("versao").GetInt32());
            Assert.Equal("Pronto", (await Ler(await gestor.GetAsync($"/api/pedidos/{prontoGestor}"))).GetProperty("situacao").GetString());

            // Dados da empresa: configuração só do Administrador; dados públicos para os dois.
            await Envelope(await gestor.GetAsync("/api/configuracoes/empresa"), HttpStatusCode.Forbidden, CodigosErro.AcessoNegado, "Gestor GET configuração");
            await Envelope(await gestor.PutAsJsonAsync("/api/configuracoes/empresa", corpoEmpresa), HttpStatusCode.Forbidden, CodigosErro.AcessoNegado, "Gestor PUT configuração");
            var salvo = await Ler(await administrador.PutAsJsonAsync("/api/configuracoes/empresa", corpoEmpresa));
            Assert.Equal("11222333000181", salvo.GetProperty("cnpj").GetString());
            Assert.Equal(versaoEmpresa + 1, salvo.GetProperty("versao").GetInt32());
            await Envelope(await administrador.PutAsJsonAsync("/api/configuracoes/empresa", corpoEmpresa), HttpStatusCode.Conflict, CodigosErro.ConflitoConcorrencia, "versão antiga");
            await Envelope(await administrador.PutAsJsonAsync("/api/configuracoes/empresa", corpoEmpresa with { cnpj = "11.222.333/0001-82", versao = versaoEmpresa + 1 }),
                HttpStatusCode.BadRequest, CodigosErro.Validacao, "CNPJ inválido");
            foreach (var c in new[] { gestor, administrador })
            {
                var publico = await Ler(await c.GetAsync("/api/empresa"));
                Assert.Equal("Empresa QA2", publico.GetProperty("nomeFantasia").GetString());
                Assert.True(publico.GetProperty("configurado").GetBoolean());
                Assert.False(publico.TryGetProperty("versao", out _));   // só dados públicos
            }

            // PATCH com NF: operação diária, Gestor e Administrador.
            foreach (var (c, pedido) in new[] { (gestor, prontoGestor), (administrador, prontoAdmin) })
            {
                var nf = await Ler(await MudarAsync(c, pedido, "NotaFiscalEmitida", "NF-QA2", hoje));
                Assert.Equal(("NotaFiscalEmitida", "NF-QA2"), (nf.GetProperty("situacao").GetString(), nf.GetProperty("numeroNotaFiscal").GetString()));
            }

            // Referências: Gestor e Administrador cadastram, editam e recebem 409/400 no envelope.
            var refs = new[] { (gestor, "Gestor", "QA2-G"), (administrador, "Administrador", "QA2-A") };
            foreach (var (c, perfil, prefixo) in refs)
            {
                var p = await Ler<ProdutoDto>(await c.PostAsJsonAsync("/api/produtos", new { nome = $"Produto ref {perfil}", categoria = "Caneca", referencia = $" {prefixo.ToLowerInvariant()}-1 " }));
                Assert.Equal($"{prefixo}-1", p.Referencia);   // trim + maiúsculas
                await Envelope(await c.PostAsJsonAsync("/api/produtos", new { nome = $"Outro produto ref {perfil}", categoria = "Caneca", referencia = $"{prefixo}-1" }),
                    HttpStatusCode.Conflict, CodigosErro.ReferenciaDuplicada, $"{perfil} produto duplicado");
                await Envelope(await c.PostAsJsonAsync("/api/produtos", new { nome = $"Produto ref inválida {perfil}", categoria = "Caneca", referencia = "com espaço" }),
                    HttpStatusCode.BadRequest, CodigosErro.Validacao, $"{perfil} produto referência inválida");
                var editado = await Ler<ProdutoDto>(await c.PutAsJsonAsync($"/api/produtos/{p.Id}", new { nome = p.Nome, categoria = "Caneca", referencia = (string?)null, versao = p.Versao }));
                Assert.Equal($"{prefixo}-1", editado.Referencia);   // em branco mantém
                var m = await Ler<MateriaPrimaDto>(await c.PostAsJsonAsync("/api/estoque/materias-primas", new MateriaPrimaRequest($"Material ref {perfil}", "un", 1, 0, $"{prefixo}-M")));
                Assert.Equal($"{prefixo}-M", m.Referencia);
                await Envelope(await c.PostAsJsonAsync("/api/estoque/materias-primas", new MateriaPrimaRequest($"Outro material ref {perfil}", "un", 1, 0, $"{prefixo}-M")),
                    HttpStatusCode.Conflict, CodigosErro.ReferenciaDuplicada, $"{perfil} material duplicado");
                await Envelope(await c.PutAsJsonAsync($"/api/estoque/materias-primas/{material.Id}", new MateriaPrimaRequest(material.Nome, "un", 100, 0, $"{prefixo}-M")),
                    HttpStatusCode.Conflict, CodigosErro.ReferenciaDuplicada, $"{perfil} material duplicado na edição");
            }
            var produtos = await Ler<List<ProdutoDto>>(await gestor.GetAsync("/api/produtos/catalogo?incluirInativos=true"));
            Assert.Contains(produtos, p => p.Referencia == "QA2-G-1");
            Assert.Contains(produtos, p => p.Referencia == "QA2-A-1");

            // Exclusão definitiva: só o Administrador (produto nunca usado).
            var descartavel = await Ler<ProdutoDto>(await gestor.PostAsJsonAsync("/api/produtos", new ProdutoRequest("Produto descartável QA2", "Caneca", null)));
            await Envelope(await gestor.DeleteAsync($"/api/produtos/{descartavel.Id}?versao={descartavel.Versao}"), HttpStatusCode.Forbidden, CodigosErro.AcessoNegado, "Gestor exclui produto");
            Assert.Equal(HttpStatusCode.NoContent, (await administrador.DeleteAsync($"/api/produtos/{descartavel.Id}?versao={descartavel.Versao}")).StatusCode);
        });
    }

    [PostgresFact]
    public async Task Regressao_orcamento_pedido_nota_fiscal_entregue_estoque_e_vendas()
    {
        await BancoTemporarioAsync("qa2_fluxo_test_", async cs =>
        {
            var pdf = new PdfCapturado();
            await using var f = new ApiPdfFactory(pdf, postgres: cs);
            await f.PrepararSeedAsync();
            using var c = await LoginAsync(f, Gestor);
            var hoje = f.Relogio.HojeLocal;
            var antes = (await Ler<DashboardDto>(await c.GetAsync("/api/dashboard"))).Indicadores;

            var clienteId = (await Ler(await c.PostAsJsonAsync("/api/clientes", new
                { tipoPessoa = "PessoaFisica", documento = "39053344705", nomeRazaoSocial = "Cliente Fluxo QA2", email = "fluxo.qa2@example.test" }))).GetProperty("id").GetGuid();
            var material = await Ler<MateriaPrimaDto>(await c.PostAsJsonAsync("/api/estoque/materias-primas", new MateriaPrimaRequest("Material fluxo QA2", "un", 10, 0)));
            // Custo 13,57: valor interno que nunca pode aparecer no PDF nem na proposta.
            var produto = await Ler<ProdutoDto>(await c.PostAsJsonAsync("/api/produtos", new ProdutoRequest("Produto fluxo QA2", "Caneca", null, 40, 13.57m,
                [new FichaTecnicaLinhaRequest(material.Id, 2)], Referencia: "QA2-FLUXO")));
            Assert.Equal("QA2-FLUXO", produto.Referencia);

            // PDF e proposta (orçamento em elaboração): referência no item; custo fora.
            var rascunho = (await CriarOrcamentoAsync(c, f.Relogio, clienteId, produto.Id, 3)).GetProperty("id").GetGuid();
            Assert.Equal(HttpStatusCode.OK, (await c.PostAsync($"/api/orcamentos/{rascunho}/exportacoes", null)).StatusCode);
            var item = Assert.Single(pdf.Documento!.Itens);
            Assert.Equal("QA2-FLUXO · Produto fluxo QA2", item.Titulo);
            var documento = JsonSerializer.Serialize(pdf.Documento);
            Assert.DoesNotContain("13,57", documento);
            Assert.DoesNotContain("13.57", documento);
            var proposta = await c.GetStringAsync($"/api/orcamentos/{rascunho}/proposta");
            Assert.DoesNotContain("13,57", proposta);

            var (_, pedido) = await AprovarAsync(c, f.Relogio, clienteId, produto.Id, 3);   // precisa de 6, há 10

            // Snapshot: renomear a referência do produto não altera o pedido já gerado.
            var atual = await Ler<ProdutoDto>(await c.GetAsync($"/api/produtos/{produto.Id}"));
            Assert.Equal("QA2-NOVA", (await Ler<ProdutoDto>(await c.PutAsJsonAsync($"/api/produtos/{produto.Id}",
                new { nome = atual.Nome, categoria = atual.Categoria, precoVenda = 40, custo = 13.57m, referencia = "qa2-nova", versao = atual.Versao }))).Referencia);
            var detalhe = await Ler(await c.GetAsync($"/api/pedidos/{pedido}"));
            Assert.Equal("QA2-FLUXO", detalhe.GetProperty("itens")[0].GetProperty("produtoReferencia").GetString());

            // Fluxo: produção consome a reserva; Pronto não vai direto para Entregue.
            f.Relogio.Avancar(TimeSpan.FromMinutes(1));
            Assert.Equal(HttpStatusCode.OK, (await MudarAsync(c, pedido, "EmProducao")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await MudarAsync(c, pedido, "Pronto")).StatusCode);
            await Envelope(await MudarAsync(c, pedido, "Entregue"), HttpStatusCode.Conflict, null, "Pronto → Entregue");
            await Envelope(await MudarAsync(c, pedido, "Entregue", numeroNf: "1"), HttpStatusCode.BadRequest, null, "NF fora da etapa");
            var nf = await Ler(await MudarAsync(c, pedido, "NotaFiscalEmitida", "  NF-77 ", hoje));
            Assert.Equal(("NF-77", hoje.ToString("yyyy-MM-dd")), (nf.GetProperty("numeroNotaFiscal").GetString(), nf.GetProperty("dataEmissaoNotaFiscal").GetString()));
            Assert.Equal("Entregue", nf.GetProperty("proximaSituacao").GetString());
            Assert.True(nf.GetProperty("podeCancelar").GetBoolean());
            var meio = (await Ler<DashboardDto>(await c.GetAsync("/api/dashboard"))).Indicadores;
            Assert.Equal(antes.PedidosEmAndamento + 1, meio.PedidosEmAndamento);   // NF conta como em andamento
            Assert.Contains((await Ler<ListaComContagemDto<PedidoListaItemDto>>(await c.GetAsync("/api/pedidos?status=NotaFiscalEmitida&periodo=todos"))).Itens, x => x.Id == pedido);

            var entregue = await Ler(await MudarAsync(c, pedido, "Entregue"));
            Assert.Equal("Entregue", entregue.GetProperty("situacao").GetString());
            Assert.Equal("NF-77", entregue.GetProperty("numeroNotaFiscal").GetString());
            Assert.Equal(JsonValueKind.Null, entregue.GetProperty("proximaSituacao").ValueKind);
            await Envelope(await MudarAsync(c, pedido, "Cancelado", observacao: "Tarde demais"), HttpStatusCode.Conflict, null, "cancelar entregue");

            // Vendas e estoque.
            var depois = (await Ler<DashboardDto>(await c.GetAsync("/api/dashboard"))).Indicadores;
            Assert.Equal(antes.PedidosEmAndamento, depois.PedidosEmAndamento);
            Assert.Equal(antes.PedidosConcluidosNoMes + 1, depois.PedidosConcluidosNoMes);
            Assert.Equal(antes.ValorEntregueNoMes + 120m, depois.ValorEntregueNoMes);
            var saldo = (await Ler<List<MateriaPrimaDto>>(await c.GetAsync("/api/estoque/materias-primas"))).Single(x => x.Id == material.Id);
            Assert.Equal((4m, 0m), (saldo.QuantidadeDisponivel, saldo.QuantidadeReservada));
            var movimentos = await Ler<PaginaResultado<MovimentoMateriaPrimaDto>>(await c.GetAsync($"/api/estoque/movimentos?materiaPrimaId={material.Id}"));
            Assert.Contains(movimentos.Itens, x => x.Tipo == TipoMovimentoMateriaPrima.SaidaPedido && x.PedidoId == pedido && x.Variacao == -6);
            var historico = await c.GetStringAsync($"/api/pedidos/{pedido}/historico");
            Assert.Contains($"NF NF-77 emitida em {Formatos.Data(hoje)}", historico);

            // Cancelamento a partir de "Nota fiscal emitida" (permitido como em Pronto), com motivo.
            var (_, outro) = await AprovarAsync(c, f.Relogio, clienteId, produto.Id, 1);
            foreach (var s in new[] { "EmProducao", "Pronto", "NotaFiscalEmitida" }) Assert.Equal(HttpStatusCode.OK, (await MudarAsync(c, outro, s)).StatusCode);
            await Envelope(await MudarAsync(c, outro, "Cancelado"), HttpStatusCode.BadRequest, null, "cancelar sem motivo");
            var cancelado = await Ler(await MudarAsync(c, outro, "Cancelado", observacao: "Cliente desistiu após a NF"));
            Assert.Equal("Cancelado", cancelado.GetProperty("situacao").GetString());
            Assert.Equal(JsonValueKind.Null, cancelado.GetProperty("numeroNotaFiscal").ValueKind);   // NF sem número continua nula
            Assert.Equal(antes.PedidosEmAndamento, (await Ler<DashboardDto>(await c.GetAsync("/api/dashboard"))).Indicadores.PedidosEmAndamento);
        });
    }
}

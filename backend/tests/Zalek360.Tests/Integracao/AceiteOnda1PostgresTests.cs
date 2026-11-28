using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zalek360.Application.Dtos;
using Zalek360.Application.Interfaces;
using Zalek360.Domain.Common;
using Zalek360.Domain.Entities;
using Zalek360.Domain.Enums;
using Zalek360.Infrastructure.Persistence;

namespace Zalek360.Tests.Integracao;

/// <summary>
/// QA da Onda 1, com PostgreSQL real:
/// matriz 200/401/403 dos endpoints novos (CNPJ, movimentos, filtro "Com pendência", indicador do dashboard) e dos
/// exclusivos do Administrador pela R1; e a regressão orçamento → pedido → estoque que gera os alertas da lista.
/// Provedores de CNPJ sempre simulados (nenhuma chamada externa).
/// </summary>
public sealed class AceiteOnda1PostgresTests
{
    private const string Cnpj = "19131243000197";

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
        var u = Usuario.Criar("Legado QA", $"legado.qa.{perfil.ToString().ToLowerInvariant()}@example.test", "hash", perfil, DateTime.UtcNow);
        c.DefaultRequestHeaders.Authorization = new("Bearer", scope.ServiceProvider.GetRequiredService<ITokenService>().Gerar(u, false).Token);
        return c;
    }

    private static async Task<HttpResponseMessage> Enviar(HttpClient c, HttpMethod metodo, string caminho, bool comCorpo)
    {
        using var req = new HttpRequestMessage(metodo, caminho);
        if (comCorpo) req.Content = JsonContent.Create(new { });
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

    private static async Task<T> Ler<T>(HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, $"HTTP {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<T>(PropostaApiTests.Json))!;
    }

    [PostgresFact]
    public async Task Matriz_R1_endpoints_da_onda1_e_exclusivos_do_administrador()
    {
        await BancoTemporarioAsync("qa_matriz_test_", async cs =>
        {
            await using var api = new ApiPdfFactory(postgres: cs);
            await api.PrepararSeedAsync();
            var falsos = new ProvedoresCnpjFalsos();
            falsos.Json("brasilapi.com.br", """{"razao_social":"OPEN KNOWLEDGE BRASIL","uf":"SP"}""");
            falsos.Json("open.cnpja.com", """{"company":{"name":"Open Knowledge Brasil"},"registrations":[{"number":"123","state":"SP","enabled":true}]}""");
            await using var f = api.WithWebHostBuilder(b => b.ConfigureTestServices(falsos.Substituir));

            using var anonimo = f.CreateClient();
            using var gestor = await LoginAsync(f, "gestao@zalekpersonalizados.com.br");
            using var administrador = await LoginAsync(f, "admin@zalekpersonalizados.com.br");
            using var atendente = Token(f, PerfilUsuario.Atendente);
            using var operador = Token(f, PerfilUsuario.Operador);

            var novas = new[]
            {
                $"/api/clientes/cnpj/{Cnpj}",
                "/api/estoque/movimentos",
                "/api/estoque/movimentos?pagina=2&tamanhoPagina=5",
                "/api/pedidos?comPendencia=true",
                "/api/pedidos?comPendencia=false&status=Aberto",
                "/api/dashboard"
            };

            // Sem sessão: 401; perfis legados: 403. Nenhum dos dois chega aos provedores de CNPJ.
            foreach (var caminho in novas)
            {
                await Envelope(await anonimo.GetAsync(caminho), HttpStatusCode.Unauthorized, CodigosErro.NaoAutenticado, $"anônimo {caminho}");
                await Envelope(await atendente.GetAsync(caminho), HttpStatusCode.Forbidden, CodigosErro.AcessoNegado, $"Atendente {caminho}");
                await Envelope(await operador.GetAsync(caminho), HttpStatusCode.Forbidden, CodigosErro.AcessoNegado, $"Operador {caminho}");
            }
            Assert.Empty(falsos.Chamadas);

            // Gestor e Administrador: 200 (R1 — Operacao).
            foreach (var caminho in novas)
                foreach (var (c, perfil) in new[] { (gestor, "Gestor"), (administrador, "Administrador") })
                {
                    var r = await c.GetAsync(caminho);
                    Assert.True(r.StatusCode == HttpStatusCode.OK, $"{perfil} {caminho}: {(int)r.StatusCode} {await r.Content.ReadAsStringAsync()}");
                }
            var cnpj = await Ler<ConsultaCnpjDto>(await administrador.GetAsync($"/api/clientes/cnpj/{Cnpj}"));
            Assert.True(cnpj.Encontrado);
            Assert.Equal("123", Assert.Single(cnpj.InscricoesEstaduais).Numero);

            // Parâmetros inválidos: 400 no envelope padrão (sem 500).
            foreach (var caminho in new[]
                     {
                         "/api/estoque/movimentos?materiaPrimaId=abc",
                         "/api/estoque/movimentos?pagina=x",
                         "/api/pedidos?comPendencia=talvez",
                         "/api/clientes/cnpj/abc"
                     })
                await Envelope(await gestor.GetAsync(caminho), HttpStatusCode.BadRequest, null, $"Gestor {caminho}");

            // R1: exclusivos do Administrador → 403 ACESSO_NEGADO para o Gestor; o Administrador passa da autorização.
            var id = Guid.NewGuid();
            var exclusivos = new (HttpMethod Metodo, string Caminho, bool Corpo, HttpStatusCode[] Admin)[]
            {
                (HttpMethod.Get, "/api/configuracoes/opcoes", false, [HttpStatusCode.OK]),
                (HttpMethod.Post, "/api/configuracoes/opcoes", true, [HttpStatusCode.BadRequest]),
                (HttpMethod.Put, $"/api/configuracoes/opcoes/{id}", true, [HttpStatusCode.BadRequest, HttpStatusCode.NotFound]),
                (HttpMethod.Get, "/api/configuracoes/modelos-proposta", false, [HttpStatusCode.OK]),
                (HttpMethod.Put, $"/api/configuracoes/modelos-proposta/{id}", true, [HttpStatusCode.BadRequest, HttpStatusCode.NotFound]),
                (HttpMethod.Get, "/api/usuarios", false, [HttpStatusCode.OK]),
                (HttpMethod.Post, "/api/usuarios", true, [HttpStatusCode.BadRequest]),
                (HttpMethod.Delete, $"/api/produtos/{id}?versao=1", false, [HttpStatusCode.NotFound])
            };
            foreach (var (metodo, caminho, corpo, esperadosAdmin) in exclusivos)
            {
                await Envelope(await Enviar(gestor, metodo, caminho, corpo), HttpStatusCode.Forbidden, CodigosErro.AcessoNegado, $"Gestor {metodo} {caminho}");
                await Envelope(await Enviar(anonimo, metodo, caminho, corpo), HttpStatusCode.Unauthorized, CodigosErro.NaoAutenticado, $"anônimo {metodo} {caminho}");
                var r = await Enviar(administrador, metodo, caminho, corpo);
                Assert.True(esperadosAdmin.Contains(r.StatusCode),
                    $"Administrador {metodo} {caminho}: {(int)r.StatusCode} {await r.Content.ReadAsStringAsync()}");
            }

            // Operação diária de apoio que o Gestor precisa (listas ativas e responsáveis).
            foreach (var caminho in new[] { "/api/catalogo/opcoes", "/api/usuarios/responsaveis", "/api/estoque/reposicao", "/api/estoque/pendencias" })
                foreach (var c in new[] { gestor, administrador })
                    Assert.Equal(HttpStatusCode.OK, (await c.GetAsync(caminho)).StatusCode);
        });
    }

    [PostgresFact]
    public async Task Regressao_orcamento_pedido_estoque_gera_alertas_da_lista_e_libera_ao_produzir()
    {
        await BancoTemporarioAsync("qa_fluxo_test_", async cs =>
        {
            await using var f = new ApiPdfFactory(postgres: cs);
            await f.PrepararSeedAsync();
            using var c = await LoginAsync(f, "gestao@zalekpersonalizados.com.br");
            var hoje = f.Relogio.HojeLocal;
            // O seed tem pedidos antigos (alguns com prazo vencido): o indicador é conferido por diferença.
            var pendentesAntes = (await Ler<DashboardDto>(await c.GetAsync("/api/dashboard"))).Indicadores.PedidosComPendencia;

            var cliente = await Ler<JsonElement>(await c.PostAsJsonAsync("/api/clientes", new
            { tipoPessoa = "PessoaJuridica", documento = Cnpj, nomeRazaoSocial = "Cliente Fluxo QA Ltda", inscricaoEstadual = "110.042.490.114", email = "fluxo.qa@example.test" }));
            var clienteId = cliente.GetProperty("id").GetGuid();
            var escasso = await Ler<MateriaPrimaDto>(await c.PostAsJsonAsync("/api/estoque/materias-primas", new MateriaPrimaRequest("Material escasso QA", "un", 1, 0)));
            var farto = await Ler<MateriaPrimaDto>(await c.PostAsJsonAsync("/api/estoque/materias-primas", new MateriaPrimaRequest("Material farto QA", "un", 100, 0)));
            var semFicha = await Ler<ProdutoDto>(await c.PostAsJsonAsync("/api/produtos", new ProdutoRequest("Produto sem ficha QA", "Caneca", null, 40, 12)));
            var comFalta = await Ler<ProdutoDto>(await c.PostAsJsonAsync("/api/produtos", new ProdutoRequest("Produto com falta QA", "Caneca", null, 40, 12,
                [new FichaTecnicaLinhaRequest(escasso.Id, 2)])));
            var completo = await Ler<ProdutoDto>(await c.PostAsJsonAsync("/api/produtos", new ProdutoRequest("Produto completo QA", "Caneca", null, 40, 12,
                [new FichaTecnicaLinhaRequest(farto.Id, 1)])));
            var opcoes = await Ler<JsonElement>(await c.GetAsync("/api/produtos/opcoes"));
            var tipo = opcoes.GetProperty("tiposPersonalizacao")[0].GetString();

            async Task<(Guid Orcamento, Guid Pedido)> Aprovar(Guid produtoId, int quantidade)
            {
                var o = await Ler<JsonElement>(await c.PostAsJsonAsync("/api/orcamentos", new
                {
                    clienteId, validade = hoje.AddDays(15), prazoEstimadoDiasUteis = 5, desconto = 0,
                    itens = new[] { new { produtoId, quantidade, valorUnitario = 40, valorPersonalizacaoUnitario = 0, tipoPersonalizacao = tipo, corPeca = "Preta", anexoIds = Array.Empty<Guid>() } }
                }));
                var orcamentoId = o.GetProperty("id").GetGuid();
                var ag = await Ler<JsonElement>(await c.PostAsJsonAsync($"/api/orcamentos/{orcamentoId}/aguardando-retorno",
                    new { meioApresentacao = "Email", versao = o.GetProperty("versao").GetInt32() }));
                var d = await Ler<JsonElement>(await c.PostAsJsonAsync($"/api/orcamentos/{orcamentoId}/decisao",
                    new { resultado = "Aprovado", meioContato = "Email", dataHora = f.Relogio.AgoraUtc, versao = ag.GetProperty("versao").GetInt32() }));
                return (orcamentoId, d.GetProperty("pedidoGerado").GetProperty("id").GetGuid());
            }

            var (orcamentoFicha, pFicha) = await Aprovar(semFicha.Id, 1);
            var (_, pFalta) = await Aprovar(comFalta.Id, 3);   // precisa de 6, há 1 → faltam 5
            var (_, pOk) = await Aprovar(completo.Id, 1);

            // Lista do cliente: alertas calculados a partir da aprovação real (pendência de ficha e reserva parcial).
            var lista = (await Ler<ListaComContagemDto<PedidoListaItemDto>>(await c.GetAsync($"/api/pedidos?clienteId={clienteId}&tamanhoPagina=100")))
                .Itens.ToDictionary(x => x.Id, x => x.Alertas);
            Assert.Equal((true, false, false), (lista[pFicha].SemFichaTecnica, lista[pFicha].FaltaMaterial, lista[pFicha].PrazoVencido));
            Assert.Equal((false, true, false), (lista[pFalta].SemFichaTecnica, lista[pFalta].FaltaMaterial, lista[pFalta].PrazoVencido));
            Assert.Equal(["Material escasso QA (faltam 5 un)"], lista[pFalta].MateriaisEmFalta);
            Assert.Equal((false, false, false), (lista[pOk].SemFichaTecnica, lista[pOk].FaltaMaterial, lista[pOk].PrazoVencido));
            var comPendencia = await Ler<ListaComContagemDto<PedidoListaItemDto>>(await c.GetAsync($"/api/pedidos?clienteId={clienteId}&comPendencia=true"));
            Assert.Equal(new HashSet<Guid> { pFicha, pFalta }, comPendencia.Itens.Select(x => x.Id).ToHashSet());
            Assert.Equal(pendentesAntes + 2, (await Ler<DashboardDto>(await c.GetAsync("/api/dashboard"))).Indicadores.PedidosComPendencia);

            // O alerta da lista bate com o detalhe: o pedido sinalizado não inicia a produção.
            async Task<HttpResponseMessage> Mudar(Guid pedido, string situacao)
            {
                var versao = (await Ler<JsonElement>(await c.GetAsync($"/api/pedidos/{pedido}"))).GetProperty("versao").GetInt32();
                return await c.PatchAsJsonAsync($"/api/pedidos/{pedido}/status", new { novaSituacao = situacao, versao });
            }
            foreach (var bloqueado in new[] { pFicha, pFalta })
                Assert.Equal(HttpStatusCode.Conflict, (await Mudar(bloqueado, "EmProducao")).StatusCode);
            var materiaisFalta = await Ler<JsonElement>(await c.GetAsync($"/api/pedidos/{pFalta}/materiais"));
            Assert.True(materiaisFalta.GetProperty("temPendencia").GetBoolean());
            Assert.False(materiaisFalta.GetProperty("podeIniciarProducao").GetBoolean());

            // Pedido completo: produz, consome a reserva e a saída aparece primeiro em /api/estoque/movimentos.
            f.Relogio.Avancar(TimeSpan.FromMinutes(1));   // relógio fixo: separa o instante da saída do cadastro e da reserva
            Assert.Equal(HttpStatusCode.OK, (await Mudar(pOk, "EmProducao")).StatusCode);
            var movimentos = await Ler<PaginaResultado<MovimentoMateriaPrimaDto>>(await c.GetAsync($"/api/estoque/movimentos?materiaPrimaId={farto.Id}"));
            Assert.Equal(3, movimentos.Total);   // cadastro (+100), reserva (+1) e saída (−1)
            Assert.Equal((TipoMovimentoMateriaPrima.SaidaPedido, pOk, -1m), (movimentos.Itens[0].Tipo, movimentos.Itens[0].PedidoId!.Value, movimentos.Itens[0].Variacao));
            Assert.Contains(movimentos.Itens, x => x.Tipo == TipoMovimentoMateriaPrima.Reserva && x.PedidoId == pOk && x.Variacao == 1);
            Assert.False((await Ler<ListaComContagemDto<PedidoListaItemDto>>(await c.GetAsync($"/api/pedidos?clienteId={clienteId}&tamanhoPagina=100")))
                .Itens.Single(x => x.Id == pOk).Alertas.FaltaMaterial);

            // Cancelado sai dos alertas e do indicador.
            Assert.Equal(HttpStatusCode.OK, (await c.PatchAsJsonAsync($"/api/pedidos/{pFicha}/status", new
            {
                novaSituacao = "Cancelado", observacao = "Cancelamento QA",
                versao = (await Ler<JsonElement>(await c.GetAsync($"/api/pedidos/{pFicha}"))).GetProperty("versao").GetInt32()
            })).StatusCode);
            var depois = (await Ler<ListaComContagemDto<PedidoListaItemDto>>(await c.GetAsync($"/api/pedidos?clienteId={clienteId}&comPendencia=true")))
                .Itens.Select(x => x.Id).ToList();
            Assert.Equal([pFalta], depois);
            Assert.Equal(pendentesAntes + 1, (await Ler<DashboardDto>(await c.GetAsync("/api/dashboard"))).Indicadores.PedidosComPendencia);

            // Item 5: a IE do PJ chega ao resumo do cliente no orçamento e no pedido.
            var orcamento = await Ler<JsonElement>(await c.GetAsync($"/api/orcamentos/{orcamentoFicha}"));
            Assert.Equal("110.042.490.114", orcamento.GetProperty("cliente").GetProperty("inscricaoEstadual").GetString());
            var pedido = await Ler<JsonElement>(await c.GetAsync($"/api/pedidos/{pFalta}"));
            Assert.Equal("110.042.490.114", pedido.GetProperty("cliente").GetProperty("inscricaoEstadual").GetString());
        });
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zalek360.Application.Interfaces;
using Zalek360.Domain.Common;
using Zalek360.Domain.Entities;
using Zalek360.Domain.Enums;
using Zalek360.Infrastructure.Persistence;

namespace Zalek360.Tests.Integracao;

/// <summary>
/// QA da Onda 2 (item 9, telas): POST /api/catalogo/opcoes em PostgreSQL — autorização (401/403 nos perfis legados),
/// opção cadastrada no orçamento usada pelo item (texto = nome da opção), associação por chave, opção inativada mantida
/// na edição do orçamento que já a usava e recusada em orçamento novo, e 409 ao recadastrar a inativa.
/// </summary>
public sealed class AceiteOnda2ListasPostgresTests
{
    private static async Task<HttpClient> LoginAsync(WebApplicationFactory<Program> f, string email)
    {
        var c = f.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await c.PostAsJsonAsync("/api/auth/login", new { email, senha = "Zalek@2026" })).StatusCode);
        return c;
    }

    private static HttpClient Token(WebApplicationFactory<Program> f, PerfilUsuario perfil)
    {
        var c = f.CreateClient();
        using var scope = f.Services.CreateScope();
        var u = Usuario.Criar("Legado QA", $"legado.qa2b.{perfil.ToString().ToLowerInvariant()}@example.test", "hash", perfil, DateTime.UtcNow);
        c.DefaultRequestHeaders.Authorization = new("Bearer", scope.ServiceProvider.GetRequiredService<ITokenService>().Gerar(u, false).Token);
        return c;
    }

    private static async Task<JsonElement> Ler(HttpResponseMessage r, HttpStatusCode esperado)
    {
        var corpo = await r.Content.ReadAsStringAsync();
        Assert.True(r.StatusCode == esperado, $"esperado {(int)esperado}, recebido {(int)r.StatusCode}: {corpo}");
        return JsonDocument.Parse(corpo).RootElement.Clone();
    }

    private static async Task Envelope(HttpResponseMessage r, HttpStatusCode status, string codigo)
    {
        var json = await Ler(r, status);
        Assert.Equal((int)status, json.GetProperty("status").GetInt32());
        Assert.Equal(codigo, json.GetProperty("code").GetString());
        Assert.Equal(JsonValueKind.Object, json.GetProperty("errors").ValueKind);
    }

    [PostgresFact]
    public async Task Cadastrar_opcao_no_orcamento_autoriza_associa_e_respeita_inativas()
    {
        var admin = Environment.GetEnvironmentVariable("ZALEK_TEST_POSTGRES")!;
        var nome = "qa2b_listas_test_" + Guid.NewGuid().ToString("N");
        await using var conexao = new NpgsqlConnection(admin); await conexao.OpenAsync();
        await using (var cmd = new NpgsqlCommand($"CREATE DATABASE {nome}", conexao) { CommandTimeout = 120 }) await cmd.ExecuteNonQueryAsync();
        try
        {
            var cs = new NpgsqlConnectionStringBuilder(admin) { Database = nome }.ConnectionString;
            await using (var db = new ZalekDbContext(new DbContextOptionsBuilder<ZalekDbContext>().UseNpgsql(cs).Options)) await db.Database.MigrateAsync();
            await using var f = new ApiPdfFactory(postgres: cs);
            await f.PrepararSeedAsync();
            using var gestor = await LoginAsync(f, "gestao@zalekpersonalizados.com.br");
            using var administrador = await LoginAsync(f, "admin@zalekpersonalizados.com.br");
            using var anonimo = f.CreateClient();
            var corpo = new { tipo = "CorPeca", nome = "Coral QA" };

            // Autorização: sem sessão 401; perfis legados 403; nada é criado.
            await Envelope(await anonimo.PostAsJsonAsync("/api/catalogo/opcoes", corpo), HttpStatusCode.Unauthorized, CodigosErro.NaoAutenticado);
            foreach (var perfil in new[] { PerfilUsuario.Atendente, PerfilUsuario.Operador })
            {
                using var legado = Token(f, perfil);
                await Envelope(await legado.PostAsJsonAsync("/api/catalogo/opcoes", corpo), HttpStatusCode.Forbidden, CodigosErro.AcessoNegado);
            }
            using (var scope = f.Services.CreateScope())
                Assert.False(await scope.ServiceProvider.GetRequiredService<ZalekDbContext>().OpcoesCatalogo.AnyAsync(o => o.Nome == "Coral QA"));

            // Gestor cadastra; mesma chave (caixa/espaços/acento) devolve a existente; tipo fora do orçamento é recusado.
            var opcao = await Ler(await gestor.PostAsJsonAsync("/api/catalogo/opcoes", corpo), HttpStatusCode.Created);
            var opcaoId = opcao.GetProperty("id").GetGuid();
            Assert.Equal(opcaoId, (await Ler(await administrador.PostAsJsonAsync("/api/catalogo/opcoes", new { tipo = "CorPeca", nome = "  córal   qa " }), HttpStatusCode.OK)).GetProperty("id").GetGuid());
            await Envelope(await gestor.PostAsJsonAsync("/api/catalogo/opcoes", new { tipo = "CategoriaMateriaPrima", nome = "Tecidos" }), HttpStatusCode.BadRequest, CodigosErro.Validacao);

            // Uso no orçamento: com id, o texto vira o nome da opção; sem id, o texto é mantido e associado pela chave.
            Guid clienteId, produtoId;
            using (var scope = f.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ZalekDbContext>();
                clienteId = await db.Clientes.Select(x => x.Id).FirstAsync();
                produtoId = await db.Produtos.Where(x => x.Ativo).Select(x => x.Id).FirstAsync();
            }
            var tipo = (await Ler(await gestor.GetAsync("/api/produtos/opcoes"), HttpStatusCode.OK)).GetProperty("tiposPersonalizacao")[0].GetString();
            object Pedido(Guid? itemId, Guid? corId, string cor, int? versao) => new
            {
                clienteId, validade = f.Relogio.HojeLocal.AddDays(15), prazoEstimadoDiasUteis = 5, desconto = 0, versao,
                itens = new[] { new { id = itemId, produtoId, quantidade = 1, valorUnitario = 40, valorPersonalizacaoUnitario = 0, tipoPersonalizacao = tipo,
                    corPeca = cor, corPecaOpcaoId = corId, anexoIds = Array.Empty<Guid>() } }
            };
            var comId = await Ler(await gestor.PostAsJsonAsync("/api/orcamentos", Pedido(null, opcaoId, "texto ignorado", null)), HttpStatusCode.Created);
            var item = comId.GetProperty("itens")[0];
            Assert.Equal("Coral QA", item.GetProperty("personalizacao").GetProperty("corPeca").GetString());
            Assert.Equal(opcaoId, item.GetProperty("personalizacao").GetProperty("corPecaOpcaoId").GetGuid());
            var semId = await Ler(await gestor.PostAsJsonAsync("/api/orcamentos", Pedido(null, null, "CORAL  qa", null)), HttpStatusCode.Created);
            var livre = semId.GetProperty("itens")[0].GetProperty("personalizacao");
            Assert.Equal("CORAL  qa", livre.GetProperty("corPeca").GetString());
            Assert.Equal(opcaoId, livre.GetProperty("corPecaOpcaoId").GetGuid());

            // Administrador inativa a opção em Configurações.
            var lista = await Ler(await administrador.GetAsync("/api/configuracoes/opcoes"), HttpStatusCode.OK);
            var atual = lista.EnumerateArray().Single(x => x.GetProperty("id").GetGuid() == opcaoId);
            await Ler(await administrador.PutAsJsonAsync($"/api/configuracoes/opcoes/{opcaoId}",
                new { tipo = "CorPeca", nome = "Coral QA", ativo = false, ordem = atual.GetProperty("ordem").GetInt32(), versao = atual.GetProperty("versao").GetInt32() }), HttpStatusCode.OK);

            // Edição do orçamento que já usava a opção: mantém (texto e id). Orçamento novo com a inativa: 400 no item.
            var editado = await Ler(await gestor.PutAsJsonAsync($"/api/orcamentos/{comId.GetProperty("id").GetGuid()}",
                Pedido(item.GetProperty("id").GetGuid(), opcaoId, "Coral QA", comId.GetProperty("versao").GetInt32())), HttpStatusCode.OK);
            Assert.Equal(opcaoId, editado.GetProperty("itens")[0].GetProperty("personalizacao").GetProperty("corPecaOpcaoId").GetGuid());
            var recusado = await Ler(await gestor.PostAsJsonAsync("/api/orcamentos", Pedido(null, opcaoId, "Coral QA", null)), HttpStatusCode.BadRequest);
            Assert.True(recusado.GetProperty("errors").TryGetProperty("itens[0].corPecaOpcaoId", out _), recusado.ToString());
            // Texto livre igual à inativa: o texto fica, sem associação (só opções ativas associam).
            var semAssociacao = await Ler(await gestor.PostAsJsonAsync("/api/orcamentos", Pedido(null, null, "Coral QA", null)), HttpStatusCode.Created);
            Assert.Equal(JsonValueKind.Null, semAssociacao.GetProperty("itens")[0].GetProperty("personalizacao").GetProperty("corPecaOpcaoId").ValueKind);

            // Recadastrar a inativa pelo orçamento: 409 (reativar é do Administrador).
            await Envelope(await gestor.PostAsJsonAsync("/api/catalogo/opcoes", corpo), HttpStatusCode.Conflict, CodigosErro.RegistroDuplicado);
            Assert.DoesNotContain((await Ler(await gestor.GetAsync("/api/catalogo/opcoes"), HttpStatusCode.OK)).EnumerateArray(),
                x => x.GetProperty("id").GetGuid() == opcaoId);
        }
        finally
        {
            await using var cmd = new NpgsqlCommand($"DROP DATABASE {nome} WITH (FORCE)", conexao) { CommandTimeout = 120 };
            await cmd.ExecuteNonQueryAsync();
        }
    }
}

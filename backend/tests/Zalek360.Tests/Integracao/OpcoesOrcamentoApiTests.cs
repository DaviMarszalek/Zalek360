using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Zalek360.Application.Dtos;
using Zalek360.Application.Interfaces;
using Zalek360.Domain.Common;
using Zalek360.Domain.Entities;
using Zalek360.Domain.Enums;
using Zalek360.Infrastructure.Persistence;

namespace Zalek360.Tests.Integracao;

/// <summary>Item 9: POST /api/catalogo/opcoes — "Cadastrar nova opção" no orçamento (cor da peça, cores da arte, local de aplicação).</summary>
public sealed class OpcoesOrcamentoApiTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private static HttpClient Cliente(ApiPdfFactory f, PerfilUsuario perfil)
    {
        var c = f.CreateClient();
        using var scope = f.Services.CreateScope();
        var u = scope.ServiceProvider.GetRequiredService<ZalekDbContext>().Usuarios.First(x => x.Perfil == perfil);
        c.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", scope.ServiceProvider.GetRequiredService<ITokenService>().Gerar(u, false).Token);
        return c;
    }

    private static async Task<T> Ler<T>(HttpResponseMessage r, HttpStatusCode esperado)
    {
        Assert.True(r.StatusCode == esperado, $"HTTP {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<T>(Json))!;
    }

    [Theory]
    [InlineData(PerfilUsuario.Gestor)]
    [InlineData(PerfilUsuario.Administrador)]
    public async Task Operacao_cadastra_opcao_do_orcamento_e_mesma_chave_devolve_a_existente(PerfilUsuario perfil)
    {
        await using var f = new ApiPdfFactory(); await f.PrepararSeedAsync();
        using var c = Cliente(f, perfil);
        var nova = await Ler<OpcaoCatalogoDto>(await c.PostAsJsonAsync("/api/catalogo/opcoes", new NovaOpcaoRequest(TipoOpcaoCatalogo.CorPeca, "  Verde limão  "), Json), HttpStatusCode.Created);
        Assert.Equal((TipoOpcaoCatalogo.CorPeca, "Verde limão", true), (nova.Tipo, nova.Nome, nova.Ativo));

        // Mesma chave (acento, caixa e espaços): devolve a existente, sem duplicar.
        var mesma = await Ler<OpcaoCatalogoDto>(await c.PostAsJsonAsync("/api/catalogo/opcoes", new NovaOpcaoRequest(TipoOpcaoCatalogo.CorPeca, "VERDE   LIMAO"), Json), HttpStatusCode.OK);
        Assert.Equal(nova.Id, mesma.Id);
        foreach (var tipo in new[] { TipoOpcaoCatalogo.CorArte, TipoOpcaoCatalogo.LocalAplicacao })
            await Ler<OpcaoCatalogoDto>(await c.PostAsJsonAsync("/api/catalogo/opcoes", new NovaOpcaoRequest(tipo, $"Opção {tipo}"), Json), HttpStatusCode.Created);

        var ativas = await Ler<List<OpcaoCatalogoDto>>(await c.GetAsync("/api/catalogo/opcoes"), HttpStatusCode.OK);
        Assert.Single(ativas, x => x.Tipo == TipoOpcaoCatalogo.CorPeca && x.Nome == "Verde limão");
        Assert.Contains(ativas, x => x.Tipo == TipoOpcaoCatalogo.LocalAplicacao);
    }

    [Fact]
    public async Task Tipo_fora_do_orcamento_nome_invalido_e_opcao_inativa_sao_recusados_e_sem_sessao_401()
    {
        await using var f = new ApiPdfFactory(); await f.PrepararSeedAsync();
        using var gestor = Cliente(f, PerfilUsuario.Gestor);
        foreach (var tipo in new[] { TipoOpcaoCatalogo.CategoriaProduto, TipoOpcaoCatalogo.CategoriaMateriaPrima, TipoOpcaoCatalogo.TipoPersonalizacao, TipoOpcaoCatalogo.CondicaoPagamento, TipoOpcaoCatalogo.MotivoDecisao })
        {
            var r = await gestor.PostAsJsonAsync("/api/catalogo/opcoes", new NovaOpcaoRequest(tipo, "Qualquer"), Json);
            Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
            Assert.Contains("\"tipo\"", await r.Content.ReadAsStringAsync());
        }
        var semTipo = await gestor.PostAsJsonAsync("/api/catalogo/opcoes", new { nome = "Sem tipo" });
        Assert.Equal(HttpStatusCode.BadRequest, semTipo.StatusCode);
        var longo = await gestor.PostAsJsonAsync("/api/catalogo/opcoes", new NovaOpcaoRequest(TipoOpcaoCatalogo.CorPeca, new string('x', 51)), Json);
        Assert.Equal(HttpStatusCode.BadRequest, longo.StatusCode);
        Assert.Contains("50 caracteres", await longo.Content.ReadAsStringAsync());
        await Ler<OpcaoCatalogoDto>(await gestor.PostAsJsonAsync("/api/catalogo/opcoes", new NovaOpcaoRequest(TipoOpcaoCatalogo.LocalAplicacao, new string('x', 100)), Json), HttpStatusCode.Created);
        Assert.Equal(HttpStatusCode.BadRequest, (await gestor.PostAsJsonAsync("/api/catalogo/opcoes", new NovaOpcaoRequest(TipoOpcaoCatalogo.CorArte, "  "), Json)).StatusCode);

        // Inativa (pelo Administrador em Configurações): o orçamento não reativa; 409 com orientação.
        using var admin = Cliente(f, PerfilUsuario.Administrador);
        var criada = await Ler<OpcaoCatalogoDto>(await gestor.PostAsJsonAsync("/api/catalogo/opcoes", new NovaOpcaoRequest(TipoOpcaoCatalogo.CorArte, "Neon"), Json), HttpStatusCode.Created);
        await Ler<OpcaoCatalogoDto>(await admin.PutAsJsonAsync($"/api/configuracoes/opcoes/{criada.Id}",
            new OpcaoCatalogoRequest(TipoOpcaoCatalogo.CorArte, "Neon", false, criada.Ordem, criada.Versao), Json), HttpStatusCode.OK);
        var inativa = await gestor.PostAsJsonAsync("/api/catalogo/opcoes", new NovaOpcaoRequest(TipoOpcaoCatalogo.CorArte, "neon"), Json);
        Assert.Equal(HttpStatusCode.Conflict, inativa.StatusCode);
        Assert.Contains(CodigosErro.RegistroDuplicado, await inativa.Content.ReadAsStringAsync());

        // O cadastro geral continua só para o Administrador.
        Assert.Equal(HttpStatusCode.Forbidden, (await gestor.PostAsJsonAsync("/api/configuracoes/opcoes", new OpcaoCatalogoRequest(TipoOpcaoCatalogo.CorPeca, "Lilás"), Json)).StatusCode);
        using var anonimo = f.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.PostAsJsonAsync("/api/catalogo/opcoes", new NovaOpcaoRequest(TipoOpcaoCatalogo.CorPeca, "Lilás"), Json)).StatusCode);
    }
}

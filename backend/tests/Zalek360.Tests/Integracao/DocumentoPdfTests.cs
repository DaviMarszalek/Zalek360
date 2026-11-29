using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Zalek360.Application.Common;
using Zalek360.Application.Dtos;
using Zalek360.Application.Interfaces;
using Zalek360.Application.Services;
using Zalek360.Domain.Enums;
using Zalek360.Infrastructure.Documentos;
using Zalek360.Infrastructure.Options;
using Zalek360.Infrastructure.Persistence;
using Zalek360.Infrastructure.Persistence.Seed;
using Zalek360.Tests.Aplicacao;
using Zalek360.Tests.Suporte;

namespace Zalek360.Tests.Integracao;

public class DocumentoPdfTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Pdf_real_com_anexo_ausente_ou_ilegivel_nao_falha(bool ilegivel)
    {
        var temporario = Path.GetTempFileName();
        try
        {
            if (ilegivel) await File.WriteAllTextAsync(temporario, "não é uma imagem");
            else File.Delete(temporario);
            var o = OrcamentoDocumentoTests.Orcamento();
            o = o with { Itens = o.Itens.Select(i => i with { Anexos = new[] {
                new AnexoDto(Guid.NewGuid(), "arte-ausente.png", ".png", "image/png", 100, true),
                new AnexoDto(Guid.NewGuid(), "arte-ilegivel.jpg", ".jpg", "image/jpeg", 100, true)
            } }).ToArray() };
            var relogio = new RelogioFixo();
            var dto = OrcamentoDocumentoService.Montar(o, OrcamentoDocumentoTests.Cliente(),
                new EmpresaOptions { CaminhoLogo = temporario }, relogio, relogio.AgoraUtc);
            var bytes = await new GeradorDocumentoOrcamento().GerarAsync(dto, default);
            Assert.True(bytes.Length > 1000);
            Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
            Assert.Equal(2, dto.Itens[0].Artes.Count);
        }
        finally { if (File.Exists(temporario)) File.Delete(temporario); }
    }

    [Fact]
    public async Task Pdf_real_com_inscricao_estadual_do_cliente_e_gerado_com_texto_seguro()
    {
        var relogio = new RelogioFixo();
        var dto = OrcamentoDocumentoService.Montar(OrcamentoDocumentoTests.Orcamento(),
            OrcamentoDocumentoTests.Cliente() with { InscricaoEstadual = "123.456.789😀" }, new EmpresaOptions(), relogio, relogio.AgoraUtc);
        var bytes = await new GeradorDocumentoOrcamento().GerarAsync(dto, default);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
        var seguro = TextoPdf.Sanitizar(dto);
        Assert.Contains(seguro.DadosCliente, c => c.Rotulo == "CNPJ" && c.Valor == "38.221.907/0001-53 · IE 123.456.789");
    }

    [Fact]
    public async Task Pdf_real_com_ie_da_empresa_junto_do_cnpj_e_gerado_com_texto_seguro()
    {
        var relogio = new RelogioFixo();
        var dto = OrcamentoDocumentoService.Montar(OrcamentoDocumentoTests.Orcamento(), OrcamentoDocumentoTests.Cliente(),
            new EmpresaOptions { NomeFantasia = "Zalek", Cnpj = "38221907000153" }, relogio, relogio.AgoraUtc, "987.654.321😀");
        var bytes = await new GeradorDocumentoOrcamento().GerarAsync(dto, default);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
        Assert.Contains("CNPJ: 38.221.907/0001-53 · IE 987.654.321", TextoPdf.Sanitizar(dto).Rodape);
    }

    [Fact]
    public async Task Pdf_real_com_referencia_do_produto_no_item_e_gerado_com_texto_seguro_e_sem_custo()
    {
        var relogio = new RelogioFixo();
        var o = OrcamentoDocumentoTests.Orcamento();
        o = o with { Itens = o.Itens.Select(i => i with { ProdutoReferencia = "PRD-0001😀" }).ToArray() };
        var dto = OrcamentoDocumentoService.Montar(o, OrcamentoDocumentoTests.Cliente(), new EmpresaOptions(), relogio, relogio.AgoraUtc);
        var bytes = await new GeradorDocumentoOrcamento().GerarAsync(dto, default);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
        var item = Assert.Single(TextoPdf.Sanitizar(dto).Itens);
        Assert.Equal("PRD-0001", item.Referencia);
        Assert.Equal("PRD-0001 · Camisa Polo", item.Titulo);
        // O item do documento continua sem custo/margem: só os campos públicos do contrato.
        Assert.DoesNotContain(typeof(ItemDocumentoDto).GetProperties(), p => p.Name.Contains("Custo") || p.Name.Contains("Margem"));
    }
}

/// <summary>Pipeline HTTP e autenticação reais, banco relacional isolado e os dados reais do seed.</summary>
public sealed class ApiPdfFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _conexao = new("DataSource=:memory:");
    private readonly IGeradorDocumentoOrcamento? _gerador;
    private readonly INumeradorDocumentos? _numerador;
    private readonly IEmailPropostaSender? _email;
    private readonly string? _postgres;
    public RelogioFixo Relogio { get; } = new() { Agora = DateTime.UtcNow };

    public ApiPdfFactory(IGeradorDocumentoOrcamento? gerador = null, INumeradorDocumentos? numerador = null, IEmailPropostaSender? email = null, string? postgres = null)
    {
        _gerador = gerador;
        _numerador = numerador;
        _email = email; _postgres = postgres;
        _conexao.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("Jwt:Chave", "chave-isolada-teste-pdf-zalek360-mais-32-caracteres");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<ZalekDbContext>>();
            services.RemoveAll<ZalekDbContext>();
            services.AddDbContext<ZalekDbContext>(o => { if (_postgres is null) o.UseSqlite(_conexao); else o.UseNpgsql(_postgres); });
            services.PostConfigure<BancoOptions>(o =>
            {
                o.AplicarMigrationsNaInicializacao = false; o.VerificarEsquema = false; o.ExecutarSeed = false;
            });
            services.PostConfigure<RotinasOptions>(o => { o.ExpiracaoHabilitada = false; o.LimpezaAnexosHabilitada = false; });
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Relogio);
            if (_email is not null) { services.RemoveAll<IEmailPropostaSender>(); services.AddSingleton(_email); }
            if (_gerador is not null)
            {
                services.RemoveAll<IGeradorDocumentoOrcamento>();
                services.AddSingleton(_gerador);
            }
            if (_numerador is not null)
            {
                services.RemoveAll<INumeradorDocumentos>();
                services.AddSingleton(_numerador);
            }
        });
    }

    public async Task PrepararSeedAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ZalekDbContext>();
        await db.Database.EnsureCreatedAsync();
        await new DbSeeder(db, scope.ServiceProvider.GetRequiredService<IClock>(),
            scope.ServiceProvider.GetRequiredService<IPasswordHasher>(), NullLogger.Instance).ExecutarAsync("Zalek@2026", default);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _conexao.Dispose();
    }
}

public class EndpointPdfTests
{
    [Fact]
    public async Task Json_malformado_retorna_400_no_contrato_de_erro_padrao()
    {
        await using var factory = new ApiPdfFactory();
        await factory.PrepararSeedAsync();
        using var client = factory.CreateClient();
        using var corpo = new StringContent("{\"email\":", Encoding.UTF8, "application/json");

        var resposta = await client.PostAsync("/api/auth/login", corpo);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        using var json = await System.Text.Json.JsonDocument.ParseAsync(await resposta.Content.ReadAsStreamAsync());
        var raiz = json.RootElement;
        Assert.Equal(400, raiz.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(raiz.GetProperty("code").GetString()));
        Assert.False(string.IsNullOrWhiteSpace(raiz.GetProperty("message").GetString()));
        Assert.Equal(System.Text.Json.JsonValueKind.Object, raiz.GetProperty("errors").ValueKind);
        Assert.NotEmpty(raiz.GetProperty("errors").EnumerateObject());
    }

    [Fact]
    public async Task Falha_na_geracao_nao_registra_exportacao_e_perfis_sem_operacao_nao_podem_exportar()
    {
        await using var factory = new ApiPdfFactory(new GeradorComFalha());
        await factory.PrepararSeedAsync();
        using var client = factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ZalekDbContext>();
        var o = await db.Orcamentos.SingleAsync(o => o.Numero == 123);
        var antes = await db.HistoricoEventos.CountAsync();
        var usuario = await db.Usuarios.FirstAsync(u => u.Perfil == PerfilUsuario.Gestor);
        var tokens = scope.ServiceProvider.GetRequiredService<ITokenService>();
        var operador = Zalek360.Domain.Entities.Usuario.Criar("Operador", "operador@example.com", "hash",
            PerfilUsuario.Operador, factory.Relogio.AgoraUtc);
        client.DefaultRequestHeaders.Authorization = new("Bearer", tokens.Gerar(operador, false).Token);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"/api/orcamentos/{o.Id}/exportacoes", null)).StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", tokens.Gerar(usuario, false).Token);
        Assert.Equal(HttpStatusCode.InternalServerError, (await client.PostAsync($"/api/orcamentos/{o.Id}/exportacoes", null)).StatusCode);
        Assert.Equal(antes, await db.HistoricoEventos.CountAsync());
    }

    private sealed class GeradorComFalha : IGeradorDocumentoOrcamento
    {
        public Task<byte[]> GerarAsync(OrcamentoDocumentoDto documento, CancellationToken ct) =>
            throw new IOException("Falha simulada no renderizador.");
    }

    [Theory]
    [InlineData("admin@zalekpersonalizados.com.br")]
    [InlineData("gestao@zalekpersonalizados.com.br")]
    public async Task Endpoint_autentica_exporta_seed_e_grava_historico_somente_no_post(string email)
    {
        await using var factory = new ApiPdfFactory();
        await factory.PrepararSeedAsync();
        using var client = factory.CreateClient();
        var inexistente = Guid.NewGuid();
        var semLogin = await client.GetAsync($"/api/orcamentos/{inexistente}/exportar-pdf");
        Assert.Equal(HttpStatusCode.Unauthorized, semLogin.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsync($"/api/orcamentos/{inexistente}/exportacoes", null)).StatusCode);
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, senha = "Zalek@2026", manterConectado = false });
        login.EnsureSuccessStatusCode();
        var json = await login.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", json.GetProperty("accessToken").GetString());
        foreach (var post in new[] { false, true })
        {
            var r = post ? await client.PostAsync($"/api/orcamentos/{inexistente}/exportacoes", null)
                : await client.GetAsync($"/api/orcamentos/{inexistente}/exportar-pdf?inline=true");
            Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
            var erro = await r.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
            Assert.Equal(404, erro.GetProperty("status").GetInt32());
            Assert.True(erro.TryGetProperty("code", out _));
        }
        Guid id, clienteId;
        int antes, versao;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ZalekDbContext>();
            var o = await db.Orcamentos.SingleAsync(o => o.Numero == 123);
            id = o.Id; clienteId = o.ClienteId; versao = o.Versao;
            antes = await db.HistoricoEventos.CountAsync();
        }
        await ConferirPdf(await client.GetAsync($"/api/orcamentos/{id}/exportar-pdf"), false);
        using (var scope = factory.Services.CreateScope())
            Assert.Equal(antes, await scope.ServiceProvider.GetRequiredService<ZalekDbContext>().HistoricoEventos.CountAsync());

        foreach (var inline in new[] { false, true })
        {
            var resposta = await client.GetAsync($"/api/orcamentos/{id}/exportar-pdf?inline={inline}");
            await ConferirPdf(resposta, inline);
        }
        using (var scope = factory.Services.CreateScope())
            Assert.Equal(antes, await scope.ServiceProvider.GetRequiredService<ZalekDbContext>().HistoricoEventos.CountAsync());
        var exportado = await client.PostAsync($"/api/orcamentos/{id}/exportacoes?inline=true", null);
        await ConferirPdf(exportado, true);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ZalekDbContext>();
            Assert.Equal(antes + 1, await db.HistoricoEventos.CountAsync());
            var evento = await db.HistoricoEventos.SingleAsync(h => h.Tipo == TipoEventoHistorico.OrcamentoExportadoPdf);
            Assert.Equal(clienteId, evento.ClienteId);
            Assert.Equal(id, evento.OrcamentoId);
            Assert.NotNull(evento.UsuarioId);
            Assert.Equal(factory.Relogio.AgoraUtc, evento.OcorridoEm);
            Assert.Equal(versao, (await db.Orcamentos.SingleAsync(o => o.Id == id)).Versao);
            var queries = scope.ServiceProvider.GetRequiredService<IClienteQueries>();
            var historico = await queries.ObterHistoricoAsync(clienteId, new(null, null, null, null, null, null), default);
            Assert.Contains(historico, e => e.Tipo == TipoEventoHistorico.OrcamentoExportadoPdf);
        }
        await client.GetAsync($"/api/orcamentos/{id}/exportar-pdf?inline=true");
        using (var scope = factory.Services.CreateScope())
            Assert.Equal(antes + 1, await scope.ServiceProvider.GetRequiredService<ZalekDbContext>().HistoricoEventos.CountAsync());
    }

    private static async Task ConferirPdf(HttpResponseMessage resposta, bool inline)
    {
        resposta.EnsureSuccessStatusCode();
        Assert.Equal("application/pdf", resposta.Content.Headers.ContentType?.MediaType);
        Assert.Equal(inline ? "inline" : "attachment", resposta.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Contains("Orcamento-000123-", resposta.Content.Headers.ContentDisposition?.FileName);
        Assert.True(resposta.Headers.CacheControl?.NoStore);
        var bytes = await resposta.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }
}

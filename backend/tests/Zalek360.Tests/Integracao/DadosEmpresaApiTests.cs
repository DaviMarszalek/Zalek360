using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zalek360.Application.Common;
using Zalek360.Application.Dtos;
using Zalek360.Application.Interfaces;
using Zalek360.Application.Services;
using Zalek360.Domain.Entities;
using Zalek360.Infrastructure.Documentos;
using Zalek360.Infrastructure.Persistence;
using Zalek360.Tests.Aplicacao;
using Zalek360.Tests.Suporte;

namespace Zalek360.Tests.Integracao;

/// <summary>Item 4 (M4): dados da empresa no banco, com Empresa__* como reserva, no PDF e na proposta.</summary>
public sealed class DadosEmpresaApiTests
{
    private const string Admin = "admin@zalekpersonalizados.com.br";
    private const string Gestor = "gestao@zalekpersonalizados.com.br";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private sealed class PdfCapturado : IGeradorDocumentoOrcamento
    {
        public OrcamentoDocumentoDto? Documento { get; private set; }
        public Task<byte[]> GerarAsync(OrcamentoDocumentoDto documento, CancellationToken ct)
        { Documento = documento; return new GeradorDocumentoOrcamento().GerarAsync(documento, ct); }
    }

    private static DadosEmpresaRequest Pedido(int? versao, string? fantasia = "Empresa do Banco", string? site = null, Guid? logo = null) =>
        new(fantasia, "Empresa do Banco Ltda", "38.221.907/0001-53", "254.123", "89201-000", "Rua das Flores", "10", "Sala 2", "Centro",
            "Joinville", "sc", "(47) 3000-1122", null, "Vendas@Empresa.Example", site, logo, versao);

    private static async Task<T> Ler<T>(HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, $"HTTP {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<T>(Json))!;
    }

    [Fact]
    public async Task Gestor_le_dados_publicos_mas_nao_acessa_a_configuracao()
    {
        await using var f = new ApiPdfFactory(); await f.PrepararSeedAsync();
        using var gestor = await PropostaApiTests.Login(f, Gestor);
        using var admin = await PropostaApiTests.Login(f, Admin);
        Assert.Equal(HttpStatusCode.Forbidden, (await gestor.GetAsync("/api/configuracoes/empresa")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await gestor.PutAsJsonAsync("/api/configuracoes/empresa", Pedido(1))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await gestor.GetAsync("/api/empresa")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/empresa")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/configuracoes/empresa")).StatusCode);
    }

    [Fact]
    public async Task Administrador_salva_com_validacao_e_versao_e_pdf_e_proposta_usam_o_banco()
    {
        var pdf = new PdfCapturado();
        await using var f = new ApiPdfFactory(pdf); await f.PrepararSeedAsync();
        using var admin = await PropostaApiTests.Login(f, Admin);

        // Seed de demonstração: valores neutros, sem CNPJ.
        var inicial = await Ler<DadosEmpresaDto>(await admin.GetAsync("/api/configuracoes/empresa"));
        Assert.Equal("Sua Empresa", inicial.NomeFantasia); Assert.Equal("Sua Empresa Ltda", inicial.RazaoSocial);
        Assert.Null(inicial.Cnpj); Assert.True(inicial.Configurado); Assert.Equal(1, inicial.Versao);

        var invalido = await admin.PutAsJsonAsync("/api/configuracoes/empresa",
            Pedido(inicial.Versao) with { Cnpj = "11.111.111/1111-11", Email = "sem-arroba", Uf = "XX", Cep = "123", Telefone = "12" });
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);
        var corpo = await invalido.Content.ReadAsStringAsync();
        foreach (var campo in new[] { "cnpj", "email", "uf", "cep", "telefone" }) Assert.Contains($"\"{campo}\"", corpo);

        var salvo = await Ler<DadosEmpresaDto>(await admin.PutAsJsonAsync("/api/configuracoes/empresa", Pedido(inicial.Versao)));
        Assert.Equal(2, salvo.Versao);
        Assert.Equal("38221907000153", salvo.Cnpj); Assert.Equal("89201000", salvo.Cep); Assert.Equal("SC", salvo.Uf);
        Assert.Equal("4730001122", salvo.Telefone); Assert.Equal("vendas@empresa.example", salvo.Email);
        Assert.Equal("Administrador Zalek", salvo.AtualizadoPor); Assert.NotNull(salvo.AtualizadoEm);
        Assert.Equal("Rua das Flores, 10 - Sala 2 - Centro - Joinville/SC - CEP 89201-000", salvo.Efetivo.Endereco);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync("/api/configuracoes/empresa", Pedido(inicial.Versao))).StatusCode);

        using var gestor = await PropostaApiTests.Login(f, Gestor);
        var publico = await Ler<EmpresaPublicaDto>(await gestor.GetAsync("/api/empresa"));
        Assert.Equal("Empresa do Banco", publico.NomeFantasia); Assert.True(publico.Configurado);
        Assert.Equal("38221907000153", publico.Cnpj);

        var o = await PropostaApiTests.Criar(f, gestor);
        Assert.Equal(HttpStatusCode.OK, (await gestor.PostAsync($"/api/orcamentos/{o.Id}/exportacoes", null)).StatusCode);
        Assert.Equal("Empresa do Banco", pdf.Documento!.Empresa);
        Assert.Contains("Empresa do Banco Ltda", pdf.Documento.Rodape);
        // A IE da empresa (só do banco) vai junto do CNPJ.
        Assert.Contains("CNPJ: 38.221.907/0001-53 · IE 254.123", pdf.Documento.Rodape);
        Assert.Contains("E-mail: vendas@empresa.example", pdf.Documento.ContatosEmpresa);
        Assert.Null(pdf.Documento.Logo);
        var proposta = await gestor.GetStringAsync($"/api/orcamentos/{o.Id}/proposta");
        Assert.Contains("Empresa do Banco", proposta);

        // Campo vazio no banco volta a usar Empresa__* (appsettings: NomeFantasia "Zalek Personalizados").
        var semNome = await Ler<DadosEmpresaDto>(await admin.PutAsJsonAsync("/api/configuracoes/empresa",
            Pedido(salvo.Versao, fantasia: "  ") with { RazaoSocial = null }));
        Assert.Null(semNome.NomeFantasia); Assert.False(semNome.Configurado);
        Assert.Equal("Zalek Personalizados", semNome.Efetivo.NomeFantasia);
        Assert.Equal("Zalek Personalizados", (await Ler<EmpresaPublicaDto>(await gestor.GetAsync("/api/empresa"))).NomeFantasia);
    }

    [Fact]
    public async Task Sem_linha_no_banco_usa_empresa_options_e_configurado_e_falso()
    {
        await using var f = new ApiPdfFactory(); await f.PrepararSeedAsync();
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ZalekDbContext>();
            db.DadosEmpresa.RemoveRange(db.DadosEmpresa); await db.SaveChangesAsync();
        }
        using var admin = await PropostaApiTests.Login(f, Admin);
        var config = await Ler<DadosEmpresaDto>(await admin.GetAsync("/api/configuracoes/empresa"));
        Assert.Equal(0, config.Versao); Assert.False(config.Configurado); Assert.Null(config.NomeFantasia);
        Assert.Equal("Zalek Personalizados", config.Efetivo.NomeFantasia);
        // Primeiro salvamento cria a linha única (versão informada 0).
        var criado = await Ler<DadosEmpresaDto>(await admin.PutAsJsonAsync("/api/configuracoes/empresa", Pedido(0)));
        Assert.Equal(1, criado.Versao); Assert.True(criado.Configurado);
        using var scope2 = f.Services.CreateScope();
        Assert.Equal(DadosEmpresa.IdUnico, (await scope2.ServiceProvider.GetRequiredService<ZalekDbContext>().DadosEmpresa.SingleAsync()).Id);
    }

    [Fact]
    public async Task Logo_usa_o_fluxo_de_anexos_vai_ao_pdf_e_nao_e_limpo_como_pendente()
    {
        var pdf = new PdfCapturado();
        await using var f = new ApiPdfFactory(pdf); await f.PrepararSeedAsync();
        using var admin = await PropostaApiTests.Login(f, Admin);
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=");
        using var form = new MultipartFormDataContent();
        var arquivo = new ByteArrayContent(png); arquivo.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(arquivo, "arquivo", "logo.png");
        var anexo = await Ler<AnexoDto>(await admin.PostAsync("/api/anexos", form));

        var atual = await Ler<DadosEmpresaDto>(await admin.GetAsync("/api/configuracoes/empresa"));
        var salvo = await Ler<DadosEmpresaDto>(await admin.PutAsJsonAsync("/api/configuracoes/empresa", Pedido(atual.Versao, logo: anexo.Id)));
        Assert.Equal(anexo.Id, salvo.LogoAnexoId); Assert.Equal("logo.png", salvo.Logo!.Nome);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync("/api/configuracoes/empresa",
            Pedido(salvo.Versao, logo: Guid.NewGuid()))).StatusCode);

        using var gestor = await PropostaApiTests.Login(f, Gestor);
        Assert.Equal(HttpStatusCode.OK, (await gestor.GetAsync($"/api/anexos/{anexo.Id}/download")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/api/anexos/{anexo.Id}")).StatusCode);

        using (var scope = f.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AnexoService>().LimparPendentesAsync(TimeSpan.Zero, CancellationToken.None);
            Assert.True(await scope.ServiceProvider.GetRequiredService<ZalekDbContext>().ArquivosAnexos.AnyAsync(x => x.Id == anexo.Id));
        }
        var o = await PropostaApiTests.Criar(f, gestor);
        Assert.Equal(HttpStatusCode.OK, (await gestor.PostAsync($"/api/orcamentos/{o.Id}/exportacoes", null)).StatusCode);
        Assert.Equal(png, pdf.Documento!.Logo);
    }

    [Fact]
    public async Task Pdf_nao_quebra_com_todos_os_dados_da_empresa_vazios_e_logo_invalido()
    {
        var relogio = new RelogioFixo();
        var documento = OrcamentoDocumentoService.Montar(OrcamentoDocumentoTests.Orcamento(), OrcamentoDocumentoTests.Cliente(),
            new EmpresaOptions { NomeFantasia = "" }, relogio, relogio.AgoraUtc) with { Logo = [1, 2, 3] };
        Assert.Empty(documento.ContatosEmpresa); Assert.Empty(documento.Rodape);
        var bytes = await new GeradorDocumentoOrcamento().GerarAsync(documento, CancellationToken.None);
        Assert.Equal("%PDF"u8.ToArray(), bytes[..4]);
    }
}

using Zalek360.Domain.Common;
using Zalek360.Domain.Entities;
using Zalek360.Domain.Enums;
using Zalek360.Tests.Suporte;

namespace Zalek360.Tests.Dominio;

/// <summary>Item 1 (M5): endereços e contatos do cliente, com o principal espelhado nas colunas planas.</summary>
public class ClienteEnderecosContatosTests
{
    private static DadosEnderecoCliente Endereco(string cidade, bool principal = false, Guid? id = null, string? cep = "89201000") =>
        new(id, null, null, cep, $"Rua de {cidade}", "10", null, "Centro", cidade, "SC", principal);

    private static DadosContatoCliente Contato(string nome, bool principal = false, Guid? id = null, string? email = null, string? whatsapp = "47999887766") =>
        new(id, nome, "Compras", null, whatsapp, email, principal);

    [Fact]
    public void Campos_planos_montam_endereco_e_contato_principais()
    {
        var c = Cliente.Criar(Dados.ClientePj(), Dados.Agora, Dados.UsuarioId);
        var e = Assert.Single(c.Enderecos); var ct = Assert.Single(c.Contatos);
        Assert.True(e.Principal); Assert.Equal(TipoEnderecoCliente.Principal, e.Tipo); Assert.Equal(0, e.Ordem);
        Assert.Equal(("89201000", "Rua das Palmeiras", "120", "Centro", "Joinville", "SC"), (e.Cep, e.Logradouro, e.Numero, e.Bairro, e.Cidade, e.Uf));
        Assert.Equal(("Rafael Costa", "Gerente", "4730001122", "47999887766", "contato@academiamovimento.com.br"),
            (ct.Nome, ct.Cargo, ct.Telefone, ct.WhatsApp, ct.Email));
        Assert.Equal(("Rafael Costa", "Joinville"), (c.ContatoNome, c.EnderecoCidade));
    }

    [Fact]
    public void Pessoa_fisica_so_com_cidade_e_cliente_sem_endereco()
    {
        var pf = Cliente.Criar(Dados.ClientePf(), Dados.Agora, Dados.UsuarioId);
        Assert.Equal(("Joinville", "SC", null), (Assert.Single(pf.Enderecos).Cidade, pf.Enderecos.Single().Uf, pf.Enderecos.Single().Logradouro));
        Assert.Null(Assert.Single(pf.Contatos).Nome);
        Assert.Null(pf.ContatoNome);

        var semEndereco = Cliente.Criar(Dados.ClientePf() with { Cidade = null, Uf = null }, Dados.Agora, Dados.UsuarioId);
        Assert.Empty(semEndereco.Enderecos);
        Assert.Null(semEndereco.EnderecoCidade);
    }

    [Fact]
    public void Listas_definem_o_principal_e_o_espelho_ignorando_campos_planos()
    {
        var dados = Dados.ClientePj() with
        {
            Enderecos = [Endereco("Itajaí"), Endereco("Blumenau", principal: true) with { Tipo = TipoEnderecoCliente.Entrega, Apelido = "Fábrica" }],
            Contatos = [Contato("Ana", email: "ANA@EXEMPLO.COM"), Contato("Bruno", principal: true, whatsapp: "(47) 98888-7777")]
        };
        var c = Cliente.Criar(dados, Dados.Agora, Dados.UsuarioId);
        Assert.Equal(new[] { 0, 1 }, c.Enderecos.Select(e => e.Ordem));
        Assert.Equal("Blumenau", c.EnderecoPrincipal!.Cidade);
        Assert.Equal(("Blumenau", "Fábrica", TipoEnderecoCliente.Entrega), (c.EnderecoCidade, c.EnderecoPrincipal.Apelido, c.EnderecoPrincipal.Tipo));
        Assert.Equal(TipoEnderecoCliente.Outro, c.Enderecos.First().Tipo);
        Assert.Equal(("Bruno", "47988887777", null), (c.ContatoNome, c.WhatsApp, c.Telefone));
        Assert.Equal("ana@exemplo.com", c.Contatos.First().Email);
    }

    [Fact]
    public void Sem_principal_marcado_o_primeiro_vira_principal()
    {
        var c = Cliente.Criar(Dados.ClientePj() with { Enderecos = [Endereco("Itajaí"), Endereco("Blumenau")], Contatos = [Contato("Ana"), Contato("Bruno")] },
            Dados.Agora, Dados.UsuarioId);
        Assert.Equal("Itajaí", c.EnderecoPrincipal!.Cidade);
        Assert.Equal("Ana", c.ContatoPrincipal!.Nome);
        Assert.Single(c.Enderecos, e => e.Principal); Assert.Single(c.Contatos, x => x.Principal);
    }

    [Fact]
    public void Validacao_por_item_com_chaves_das_listas()
    {
        var erros = Cliente.Validar(Dados.ClientePj() with
        {
            Enderecos = [Endereco("Itajaí", principal: true), Endereco("Blumenau", principal: true, cep: "123") with { Uf = "XX" },
                new(null, null, null, null, null, null, null, null, null, null, false)],
            Contatos = [Contato("Ana", email: "sem-arroba", whatsapp: null), Contato(new string('x', 101), whatsapp: "12")]
        });
        Assert.Contains("enderecos", erros.Keys);
        Assert.Contains("enderecos[1].cep", erros.Keys);
        Assert.Contains("enderecos[1].uf", erros.Keys);
        Assert.Contains("enderecos[2]", erros.Keys);
        Assert.Contains("contatos[0].email", erros.Keys);
        Assert.Contains("contatos[1].nome", erros.Keys);
        Assert.Contains("contatos[1].whatsApp", erros.Keys);

        var semMeio = Cliente.Validar(Dados.ClientePj() with { Contatos = [new(null, "Ana", "Compras", null, null, null, true)] });
        Assert.Contains("contatos", semMeio.Keys);
        // Campos planos continuam com as chaves de sempre.
        var planos = Cliente.Validar(Dados.ClientePj() with { Telefone = null, WhatsApp = null, Email = null, Cep = "1" });
        Assert.Contains("contato", planos.Keys); Assert.Contains("cep", planos.Keys);
    }

    [Fact]
    public void Remover_o_principal_promove_o_proximo_e_ids_desconhecidos_sao_recusados()
    {
        var c = Cliente.Criar(Dados.ClientePj() with { Enderecos = [Endereco("Itajaí", true), Endereco("Blumenau"), Endereco("Gaspar")] },
            Dados.Agora, Dados.UsuarioId);
        var ids = c.Enderecos.OrderBy(e => e.Ordem).Select(e => e.Id).ToArray();
        c.Atualizar(Dados.ClientePj() with { Enderecos = [Endereco("Blumenau", id: ids[1]), Endereco("Gaspar", id: ids[2])] }, Dados.Agora, Dados.UsuarioId);
        Assert.Equal(2, c.Enderecos.Count);
        Assert.Equal(ids[1], c.EnderecoPrincipal!.Id);
        Assert.Equal("Blumenau", c.EnderecoCidade);
        var historico = c.ExtrairHistoricoPendente().Last();
        Assert.Contains("endereços", historico.Descricao);

        var ex = Assert.Throws<DomainException>(() => c.Atualizar(Dados.ClientePj() with { Enderecos = [Endereco("X", id: Guid.NewGuid())] },
            Dados.Agora, Dados.UsuarioId));
        Assert.True(ex.Erros.ContainsKey("enderecos[0].id"));
    }

    [Fact]
    public void Campos_planos_na_edicao_alteram_so_o_principal_e_mantem_os_demais()
    {
        var c = Cliente.Criar(Dados.ClientePj() with
        {
            Enderecos = [Endereco("Itajaí", true), Endereco("Blumenau")],
            Contatos = [Contato("Ana", true), Contato("Bruno")]
        }, Dados.Agora, Dados.UsuarioId);
        var principal = c.EnderecoPrincipal!.Id;
        c.Atualizar(Dados.ClientePj() with { Cidade = "Joinville", ContatoNome = "Carla" }, Dados.Agora, Dados.UsuarioId);
        Assert.Equal(2, c.Enderecos.Count); Assert.Equal(2, c.Contatos.Count);
        Assert.Equal(principal, c.EnderecoPrincipal!.Id);
        Assert.Equal("Joinville", c.EnderecoPrincipal.Cidade);
        Assert.Equal("Carla", c.ContatoPrincipal!.Nome);
        Assert.Contains(c.Enderecos, e => e.Cidade == "Blumenau" && !e.Principal);
        Assert.Contains(c.Contatos, x => x.Nome == "Bruno" && !x.Principal);
    }

    [Fact]
    public void Busca_inclui_digitos_da_ie_todos_os_enderecos_e_contatos_mantendo_o_formato_anterior_como_prefixo()
    {
        var plano = Cliente.Criar(Dados.ClientePj() with { InscricaoEstadual = "254.123.ABC" }, Dados.Agora, Dados.UsuarioId);
        Assert.StartsWith(
            "academia movimento ltda. academia movimento rafael costa contato@academiamovimento.com.br 38221907000153 " +
            "4730001122 47999887766 254.123.abc joinville 254123 ", plano.BuscaNormalizada);

        var c = Cliente.Criar(Dados.ClientePj() with
        {
            Enderecos = [Endereco("Itajaí", true), Endereco("São José") with { Bairro = "Kobrasol" }],
            Contatos = [Contato("Ana", true, email: "ana@x.com"), Contato("Bruno Ñ", whatsapp: "47911112222")]
        }, Dados.Agora, Dados.UsuarioId);
        Assert.EndsWith("rua de itajai centro itajai rua de sao jose kobrasol sao jose ana ana@x.com 47999887766 bruno n 47911112222",
            c.BuscaNormalizada);
    }
}

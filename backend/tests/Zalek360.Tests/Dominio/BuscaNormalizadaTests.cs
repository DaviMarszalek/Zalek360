using Zalek360.Domain.Common;
using Zalek360.Domain.Entities;
using Zalek360.Domain.Enums;
using Zalek360.Tests.Suporte;

namespace Zalek360.Tests.Dominio;

/// <summary>Colunas de pesquisa preenchidas pelo domínio ao criar e ao alterar (item 6, M1).</summary>
public class BuscaNormalizadaTests
{
    [Fact]
    public void Juntar_normaliza_cada_termo_e_omite_vazios()
    {
        Assert.Equal("camisa polo piquet", TextoBusca.Juntar("  CAMISA Polo ", null, "", "   ", "Piquet"));
        Assert.Equal(string.Empty, TextoBusca.Juntar(null, " "));
    }

    [Fact]
    public void Produto_preenche_busca_com_nome_e_descricao_ao_criar_e_ao_alterar()
    {
        var produto = Produto.Criar("  Caneca TÉRMICA ", "Caneca", " Porcelana Ç ", referencia: "PRD-0001");
        Assert.Equal("caneca termica porcelana c prd-0001", produto.BuscaNormalizada);

        produto.Atualizar("Boné Trucker", "Boné", null, 10m, 5m);
        Assert.Equal("bone trucker prd-0001", produto.BuscaNormalizada);

        produto.Atualizar("Boné Trucker", "Boné", "Aba CURVA", 10m, 5m, " bn-7 ");
        Assert.Equal("bone trucker aba curva bn-7", produto.BuscaNormalizada);
    }

    [Fact]
    public void Materia_prima_preenche_busca_com_nome_ao_criar_e_ao_alterar()
    {
        var materia = MateriaPrima.Criar(" Tinta AÇAÍ ", "un", 10, 1, "MP-0003");
        Assert.Equal("tinta acai mp-0003", materia.BuscaNormalizada);

        materia.Atualizar("Linha Ñandu", "un", 10, 1);
        Assert.Equal("linha nandu mp-0003", materia.BuscaNormalizada);
    }

    [Fact]
    public void Item_de_orcamento_guarda_nome_do_produto_normalizado_ao_criar_e_ao_alterar()
    {
        var produtoId = Guid.NewGuid();
        var item = Dados.Item(produtoId) with { ProdutoNome = "  CAMISETA Algodão " };
        var orcamento = Dados.Orcamento(null, item);
        var criado = Assert.Single(orcamento.Itens);
        Assert.Equal("camiseta algodao", criado.ProdutoNomeNormalizado);

        orcamento.Atualizar(Dados.UsuarioId, Dados.Comercial(),
            new[] { item with { Id = criado.Id, ProdutoNome = "Copo Térmico" } }, Dados.Agora.AddHours(1), Dados.UsuarioId);
        Assert.Equal("copo termico", Assert.Single(orcamento.Itens).ProdutoNomeNormalizado);
    }

    [Fact]
    public void Cliente_inclui_inscricao_estadual_e_cidade_depois_dos_termos_anteriores()
    {
        var dados = Dados.ClientePj() with { NomeFantasia = "AÇAÍ Movimento", InscricaoEstadual = "254.123.ABC", Cidade = "São JOSÉ" };
        var cliente = Cliente.Criar(dados, Dados.Agora, Dados.UsuarioId);

        // Depois da M5 seguem os dígitos da IE, os endereços e os contatos (o formato da M1 continua prefixo).
        Assert.StartsWith(
            "academia movimento ltda. acai movimento rafael costa contato@academiamovimento.com.br 38221907000153 " +
            "4730001122 47999887766 254.123.abc sao jose 254123 rua das palmeiras",
            cliente.BuscaNormalizada);

        cliente.Atualizar(dados with { InscricaoEstadual = null, Cidade = "Joinville" }, Dados.Agora, Dados.UsuarioId);
        Assert.Contains(" 47999887766 joinville rua das palmeiras centro joinville ", cliente.BuscaNormalizada);
    }

    [Fact]
    public void Cliente_pf_sem_inscricao_estadual_nem_cidade_mantem_o_formato_anterior()
    {
        var cliente = Cliente.Criar(Dados.ClientePf() with { Cidade = null, Uf = null }, Dados.Agora, Dados.UsuarioId);
        Assert.Equal(TipoPessoa.PessoaFisica, cliente.TipoPessoa);
        Assert.Equal($"joao martins joao.martins@gmail.com {Dados.CpfJoao} 47996547781 joao.martins@gmail.com 47996547781", cliente.BuscaNormalizada);
    }
}

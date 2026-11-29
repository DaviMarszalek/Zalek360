using Zalek360.Domain.Common;

namespace Zalek360.Domain.Entities;

/// <summary>Catálogo base de produtos personalizáveis (camiseta, caneca, copo térmico, squeeze, ecobag, boné...).</summary>
public class Produto : Entidade
{
    public string Nome { get; private set; } = string.Empty;
    public string Categoria { get; private set; } = string.Empty;
    public string? DescricaoBase { get; private set; }
    public bool Ativo { get; private set; }
    public decimal? PrecoVenda { get; private set; }
    public decimal? Custo { get; private set; }
    public int Versao { get; private set; } = 1;
    /// <summary>Código único (PRD-0001 gerado pelo serviço, ou editado: maiúsculas, [A-Z0-9-], 1–20).</summary>
    public string Referencia { get; private set; } = string.Empty;
    /// <summary>Termos normalizados (TextoBusca) separados por espaço: nome, descrição base e referência. Recalculado ao criar/alterar.</summary>
    public string BuscaNormalizada { get; private set; } = string.Empty;

    /// <summary>Referência nula ou vazia mantém a atual (clientes antigos não enviam o campo).</summary>
    public void Atualizar(string nome, string categoria, string? descricao, decimal? precoVenda, decimal? custo, string? referencia = null)
    {
        Nome = nome.Trim(); Categoria = categoria.Trim(); DescricaoBase = TextoOpcional.Limpar(descricao);
        PrecoVenda = precoVenda; Custo = custo; Versao++;
        if (Referencias.Normalizar(referencia) is not null) Referencia = Referencias.Exigir(Referencias.PrefixoProduto, referencia, Id);
        AtualizarBusca();
    }

    public void DefinirAtivo(bool ativo) { Ativo = ativo; Versao++; }

    private Produto() { }

    /// <summary>Sem referência, usa uma provisória derivada do id (o serviço sempre informa a gerada pela sequência).</summary>
    public static Produto Criar(string nome, string categoria, string? descricaoBase, Guid? id = null, string? referencia = null)
    {
        var produto = new Produto
        {
            Id = id ?? Guid.NewGuid(),
            Nome = nome.Trim(),
            Categoria = categoria.Trim(),
            DescricaoBase = TextoOpcional.Limpar(descricaoBase),
            Ativo = true
        };
        produto.Referencia = Referencias.Exigir(Referencias.PrefixoProduto, referencia, produto.Id);
        produto.AtualizarBusca();
        return produto;
    }

    /// <summary>
    /// Mesma composição do backfill SQL das migrations BuscaNormalizadaProdutosMateriasItens e ReferenciasProdutosMateriasPrimas
    /// (paridade testada). A referência vem por último para o valor anterior continuar sendo prefixo.
    /// </summary>
    private void AtualizarBusca() => BuscaNormalizada = TextoBusca.Juntar(Nome, DescricaoBase, Referencia);
}

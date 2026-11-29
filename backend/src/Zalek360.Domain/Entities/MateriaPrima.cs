using Zalek360.Domain.Common;

namespace Zalek360.Domain.Entities;

public sealed class MateriaPrima : Entidade
{
    public string Nome { get; private set; } = string.Empty;
    public string Unidade { get; private set; } = string.Empty;
    public decimal QuantidadeDisponivel { get; private set; }
    /// <summary>Saldo fisico comprometido por reservas ativas. QuantidadeDisponivel continua sendo o fisico legado.</summary>
    public decimal SaldoReservado { get; private set; }
    public decimal SaldoDisponivel => QuantidadeDisponivel - SaldoReservado;
    public decimal EstoqueMinimo { get; private set; }
    public bool Ativo { get; private set; } = true;
    public int Versao { get; private set; }
    /// <summary>Categoria (texto no momento do uso, até 50) e a opção gerenciável correspondente, quando houver.</summary>
    public string? Categoria { get; private set; }
    public Guid? CategoriaOpcaoId { get; private set; }
    /// <summary>Código único (MP-0001 gerado pelo serviço, ou editado: maiúsculas, [A-Z0-9-], 1–20).</summary>
    public string Referencia { get; private set; } = string.Empty;
    /// <summary>Nome e referência normalizados (TextoBusca). Recalculado ao criar/alterar.</summary>
    public string BuscaNormalizada { get; private set; } = string.Empty;

    private MateriaPrima() { }
    /// <summary>Sem referência, usa uma provisória derivada do id (o serviço sempre informa a gerada pela sequência).</summary>
    public static MateriaPrima Criar(string nome, string unidade, decimal quantidade, decimal minimo, string? referencia = null)
    {
        var materia = new MateriaPrima { Nome = nome.Trim(), Unidade = "un", QuantidadeDisponivel = quantidade, EstoqueMinimo = minimo };
        materia.Referencia = Referencias.Exigir(Referencias.PrefixoMateriaPrima, referencia, materia.Id);
        materia.AtualizarBusca();
        return materia;
    }
    /// <summary>Referência nula ou vazia mantém a atual (clientes antigos não enviam o campo).</summary>
    public void Atualizar(string nome, string unidade, decimal quantidade, decimal minimo, string? referencia = null)
    {
        GarantirSaldo(quantidade);
        Nome = nome.Trim(); Unidade = "un"; QuantidadeDisponivel = quantidade; EstoqueMinimo = minimo; Versao++;
        if (Referencias.Normalizar(referencia) is not null) Referencia = Referencias.Exigir(Referencias.PrefixoMateriaPrima, referencia, Id);
        AtualizarBusca();
    }
    /// <summary>
    /// Mesma composição do backfill SQL das migrations BuscaNormalizadaProdutosMateriasItens e ReferenciasProdutosMateriasPrimas
    /// (paridade testada). A referência vem por último para o valor anterior continuar sendo prefixo.
    /// </summary>
    private void AtualizarBusca() => BuscaNormalizada = TextoBusca.Juntar(Nome, Referencia);
    /// <summary>Categoria resolvida pelo serviço (nome da opção ativa ou texto livre associado por chave).</summary>
    public void DefinirCategoria(string? categoria, Guid? opcaoId)
    {
        var texto = TextoOpcional.Limpar(categoria);
        if (texto?.Length > 50)
            throw new DomainException(CodigosErro.Validacao, "Categoria muito longa.", CategoriaErro.Validacao,
                new Dictionary<string, string[]> { ["categoria"] = new[] { "Use no máximo 50 caracteres." } });
        if (texto == Categoria && opcaoId == CategoriaOpcaoId) return;
        Categoria = texto;
        CategoriaOpcaoId = texto is null ? null : opcaoId;
        Versao++;
    }
    public void AlterarQuantidade(decimal variacao)
    {
        GarantirSaldo(QuantidadeDisponivel + variacao);
        QuantidadeDisponivel += variacao;
        Versao++;
    }
    public void AlterarReserva(decimal variacao)
    {
        if (SaldoReservado + variacao < 0 || SaldoReservado + variacao > QuantidadeDisponivel)
            throw new DomainException(CodigosErro.RegistroRelacionado, "A reserva deve respeitar o saldo disponível.", CategoriaErro.Conflito);
        SaldoReservado += variacao;
        if (variacao != 0) Versao++;
    }
    public void ConsumirReserva(decimal quantidade)
    {
        if (quantidade < 0 || quantidade > SaldoReservado)
            throw new DomainException(CodigosErro.RegistroRelacionado, "A baixa deve usar somente a reserva do pedido.", CategoriaErro.Conflito);
        SaldoReservado -= quantidade;
        QuantidadeDisponivel -= quantidade;
        Versao++;
    }
    private void GarantirSaldo(decimal fisico)
    {
        if (fisico < SaldoReservado || fisico < 0)
            throw new DomainException(CodigosErro.RegistroRelacionado, "O saldo físico não pode ser menor que o saldo reservado.", CategoriaErro.Conflito);
    }
    public void DefinirAtivo(bool ativo)
    {
        if (!ativo && SaldoReservado > 0)
            throw new DomainException(CodigosErro.RegistroRelacionado, "Libere as reservas antes de desativar o material.", CategoriaErro.Conflito);
        Ativo = ativo;
        Versao++;
    }
}

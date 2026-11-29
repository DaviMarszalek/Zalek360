using Zalek360.Domain.Enums;

namespace Zalek360.Application.Dtos;

public sealed record ItemOrcamentoRequest(
    Guid? Id,
    Guid? ProdutoId,
    string? Descricao,
    int? Quantidade,
    decimal? ValorUnitario,
    decimal? ValorPersonalizacaoUnitario,
    string? TipoPersonalizacao,
    string? CorPeca,
    string? CoresArte,
    string? Medidas,
    string? LocalAplicacao,
    string? ReferenciaArte,
    string? ObservacoesTecnicas,
    IReadOnlyList<Guid>? AnexoIds,
    /// <summary>Item 9. Com id: o texto passa a ser o nome da opção ativa do tipo (senão 400). Sem id: o texto é aceito e associado à opção ativa de mesma chave, se existir.</summary>
    Guid? CorPecaOpcaoId = null,
    Guid? CorArteOpcaoId = null,
    Guid? LocalAplicacaoOpcaoId = null);

/// <summary>Os totais NÃO fazem parte do contrato de entrada: o backend sempre recalcula (evita overposting).</summary>
public sealed record OrcamentoRequest(
    Guid? ClienteId,
    Guid? ResponsavelId,
    DateOnly? Validade,
    int? PrazoEstimadoDiasUteis,
    string? CondicaoPagamento,
    string? ObservacoesComerciais,
    decimal? Desconto,
    IReadOnlyList<ItemOrcamentoRequest>? Itens,
    int? Versao,
    /// <summary>Endereço/contato do cliente (devem pertencer a ele → senão 400); null = principal.</summary>
    Guid? EnderecoEntregaId = null,
    Guid? ContatoClienteId = null);

public sealed record CalculoItemRequest(int? Quantidade, decimal? ValorUnitario, decimal? ValorPersonalizacaoUnitario);

public sealed record CalculoRequest(IReadOnlyList<CalculoItemRequest>? Itens, decimal? Desconto);

public sealed record CalculoItemDto(decimal SubtotalProduto, decimal TotalPersonalizacao, decimal ValorTotal);

public sealed record CalculoDto(
    IReadOnlyList<CalculoItemDto> Itens, int QuantidadeItens, int TotalUnidades, decimal SubtotalProdutos,
    decimal ValorPersonalizacao, decimal Desconto, decimal ValorTotal, bool DescontoExcedeValor);

public sealed record OrcamentoFiltro(
    string? Busca, SituacaoOrcamento? Situacao, Guid? ResponsavelId, Guid? ClienteId,
    DateOnly? De, DateOnly? Ate, int? Pagina, int? TamanhoPagina);

public sealed record OrcamentoListaItemDto(
    Guid Id, int Numero, Guid ClienteId, string Cliente, DateOnly Data, DateOnly Validade, int QuantidadeItens,
    decimal ValorTotal, Guid ResponsavelId, string Responsavel, SituacaoOrcamento Situacao);

public sealed record DecisaoDto(
    ResultadoDecisao Resultado, MeioContato? MeioContato, DateTime DataHora, string? Motivo, string? Observacao,
    string RegistradoPor, bool Automatica);

public sealed record PedidoVinculadoDto(Guid Id, int Numero, SituacaoPedido Situacao, DateTime CriadoEm, DateOnly PrazoEntrega);

public sealed record OrcamentoDetalheDto(
    Guid Id,
    int Numero,
    SituacaoOrcamento Situacao,
    ClienteCardDto Cliente,
    DateOnly DataOrcamento,
    DateTime CriadoEm,
    DateOnly Validade,
    int PrazoEstimadoDiasUteis,
    DateOnly PrevisaoEntrega,
    string? CondicaoPagamento,
    string? ObservacoesComerciais,
    Guid ResponsavelId,
    string Responsavel,
    IReadOnlyList<ItemDetalheDto> Itens,
    ResumoFinanceiroDto Resumo,
    DecisaoDto? Decisao,
    PedidoVinculadoDto? Pedido,
    DateTime? AguardandoRetornoDesde,
    DateTime? DataUltimaEdicao,
    bool PodeSerEditado,
    int Versao,
    /// <summary>Selecionados no orçamento ou, sem seleção, os principais do cliente (null se o cliente não tiver).</summary>
    EnderecoClienteDto? EnderecoEntrega = null,
    ContatoClienteDto? ContatoCliente = null,
    Guid? EnderecoEntregaId = null,
    Guid? ContatoClienteId = null);

public sealed record AguardandoRetornoRequest(MeioContato? MeioApresentacao, int? Versao);

public sealed record ContatoRequest(MeioContato? Tipo, DateTimeOffset? DataHora, string? Observacao);

public sealed record ContatoDto(Guid Id, MeioContato Tipo, DateTime DataHora, string Observacao, string RegistradoPor, DateTime CriadoEm);

public sealed record DecisaoRequest(
    ResultadoDecisao? Resultado, MeioContato? MeioContato, DateTimeOffset? DataHora, string? Motivo, string? Observacao, int? Versao);

public sealed record DecisaoResultadoDto(OrcamentoDetalheDto Orcamento, PedidoVinculadoDto? PedidoGerado, MateriaisPedidoDto? Materiais = null);

/// <summary>Opções exibidas no formulário de orçamento (nada fica fixo no frontend).</summary>
public sealed record OpcoesOrcamentoDto(
    IReadOnlyList<string> ExtensoesPermitidas, long TamanhoMaximoBytes,
    IReadOnlyList<string> TiposPersonalizacao, IReadOnlyList<string> CondicoesPagamento);

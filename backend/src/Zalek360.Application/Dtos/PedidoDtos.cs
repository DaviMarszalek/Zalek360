using Zalek360.Domain.Enums;

namespace Zalek360.Application.Dtos;

public enum DataReferenciaPedido { Criacao, Entrega }

public sealed record PedidoFiltro(
    string? Busca, SituacaoPedido? Situacao, Guid? ResponsavelId, DateOnly? De, DateOnly? Ate, int? Pagina, int? TamanhoPagina, Guid? ClienteId = null, DataReferenciaPedido DataReferencia = DataReferenciaPedido.Criacao,
    bool? ComPendencia = null);

public sealed record PedidoListaItemDto(
    Guid Id, int Numero, Guid OrcamentoId, int OrcamentoNumero, Guid ClienteId, string Cliente, DateOnly Data,
    decimal ValorTotal, DateOnly PrazoEntrega, Guid ResponsavelId, string Responsavel, SituacaoPedido Situacao, DateTime CriadoEm,
    AlertasPedidoDto Alertas);

/// <summary>
/// Alertas da lista de pedidos, só para pedidos ainda não entregues nem cancelados (fechados vêm sem alertas).
/// <see cref="MateriaisEmFalta"/> traz textos prontos, como "Camiseta branca (faltam 3 un)".
/// </summary>
public sealed record AlertasPedidoDto(bool SemFichaTecnica, bool FaltaMaterial, IReadOnlyList<string> MateriaisEmFalta, bool PrazoVencido)
{
    public static readonly AlertasPedidoDto Nenhum = new(false, false, Array.Empty<string>(), false);
}

public sealed record OrigemPedidoDto(
    Guid OrcamentoId, int OrcamentoNumero, DateOnly ValidadeOrcamento, DateTime? AprovadoEm, MeioContato? MeioContato, string? DecisaoRegistradaPor);

public sealed record PedidoDetalheDto(
    Guid Id,
    int Numero,
    SituacaoPedido Situacao,
    ClienteCardDto Cliente,
    OrigemPedidoDto Origem,
    DateOnly DataPedido,
    DateTime CriadoEm,
    DateOnly PrazoEntrega,
    int PrazoEstimadoDiasUteis,
    string? CondicaoPagamento,
    string? ObservacoesComerciais,
    string? ObservacaoDecisao,
    Guid ResponsavelId,
    string Responsavel,
    IReadOnlyList<ItemDetalheDto> Itens,
    ResumoFinanceiroDto Resumo,
    SituacaoPedido? ProximaSituacao,
    bool PodeCancelar,
    DateTime? EntregueEm,
    DateTime? CanceladoEm,
    string? MotivoCancelamento,
    int Versao,
    string? NumeroNotaFiscal = null,
    DateOnly? DataEmissaoNotaFiscal = null);

/// <summary>NumeroNotaFiscal/DataEmissaoNotaFiscal: opcionais, aceitos só na transição para NotaFiscalEmitida (em outra transição → 400).</summary>
public sealed record AtualizarSituacaoPedidoRequest(SituacaoPedido? NovaSituacao, string? Observacao, int? Versao,
    string? NumeroNotaFiscal = null, DateOnly? DataEmissaoNotaFiscal = null);

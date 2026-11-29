using Zalek360.Domain.Entities;

namespace Zalek360.Application.Dtos;

public sealed record MateriaPrimaDto(Guid Id, string Nome, string Unidade, decimal QuantidadeDisponivel, decimal EstoqueMinimo,
    decimal QuantidadeAReceber, decimal QuantidadeReservada, bool Ativo, decimal SaldoDisponivel,
    decimal QuantidadePendente, bool NoMinimo, decimal FaltaComprar, bool AbaixoDoMinimo = false, decimal QuantidadeSugerida = 0,
    string? Referencia = null, string? Categoria = null, Guid? CategoriaOpcaoId = null);
/// <summary>
/// Referencia: na criação, vazia = gerar (MP-0001); na edição, vazia = manter a atual. Categoria/CategoriaOpcaoId (item 9): com id,
/// a categoria é o nome da opção ativa (senão 400); só texto, associado à opção ativa de mesma chave; ambos nulos na edição = manter.
/// </summary>
public sealed record MateriaPrimaRequest(string? Nome, string? Unidade, decimal QuantidadeDisponivel, decimal EstoqueMinimo, string? Referencia = null,
    string? Categoria = null, Guid? CategoriaOpcaoId = null);
public sealed record CompraMateriaPrimaDto(Guid Id, Guid MateriaPrimaId, string MateriaPrimaNome, string Unidade, decimal Quantidade,
    string? Fornecedor, DateOnly DataPrevista, SituacaoCompraMateriaPrima Situacao, DateTime CriadaEm,
    bool Aberta, string SituacaoDescricao, IReadOnlyList<OpcaoSituacaoCompraDto> SituacoesPermitidas);
public sealed record OpcaoSituacaoCompraDto(SituacaoCompraMateriaPrima Valor, string Rotulo);
public sealed record CompraMateriaPrimaRequest(Guid MateriaPrimaId, decimal Quantidade, string? Fornecedor, DateOnly DataPrevista);
public sealed record SituacaoCompraRequest(SituacaoCompraMateriaPrima Situacao);
public sealed record FichaTecnicaLinhaDto(Guid MateriaPrimaId, string MateriaPrimaNome, string Unidade, decimal QuantidadePorUnidade);
public sealed record FichaTecnicaDto(Guid ProdutoId, string ProdutoNome, IReadOnlyList<FichaTecnicaLinhaDto> Materiais);
public sealed record ProdutoFichaTecnicaDto(Guid ProdutoId, string ProdutoNome, string Categoria, string? DescricaoBase,
    bool TemFicha, IReadOnlyList<FichaTecnicaLinhaDto> Materiais);
public sealed record FichaTecnicaLinhaRequest(Guid MateriaPrimaId, decimal QuantidadePorUnidade);
public sealed record FichaTecnicaRequest(Guid ProdutoId, IReadOnlyList<FichaTecnicaLinhaRequest> Materiais);
public sealed record ReservaPedidoDto(Guid Id, Guid MateriaPrimaId, string MateriaPrimaNome, string Unidade, decimal Quantidade,
    string Situacao, decimal QuantidadeReservada, decimal QuantidadePendente, bool Ativa, bool Consumida, string SituacaoDescricao);
public sealed record PendenciaFichaPedidoDto(Guid ProdutoId, string ProdutoNome, int QuantidadeProduto, string Motivo);
public sealed record PendenciaEstoquePedidoDto(Guid PedidoId, int PedidoNumero, DateOnly PrazoEntrega, string Descricao);
public sealed record MateriaisPedidoDto(bool ControleMateriais, bool PodeEditarMateriais, bool PodeAplicarFicha,
    bool TemPendencia, bool PodeIniciarProducao, IReadOnlyList<ReservaPedidoDto> Reservas, IReadOnlyList<PendenciaFichaPedidoDto> PendenciasFicha);
public sealed record ReservaPedidoRequest(Guid MateriaPrimaId, decimal Quantidade);
public sealed record MovimentoMateriaPrimaDto(Guid Id, Guid MateriaPrimaId, string MateriaPrimaNome, Guid? PedidoId,
    int? PedidoNumero, decimal Variacao, TipoMovimentoMateriaPrima Tipo, string? Observacao, DateTime CriadoEm,
    string TipoDescricao, decimal? SaldoFisicoApos, decimal? SaldoReservadoApos, Guid? UsuarioId);

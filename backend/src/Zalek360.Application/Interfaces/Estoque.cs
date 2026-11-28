using Zalek360.Domain.Entities;

namespace Zalek360.Application.Interfaces;

public interface IEstoqueRepository
{
    Task<IReadOnlyList<MateriaPrima>> BloquearMateriasAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct);
    Task<IReadOnlyList<PendenciaFichaTecnicaPedido>> ListarPendenciasPedidoAsync(Guid pedidoId, CancellationToken ct);
    void Adicionar(PendenciaFichaTecnicaPedido pendencia);
    Task<IReadOnlyList<MateriaPrima>> ListarMateriasAsync(CancellationToken ct);
    Task<MateriaPrima?> ObterMateriaAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<CompraMateriaPrima>> ListarComprasAsync(CancellationToken ct);
    Task<CompraMateriaPrima?> ObterCompraAsync(Guid id, CancellationToken ct);
    Task<bool> NomeMateriaExisteAsync(string nome, Guid? excetoId, CancellationToken ct);
    Task<bool> ReferenciaMateriaExisteAsync(string referencia, Guid? excetoId, CancellationToken ct);
    /// <summary>Próxima referência livre no formato MP-0001 (sequência no PostgreSQL).</summary>
    Task<string> ProximaReferenciaMateriaAsync(CancellationToken ct);
    Task<IReadOnlyList<FichaTecnicaMaterial>> ListarFichasAsync(CancellationToken ct);
    Task<IReadOnlyList<FichaTecnicaMaterial>> ListarFichasPorProdutosAsync(IReadOnlyCollection<Guid> produtoIds, CancellationToken ct);
    Task<IReadOnlyList<FichaTecnicaMaterial>> ListarFichasPorProdutoAsync(Guid produtoId, CancellationToken ct);
    void RemoverFichas(IEnumerable<FichaTecnicaMaterial> fichas);
    void Adicionar(FichaTecnicaMaterial ficha);
    Task<IReadOnlyList<ReservaMateriaPrimaPedido>> ListarReservasPedidoAsync(Guid pedidoId, CancellationToken ct);
    Task<IReadOnlyList<ReservaMateriaPrimaPedido>> ListarReservasAsync(CancellationToken ct);
    Task<IReadOnlyList<MovimentoMateriaPrima>> ListarMovimentosAsync(Guid materiaPrimaId, CancellationToken ct);
    /// <summary>Movimentos de todas as matérias-primas (ou de uma), mais recentes primeiro, paginados.</summary>
    Task<(IReadOnlyList<MovimentoMateriaPrima> Itens, int Total)> ListarMovimentosPaginadosAsync(Guid? materiaPrimaId, int pagina, int tamanhoPagina, CancellationToken ct);
    void Adicionar(ReservaMateriaPrimaPedido reserva);
    void Adicionar(MovimentoMateriaPrima movimento);
    void Adicionar(MateriaPrima materia);
    void Adicionar(CompraMateriaPrima compra);
}

using Zalek360.Application.Dtos;
using Zalek360.Domain.Entities;

namespace Zalek360.Application.Interfaces;

public interface IGestaoCatalogoRepository
{
    Task<IReadOnlyList<ProdutoDto>> ListarAsync(string? busca, bool incluirInativos, CancellationToken ct, Guid? id = null);
    Task<Produto?> ObterAsync(Guid id, CancellationToken ct);
    Task<bool> UsadoAsync(Guid id, CancellationToken ct);
    Task<bool> NomeExisteAsync(string nome, Guid? excetoId, CancellationToken ct);
    Task<bool> ReferenciaExisteAsync(string referencia, Guid? excetoId, CancellationToken ct);
    /// <summary>Próxima referência livre no formato PRD-0001 (sequência no PostgreSQL).</summary>
    Task<string> ProximaReferenciaAsync(CancellationToken ct);
    void Remover(Produto produto);
    Task<IReadOnlyList<OpcaoCatalogo>> OpcoesAsync(bool somenteAtivas, CancellationToken ct);
    Task<OpcaoCatalogo?> OpcaoAsync(Guid id, CancellationToken ct);
    void Adicionar(OpcaoCatalogo opcao);
    /// <summary>
    /// Grava uma opção nova. false = outra gravação venceu a corrida e violou o índice único (tipo, nome_normalizado):
    /// a opção é descartada do contexto e quem chamou relê a vencedora. Outros erros não são tratados aqui.
    /// </summary>
    Task<bool> GravarOpcaoNovaAsync(OpcaoCatalogo opcao, CancellationToken ct);
}

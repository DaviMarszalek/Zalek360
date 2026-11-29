using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zalek360.Application.Common;
using Zalek360.Domain.Common;
using Zalek360.Infrastructure.Queries;
using Zalek360.Application.Dtos;
using Zalek360.Application.Interfaces;
using Zalek360.Domain.Entities;
using Zalek360.Infrastructure.Persistence;

namespace Zalek360.Infrastructure.Repositories;

internal sealed class GestaoCatalogoRepository(ZalekDbContext db) : IGestaoCatalogoRepository
{
    public async Task<IReadOnlyList<ProdutoDto>> ListarAsync(string? busca, bool incluirInativos, CancellationToken ct, Guid? id = null)
    {
        var q = db.Produtos.AsNoTracking().Where(p => incluirInativos || p.Ativo);
        if (id.HasValue) q = q.Where(p => p.Id == id.Value);
        if (InterpretadorBusca.Interpretar(busca) is { } termo)
        {
            // Item 6: nome, descrição (e referência, quando estiver na coluna), matérias-primas da composição e categoria.
            var padrao = Pesquisa.Contem(termo.Texto);
            // A categoria não está na coluna normalizada: as poucas categorias distintas são comparadas em memória.
            var categorias = (await db.Produtos.AsNoTracking().Select(p => p.Categoria).Distinct().ToListAsync(ct))
                .Where(c => TextoBusca.Normalizar(c).Contains(termo.Texto, StringComparison.Ordinal)).ToList();
            q = q.Where(p => EF.Functions.Like(p.BuscaNormalizada, padrao, Pesquisa.Escape)
                || db.FichasTecnicasMateriasPrimas.Any(f => f.ProdutoId == p.Id
                    && db.MateriasPrimas.Any(m => m.Id == f.MateriaPrimaId && EF.Functions.Like(m.BuscaNormalizada, padrao, Pesquisa.Escape)))
                || categorias.Contains(p.Categoria));
        }
        var produtos = await q.OrderBy(p => p.Nome).ToListAsync(ct);
        var ids = produtos.Select(p => p.Id).ToList();
        var usados = (await db.ItensOrcamento.Where(i => ids.Contains(i.ProdutoId)).Select(i => i.ProdutoId).Distinct().ToListAsync(ct))
            .Concat(await db.ItensPedido.Where(i => ids.Contains(i.ProdutoId)).Select(i => i.ProdutoId).Distinct().ToListAsync(ct)).ToHashSet();
        var fichas = await (from f in db.FichasTecnicasMateriasPrimas.AsNoTracking()
                            join m in db.MateriasPrimas on f.MateriaPrimaId equals m.Id
                            where ids.Contains(f.ProdutoId)
                            select new { f.ProdutoId, Linha = new FichaTecnicaLinhaDto(m.Id, m.Nome, m.Unidade, f.QuantidadePorUnidade) }).ToListAsync(ct);
        var porProduto = fichas.ToLookup(f => f.ProdutoId, f => f.Linha);
        return produtos.Select(p => new ProdutoDto(p.Id, p.Nome, p.Categoria, p.DescricaoBase, p.PrecoVenda, p.Custo,
            p.Ativo, usados.Contains(p.Id), p.Versao, porProduto[p.Id].ToList(), p.Referencia)).ToList();
    }
    public Task<Produto?> ObterAsync(Guid id, CancellationToken ct) => db.Produtos.FirstOrDefaultAsync(x => x.Id == id, ct);
    public async Task<bool> UsadoAsync(Guid id, CancellationToken ct) =>
        await db.ItensOrcamento.AnyAsync(x => x.ProdutoId == id, ct) || await db.ItensPedido.AnyAsync(x => x.ProdutoId == id, ct);
    public async Task<bool> NomeExisteAsync(string nome, Guid? excetoId, CancellationToken ct)
    {
        // Serializa cadastros/renomeações concorrentes do mesmo nome sem reescrever dados legados.
        var normalizado = nome.Trim().ToLowerInvariant();
        if (db.Database.IsNpgsql() && db.Database.CurrentTransaction is not null)
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({normalizado}, 0))", ct);
        return await db.Produtos.AnyAsync(x => x.Id != excetoId && x.Nome.ToLower() == normalizado, ct);
    }
    public Task<bool> ReferenciaExisteAsync(string referencia, Guid? excetoId, CancellationToken ct) =>
        db.Produtos.AnyAsync(x => x.Referencia == referencia && x.Id != excetoId, ct);
    public Task<string> ProximaReferenciaAsync(CancellationToken ct) =>
        GeradorReferencias.ProximaAsync(db, Sequencias.ReferenciaProduto, Domain.Common.Referencias.PrefixoProduto, db.Produtos.Select(x => x.Referencia), ct);
    public void Remover(Produto p) => db.Produtos.Remove(p);
    public async Task<IReadOnlyList<OpcaoCatalogo>> OpcoesAsync(bool somenteAtivas, CancellationToken ct) =>
        await db.OpcoesCatalogo.AsNoTracking().Where(x => !somenteAtivas || x.Ativo).OrderBy(x => x.Tipo).ThenBy(x => x.Ordem).ThenBy(x => x.Nome).ToListAsync(ct);
    public Task<OpcaoCatalogo?> OpcaoAsync(Guid id, CancellationToken ct) => db.OpcoesCatalogo.FirstOrDefaultAsync(x => x.Id == id, ct);
    public void Adicionar(OpcaoCatalogo x) => db.OpcoesCatalogo.Add(x);

    public async Task<bool> GravarOpcaoNovaAsync(OpcaoCatalogo opcao, CancellationToken ct)
    {
        var entrada = db.OpcoesCatalogo.Add(opcao);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: IndiceUnicoOpcao })
        {
            entrada.State = EntityState.Detached;
            return false;
        }
    }

    private const string IndiceUnicoOpcao = "ux_opcoes_catalogo_tipo_nome_normalizado";
}

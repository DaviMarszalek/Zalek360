using Microsoft.EntityFrameworkCore;
using Zalek360.Application.Interfaces;
using Zalek360.Domain.Entities;
using Zalek360.Domain.Enums;
using Zalek360.Infrastructure.Persistence;

namespace Zalek360.Infrastructure.Repositories;

internal sealed class EstoqueRepository : IEstoqueRepository
{
    private readonly ZalekDbContext _db;
    public EstoqueRepository(ZalekDbContext db) => _db = db;
    public async Task<IReadOnlyList<MateriaPrima>> BloquearMateriasAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return Array.Empty<MateriaPrima>();
        List<MateriaPrima> materiais;
        if (_db.Database.IsNpgsql())
        {
            if (_db.Database.CurrentTransaction is null) throw new InvalidOperationException("O bloqueio de estoque exige uma transação.");
            var valores = ids.Distinct().ToArray();
            materiais = await _db.MateriasPrimas.FromSqlInterpolated($"SELECT * FROM materias_primas WHERE id = ANY({valores}) ORDER BY id FOR UPDATE").ToListAsync(ct);
            // Includes anteriores podem ter carregado um saldo anterior à espera pelo lock.
            foreach (var material in materiais) await _db.Entry(material).ReloadAsync(ct);
        }
        else materiais = await _db.MateriasPrimas.Where(x => ids.Contains(x.Id)).OrderBy(x => x.Id).ToListAsync(ct);
        return materiais;
    }
    public async Task<IReadOnlyList<PendenciaFichaTecnicaPedido>> ListarPendenciasPedidoAsync(Guid id, CancellationToken ct) =>
        await _db.PendenciasFichaTecnicaPedido.Where(x => x.PedidoId == id && x.ResolvidaEm == null).ToListAsync(ct);
    public void Adicionar(PendenciaFichaTecnicaPedido pendencia) => _db.PendenciasFichaTecnicaPedido.Add(pendencia);
    public async Task<IReadOnlyList<MateriaPrima>> ListarMateriasAsync(CancellationToken ct) => await _db.MateriasPrimas.AsNoTracking().OrderBy(x => x.Nome).ToListAsync(ct);
    public Task<MateriaPrima?> ObterMateriaAsync(Guid id, CancellationToken ct) => _db.MateriasPrimas.FirstOrDefaultAsync(x => x.Id == id, ct);
    public async Task<IReadOnlyList<CompraMateriaPrima>> ListarComprasAsync(CancellationToken ct) => await _db.ComprasMateriasPrimas.AsNoTracking().Include(x => x.MateriaPrima).OrderBy(x => x.DataPrevista).ThenBy(x => x.CriadaEm).ToListAsync(ct);
    public async Task<CompraMateriaPrima?> ObterCompraAsync(Guid id, CancellationToken ct)
    {
        if (_db.Database.IsNpgsql() && _db.Database.CurrentTransaction is not null)
            await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM compras_materias_primas WHERE id = {id} FOR UPDATE", ct);
        return await _db.ComprasMateriasPrimas.Include(x => x.MateriaPrima).FirstOrDefaultAsync(x => x.Id == id, ct);
    }
    public Task<bool> NomeMateriaExisteAsync(string nome, Guid? excetoId, CancellationToken ct) => _db.MateriasPrimas.AnyAsync(x => x.Nome.ToLower() == nome.Trim().ToLower() && (!excetoId.HasValue || x.Id != excetoId.Value), ct);
    public Task<bool> ReferenciaMateriaExisteAsync(string referencia, Guid? excetoId, CancellationToken ct) =>
        _db.MateriasPrimas.AnyAsync(x => x.Referencia == referencia && (!excetoId.HasValue || x.Id != excetoId.Value), ct);
    public Task<string> ProximaReferenciaMateriaAsync(CancellationToken ct) =>
        GeradorReferencias.ProximaAsync(_db, Sequencias.ReferenciaMateriaPrima, Domain.Common.Referencias.PrefixoMateriaPrima,
            _db.MateriasPrimas.Select(x => x.Referencia), ct);
    public async Task<IReadOnlyList<FichaTecnicaMaterial>> ListarFichasAsync(CancellationToken ct) => await _db.FichasTecnicasMateriasPrimas.AsNoTracking().ToListAsync(ct);
    public async Task<IReadOnlyList<FichaTecnicaMaterial>> ListarFichasPorProdutosAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        ids.Count == 0 ? Array.Empty<FichaTecnicaMaterial>() : await _db.FichasTecnicasMateriasPrimas.AsNoTracking().Where(x => ids.Contains(x.ProdutoId)).ToListAsync(ct);
    public async Task<IReadOnlyList<FichaTecnicaMaterial>> ListarFichasPorProdutoAsync(Guid id, CancellationToken ct) => await _db.FichasTecnicasMateriasPrimas.Where(x => x.ProdutoId == id).ToListAsync(ct);
    public void RemoverFichas(IEnumerable<FichaTecnicaMaterial> fichas) => _db.FichasTecnicasMateriasPrimas.RemoveRange(fichas);
    public void Adicionar(FichaTecnicaMaterial ficha) => _db.FichasTecnicasMateriasPrimas.Add(ficha);
    public async Task<IReadOnlyList<ReservaMateriaPrimaPedido>> ListarReservasPedidoAsync(Guid id, CancellationToken ct) => await _db.ReservasMateriasPrimasPedido.Include(x => x.MateriaPrima).Where(x => x.PedidoId == id).ToListAsync(ct);
    public async Task<IReadOnlyList<ReservaMateriaPrimaPedido>> ListarReservasAsync(CancellationToken ct) => await _db.ReservasMateriasPrimasPedido.AsNoTracking().ToListAsync(ct);
    public async Task<IReadOnlyList<MovimentoMateriaPrima>> ListarMovimentosAsync(Guid id, CancellationToken ct) =>
        await _db.MovimentosMateriasPrimas.AsNoTracking().Include(x => x.MateriaPrima).Include(x => x.Pedido)
            .Where(x => x.MateriaPrimaId == id).OrderByDescending(x => x.CriadoEm).Take(100).ToListAsync(ct);
    public async Task<(IReadOnlyList<MovimentoMateriaPrima> Itens, int Total)> ListarMovimentosPaginadosAsync(Guid? materiaPrimaId, int pagina, int tamanhoPagina, CancellationToken ct)
    {
        var consulta = _db.MovimentosMateriasPrimas.AsNoTracking();
        if (materiaPrimaId is { } id) consulta = consulta.Where(x => x.MateriaPrimaId == id);
        var total = await consulta.CountAsync(ct);
        // Movimentos da mesma transação têm o mesmo instante: o Id desempata para a paginação ser estável.
        var itens = await consulta.Include(x => x.MateriaPrima).Include(x => x.Pedido)
            .OrderByDescending(x => x.CriadoEm).ThenByDescending(x => x.Id)
            .Skip((pagina - 1) * tamanhoPagina).Take(tamanhoPagina).ToListAsync(ct);
        return (itens, total);
    }
    public void Adicionar(ReservaMateriaPrimaPedido reserva) => _db.ReservasMateriasPrimasPedido.Add(reserva);
    public void Adicionar(MovimentoMateriaPrima movimento) => _db.MovimentosMateriasPrimas.Add(movimento);
    public void Adicionar(MateriaPrima materia) => _db.MateriasPrimas.Add(materia);
    public void Adicionar(CompraMateriaPrima compra) => _db.ComprasMateriasPrimas.Add(compra);
}

internal sealed class UsuarioRepository : IUsuarioRepository
{
    private readonly ZalekDbContext _db;
    public UsuarioRepository(ZalekDbContext db) => _db = db;

    public Task<Usuario?> ObterPorEmailAsync(string emailNormalizado, CancellationToken ct) =>
        _db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Email == emailNormalizado, ct);

    public Task<Usuario?> ObterParaAlteracaoPorEmailAsync(string emailNormalizado, CancellationToken ct) =>
        _db.Usuarios.FirstOrDefaultAsync(u => u.Email == emailNormalizado, ct);

    public Task<Usuario?> ObterPorIdAsync(Guid id, CancellationToken ct) =>
        _db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, ct);

    public async Task<IReadOnlyList<Usuario>> ListarAsync(CancellationToken ct) =>
        await _db.Usuarios.AsNoTracking().OrderBy(u => u.Nome).ToListAsync(ct);

    public Task<bool> EmailExisteAsync(string emailNormalizado, CancellationToken ct) =>
        _db.Usuarios.AnyAsync(u => u.Email == emailNormalizado, ct);

    public void Adicionar(Usuario usuario) => _db.Usuarios.Add(usuario);
}

internal sealed class ClienteRepository : IClienteRepository
{
    private readonly ZalekDbContext _db;
    public ClienteRepository(ZalekDbContext db) => _db = db;

    public Task<Cliente?> ObterParaAlteracaoAsync(Guid id, CancellationToken ct) =>
        _db.Clientes.Include(c => c.Enderecos).Include(c => c.Contatos).AsSplitQuery().FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<(bool EnderecoValido, bool ContatoValido)> PertencemAoClienteAsync(Guid clienteId, Guid? enderecoId, Guid? contatoId, CancellationToken ct) =>
        (enderecoId is not { } e || await _db.EnderecosCliente.AnyAsync(x => x.Id == e && x.ClienteId == clienteId, ct),
         contatoId is not { } c || await _db.ContatosCliente.AnyAsync(x => x.Id == c && x.ClienteId == clienteId, ct));

    public Task<bool> ExisteAsync(Guid id, CancellationToken ct) => _db.Clientes.AnyAsync(c => c.Id == id, ct);

    public void Adicionar(Cliente cliente) => _db.Clientes.Add(cliente);

    public void AdicionarObservacao(ObservacaoCliente observacao) => _db.ObservacoesCliente.Add(observacao);
}

internal sealed class ProdutoRepository : IProdutoRepository
{
    private readonly ZalekDbContext _db;
    public ProdutoRepository(ZalekDbContext db) => _db = db;

    public async Task<IReadOnlyList<Produto>> ObterPorIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        ids.Count == 0 ? Array.Empty<Produto>() : await _db.Produtos.AsNoTracking().Where(p => ids.Contains(p.Id)).ToListAsync(ct);

    public async Task<IReadOnlyList<OpcaoCatalogo>> OpcoesAsync(IReadOnlyCollection<TipoOpcaoCatalogo> tipos, CancellationToken ct) =>
        await _db.OpcoesCatalogo.AsNoTracking().Where(o => tipos.Contains(o.Tipo)).OrderBy(o => o.Ordem).ThenBy(o => o.Nome).ToListAsync(ct);

    public Task<bool> NomeProdutoExisteAsync(string nome, CancellationToken ct) =>
        _db.Produtos.AnyAsync(p => p.Nome.ToLower() == nome.Trim().ToLower(), ct);

    public void Adicionar(Produto produto) => _db.Produtos.Add(produto);
}

internal sealed class OrcamentoRepository : IOrcamentoRepository
{
    private readonly ZalekDbContext _db;
    public OrcamentoRepository(ZalekDbContext db) => _db = db;

    public Task<Orcamento?> ObterParaAlteracaoAsync(Guid id, CancellationToken ct) =>
        _db.Orcamentos
            .Include(o => o.Itens).ThenInclude(i => i.Anexos)
            .Include(o => o.Decisao)
            .AsSplitQuery()
            .FirstOrDefaultAsync(o => o.Id == id, ct);

    public async Task<IReadOnlyList<Orcamento>> ListarParaExpiracaoAsync(DateOnly hojeLocal, CancellationToken ct) =>
        await _db.Orcamentos
            .Include(o => o.Decisao)
            .Where(o => o.Situacao == SituacaoOrcamento.AguardandoRetorno && o.Validade < hojeLocal)
            .ToListAsync(ct);

    public void Adicionar(Orcamento orcamento) => _db.Orcamentos.Add(orcamento);
}

internal sealed class PedidoRepository : IPedidoRepository
{
    private readonly ZalekDbContext _db;
    public PedidoRepository(ZalekDbContext db) => _db = db;

    public async Task<Pedido?> ObterParaAlteracaoAsync(Guid id, CancellationToken ct)
    {
        if (_db.Database.IsNpgsql() && _db.Database.CurrentTransaction is not null)
            await _db.Database.ExecuteSqlInterpolatedAsync($"SELECT id FROM pedidos WHERE id = {id} FOR UPDATE", ct);
        return await _db.Pedidos.Include(p => p.Itens).FirstOrDefaultAsync(p => p.Id == id, ct);
    }

    public void Adicionar(Pedido pedido) => _db.Pedidos.Add(pedido);
}

internal sealed class AnexoRepository : IAnexoRepository
{
    private readonly ZalekDbContext _db;
    public AnexoRepository(ZalekDbContext db) => _db = db;

    public Task<ArquivoAnexo?> ObterPorIdAsync(Guid id, CancellationToken ct) =>
        _db.ArquivosAnexos.FirstOrDefaultAsync(a => a.Id == id, ct);

    public async Task<IReadOnlyList<ArquivoAnexo>> ObterPorIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct) =>
        ids.Count == 0 ? Array.Empty<ArquivoAnexo>() : await _db.ArquivosAnexos.Where(a => ids.Contains(a.Id)).ToListAsync(ct);

    public async Task<IReadOnlyList<ArquivoAnexo>> ListarPendentesCriadosAntesDeAsync(DateTime limiteUtc, CancellationToken ct) =>
        await _db.ArquivosAnexos
            .Where(a => a.ItemOrcamentoId == null && a.ItemPedidoId == null && a.CriadoEm < limiteUtc)
            // O logo da empresa também não tem item, mas não é órfão.
            .Where(a => !_db.DadosEmpresa.Any(d => d.LogoAnexoId == a.Id))
            .Take(500)
            .ToListAsync(ct);

    public Task<bool> ChaveUsadaPorOutroAnexoAsync(string chave, Guid excetoId, CancellationToken ct) =>
        _db.ArquivosAnexos.AnyAsync(a => a.ChaveArmazenamento == chave && a.Id != excetoId, ct);

    public void Adicionar(ArquivoAnexo anexo) => _db.ArquivosAnexos.Add(anexo);

    public void Remover(ArquivoAnexo anexo) => _db.ArquivosAnexos.Remove(anexo);
}

internal sealed class DadosEmpresaRepository(ZalekDbContext db) : IDadosEmpresaRepository
{
    public Task<DadosEmpresa?> ObterAsync(CancellationToken ct) => db.DadosEmpresa.FirstOrDefaultAsync(x => x.Id == DadosEmpresa.IdUnico, ct);
    public void Adicionar(DadosEmpresa dados) => db.DadosEmpresa.Add(dados);
    public Task<bool> AnexoEhLogoAsync(Guid anexoId, CancellationToken ct) => db.DadosEmpresa.AnyAsync(x => x.LogoAnexoId == anexoId, ct);
}

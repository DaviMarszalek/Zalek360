using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Zalek360.Application.Interfaces;
using Zalek360.Domain.Common;
using Zalek360.Domain.Entities;

namespace Zalek360.Infrastructure.Persistence;

public static class Sequencias
{
    public const string Orcamento = "seq_orcamento_numero";
    public const string Pedido = "seq_pedido_numero";
    public const string ReferenciaProduto = "seq_referencia_produto";
    public const string ReferenciaMateriaPrima = "seq_referencia_materia_prima";
}

public sealed class ZalekDbContext : DbContext, IUnitOfWork
{
    public ZalekDbContext(DbContextOptions<ZalekDbContext> options) : base(options) { }

    public DbSet<ModeloMensagemProposta> ModelosMensagemProposta => Set<ModeloMensagemProposta>();
    public DbSet<EnvioProposta> EnviosProposta => Set<EnvioProposta>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<ObservacaoCliente> ObservacoesCliente => Set<ObservacaoCliente>();
    public DbSet<Produto> Produtos => Set<Produto>();
    public DbSet<OpcaoCatalogo> OpcoesCatalogo => Set<OpcaoCatalogo>();
    public DbSet<MateriaPrima> MateriasPrimas => Set<MateriaPrima>();
    public DbSet<CompraMateriaPrima> ComprasMateriasPrimas => Set<CompraMateriaPrima>();
    public DbSet<FichaTecnicaMaterial> FichasTecnicasMateriasPrimas => Set<FichaTecnicaMaterial>();
    public DbSet<ReservaMateriaPrimaPedido> ReservasMateriasPrimasPedido => Set<ReservaMateriaPrimaPedido>();
    public DbSet<MovimentoMateriaPrima> MovimentosMateriasPrimas => Set<MovimentoMateriaPrima>();
    public DbSet<PendenciaFichaTecnicaPedido> PendenciasFichaTecnicaPedido => Set<PendenciaFichaTecnicaPedido>();
    public DbSet<Orcamento> Orcamentos => Set<Orcamento>();
    public DbSet<ItemOrcamento> ItensOrcamento => Set<ItemOrcamento>();
    public DbSet<ArquivoAnexo> ArquivosAnexos => Set<ArquivoAnexo>();
    public DbSet<ContatoOrcamento> ContatosOrcamento => Set<ContatoOrcamento>();
    public DbSet<DecisaoOrcamento> DecisoesOrcamento => Set<DecisaoOrcamento>();
    public DbSet<Pedido> Pedidos => Set<Pedido>();
    public DbSet<ItemPedido> ItensPedido => Set<ItemPedido>();
    public DbSet<HistoricoEvento> HistoricoEventos => Set<HistoricoEvento>();
    public DbSet<DadosEmpresa> DadosEmpresa => Set<DadosEmpresa>();
    public DbSet<EnderecoCliente> EnderecosCliente => Set<EnderecoCliente>();
    public DbSet<ContatoCliente> ContatosCliente => Set<ContatoCliente>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ZalekDbContext).Assembly);

        // Sequências e extensões só existem no PostgreSQL (os testes usam SQLite em memória com numerador próprio).
        if (Database.ProviderName == "Npgsql.EntityFrameworkCore.PostgreSQL")
        {
            // pg_trgm é "trusted" no PostgreSQL 13+: o dono do banco cria a extensão sem ser superusuário.
            modelBuilder.HasPostgresExtension(Configurations.Busca.Extensao);
            modelBuilder.HasSequence<int>(Sequencias.Orcamento).StartsAt(1).IncrementsBy(1);
            modelBuilder.HasSequence<int>(Sequencias.Pedido).StartsAt(1).IncrementsBy(1);
            modelBuilder.HasSequence<int>(Sequencias.ReferenciaProduto).StartsAt(1).IncrementsBy(1);
            modelBuilder.HasSequence<int>(Sequencias.ReferenciaMateriaPrima).StartsAt(1).IncrementsBy(1);
        }

        ConvencaoNomes.Aplicar(modelBuilder);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ColetarHistoricoPendente();
        var assumindo = PrincipaisAssumindo();
        if (assumindo.Count == 0) return base.SaveChanges(acceptAllChangesOnSuccess);
        using var transacao = Database.CurrentTransaction is null ? Database.BeginTransaction() : null;
        foreach (var e in assumindo) e.Property(nameof(EnderecoCliente.Principal)).CurrentValue = false;
        var total = base.SaveChanges(acceptAllChangesOnSuccess);
        foreach (var e in assumindo) e.Property(nameof(EnderecoCliente.Principal)).CurrentValue = true;
        total += base.SaveChanges(acceptAllChangesOnSuccess);
        transacao?.Commit();
        return total;
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ColetarHistoricoPendente();
        var assumindo = PrincipaisAssumindo();
        if (assumindo.Count == 0) return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        await using var transacao = Database.CurrentTransaction is null ? await Database.BeginTransactionAsync(cancellationToken) : null;
        foreach (var e in assumindo) e.Property(nameof(EnderecoCliente.Principal)).CurrentValue = false;
        var total = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        foreach (var e in assumindo) e.Property(nameof(EnderecoCliente.Principal)).CurrentValue = true;
        total += await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        if (transacao is not null) await transacao.CommitAsync(cancellationToken);
        return total;
    }

    /// <summary>
    /// Troca de principal de endereço/contato: o índice único parcial (cliente_id) WHERE principal é verificado por comando,
    /// e o EF não ordena atualizações por índice filtrado. Quando um item deixa de ser principal e outro passa a ser, grava em
    /// duas etapas na mesma transação: primeiro tudo com o novo principal desmarcado, depois a marcação.
    /// </summary>
    private List<Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry> PrincipaisAssumindo()
    {
        var itens = ChangeTracker.Entries().Where(e => e.Entity is EnderecoCliente or ContatoCliente).ToList();
        bool Principal(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry e, bool original) =>
            (bool)(original ? e.Property(nameof(EnderecoCliente.Principal)).OriginalValue! : e.Property(nameof(EnderecoCliente.Principal)).CurrentValue!);
        var liberando = itens.Where(e => (e.State == EntityState.Modified && Principal(e, true) && !Principal(e, false))
                                         || (e.State == EntityState.Deleted && Principal(e, true)))
            .Select(e => (e.Entity.GetType(), (Guid)e.Property(nameof(EnderecoCliente.ClienteId)).CurrentValue!)).ToHashSet();
        if (liberando.Count == 0) return new();
        return itens.Where(e => (e.State == EntityState.Added && Principal(e, false))
                                || (e.State == EntityState.Modified && !Principal(e, true) && Principal(e, false)))
            .Where(e => liberando.Contains((e.Entity.GetType(), (Guid)e.Property(nameof(EnderecoCliente.ClienteId)).CurrentValue!)))
            .ToList();
    }

    /// <summary>Eventos de histórico produzidos pelos agregados são gravados na mesma operação (mesma transação).</summary>
    private void ColetarHistoricoPendente()
    {
        if (ChangeTracker.Entries<MovimentoMateriaPrima>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Movimentos de estoque são imutáveis; registre um novo movimento para corrigir o saldo.");
        if (ChangeTracker.Entries<HistoricoEvento>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("O histórico é imutável; registre um novo evento em vez de alterar ou excluir.");
        var agregados = ChangeTracker.Entries()
            .Select(e => e.Entity)
            .OfType<IPossuiHistorico>()
            .ToList();
        foreach (var agregado in agregados)
            foreach (var evento in agregado.ExtrairHistoricoPendente())
                HistoricoEventos.Add(evento);
    }

    public async Task<ITransacao> IniciarTransacaoAsync(CancellationToken ct)
    {
        if (Database.CurrentTransaction is not null) return new TransacaoAninhada();
        var transacao = await Database.BeginTransactionAsync(ct);
        return new TransacaoEf(transacao);
    }

    private sealed class TransacaoEf : ITransacao
    {
        private readonly IDbContextTransaction _transacao;
        public TransacaoEf(IDbContextTransaction transacao) => _transacao = transacao;
        public Task ConfirmarAsync(CancellationToken ct) => _transacao.CommitAsync(ct);
        /// <summary>Sem ConfirmarAsync, o descarte desfaz tudo (ROLLBACK).</summary>
        public ValueTask DisposeAsync() => _transacao.DisposeAsync();
    }

    private sealed class TransacaoAninhada : ITransacao
    {
        public Task ConfirmarAsync(CancellationToken ct) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

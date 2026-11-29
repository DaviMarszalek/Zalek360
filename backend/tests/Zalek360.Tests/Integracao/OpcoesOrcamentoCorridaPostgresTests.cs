using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zalek360.Application.Common;
using Zalek360.Application.Dtos;
using Zalek360.Application.Interfaces;
using Zalek360.Application.Services;
using Zalek360.Domain.Common;
using Zalek360.Domain.Entities;
using Zalek360.Infrastructure.Persistence;

namespace Zalek360.Tests.Integracao;

/// <summary>
/// "Cadastrar nova opção" no orçamento com dois cadastros simultâneos: o segundo esbarra no índice único
/// (tipo, nome_normalizado). A corrida é reproduzida de forma determinística: a primeira leitura não vê a opção que a
/// "outra requisição" grava logo depois, e a gravação viola o índice de verdade no PostgreSQL.
/// </summary>
public sealed class OpcoesOrcamentoCorridaPostgresTests
{
    [PostgresFact]
    public async Task Corrida_no_indice_unico_devolve_a_opcao_vencedora_ativa_ou_409_se_inativa_sem_mascarar_outros_erros()
    {
        await using var banco = await BancoTemporario.CriarAsync("opcoes_corrida_test_");
        await using (var db = banco.Contexto()) await db.Database.MigrateAsync();
        await using var f = new ApiPdfFactory(postgres: banco.Conexao);

        // Ativa: a perdedora recebe a vencedora (criada = false), sem erro.
        var vencedora = await GravarConcorrente(banco, TipoOpcaoCatalogo.CorPeca, "Verde água", ativa: true);
        using (var scope = f.Services.CreateScope())
        {
            var (opcao, criada) = await Servico(scope, "Verde água").CadastrarNoOrcamentoAsync(new NovaOpcaoRequest(TipoOpcaoCatalogo.CorPeca, "Verde água"), default);
            Assert.False(criada);
            Assert.Equal(vencedora, opcao.Id);
        }

        // Inativa (gravada e inativada antes da releitura): 409 orientando o Administrador.
        await GravarConcorrente(banco, TipoOpcaoCatalogo.LocalAplicacao, "Manga direita", ativa: false);
        using (var scope = f.Services.CreateScope())
        {
            var erro = await Assert.ThrowsAsync<ConflitoException>(() =>
                Servico(scope, "Manga direita").CadastrarNoOrcamentoAsync(new NovaOpcaoRequest(TipoOpcaoCatalogo.LocalAplicacao, "Manga direita"), default));
            Assert.Equal(CodigosErro.RegistroDuplicado, erro.Codigo);
            Assert.Contains("inativa", erro.Message);
        }

        // Sem corrida: grava normalmente e a opção existe uma única vez.
        using (var scope = f.Services.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IGestaoCatalogoRepository>();
            Assert.True(await repo.GravarOpcaoNovaAsync(OpcaoCatalogo.Criar(TipoOpcaoCatalogo.CorArte, "Degradê", 0), default));
            // O mesmo nome direto no repositório: violação do índice único → false (e o contexto continua utilizável).
            Assert.False(await repo.GravarOpcaoNovaAsync(OpcaoCatalogo.Criar(TipoOpcaoCatalogo.CorArte, "DEGRADÊ", 1), default));
            Assert.True(await repo.GravarOpcaoNovaAsync(OpcaoCatalogo.Criar(TipoOpcaoCatalogo.CorArte, "Neon", 2), default));
        }
        await using (var db = banco.Contexto())
            Assert.Equal(1, await db.OpcoesCatalogo.CountAsync(x => x.Tipo == TipoOpcaoCatalogo.CorArte && x.NomeNormalizado == "DEGRADÊ"));

        // Outros erros de banco não são tratados como corrida (ex.: nome acima do tamanho da coluna).
        using (var scope = f.Services.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IGestaoCatalogoRepository>();
            await Assert.ThrowsAsync<DbUpdateException>(() => repo.GravarOpcaoNovaAsync(OpcaoCatalogo.Criar(TipoOpcaoCatalogo.CorArte, new string('x', 150), 3), default));
        }
    }

    /// <summary>Serviço com a primeira leitura "atrasada": não enxerga a opção que a outra requisição já gravou.</summary>
    private static ConfiguracaoCatalogoService Servico(IServiceScope scope, string nomeOculto) =>
        new(new PrimeiraLeituraSemAOpcao(scope.ServiceProvider.GetRequiredService<IGestaoCatalogoRepository>(), nomeOculto),
            scope.ServiceProvider.GetRequiredService<IUnitOfWork>());

    private static async Task<Guid> GravarConcorrente(BancoTemporario banco, TipoOpcaoCatalogo tipo, string nome, bool ativa)
    {
        await using var db = banco.Contexto();
        var opcao = OpcaoCatalogo.Criar(tipo, nome, 0);
        if (!ativa) opcao.Atualizar(nome, false, 0);
        db.OpcoesCatalogo.Add(opcao);
        await db.SaveChangesAsync();
        return opcao.Id;
    }

    private sealed class PrimeiraLeituraSemAOpcao(IGestaoCatalogoRepository real, string nomeOculto) : IGestaoCatalogoRepository
    {
        private bool _primeira = true;
        public async Task<IReadOnlyList<OpcaoCatalogo>> OpcoesAsync(bool somenteAtivas, CancellationToken ct)
        {
            var lista = await real.OpcoesAsync(somenteAtivas, ct);
            if (!_primeira) return lista;
            _primeira = false;
            return lista.Where(x => x.Nome != nomeOculto).ToList();
        }
        public Task<bool> GravarOpcaoNovaAsync(OpcaoCatalogo opcao, CancellationToken ct) => real.GravarOpcaoNovaAsync(opcao, ct);
        public Task<IReadOnlyList<ProdutoDto>> ListarAsync(string? busca, bool incluirInativos, CancellationToken ct, Guid? id = null) => real.ListarAsync(busca, incluirInativos, ct, id);
        public Task<Produto?> ObterAsync(Guid id, CancellationToken ct) => real.ObterAsync(id, ct);
        public Task<bool> UsadoAsync(Guid id, CancellationToken ct) => real.UsadoAsync(id, ct);
        public Task<bool> NomeExisteAsync(string nome, Guid? excetoId, CancellationToken ct) => real.NomeExisteAsync(nome, excetoId, ct);
        public Task<bool> ReferenciaExisteAsync(string referencia, Guid? excetoId, CancellationToken ct) => real.ReferenciaExisteAsync(referencia, excetoId, ct);
        public Task<string> ProximaReferenciaAsync(CancellationToken ct) => real.ProximaReferenciaAsync(ct);
        public void Remover(Produto produto) => real.Remover(produto);
        public Task<OpcaoCatalogo?> OpcaoAsync(Guid id, CancellationToken ct) => real.OpcaoAsync(id, ct);
        public void Adicionar(OpcaoCatalogo opcao) => real.Adicionar(opcao);
    }

    private sealed class BancoTemporario : IAsyncDisposable
    {
        private readonly string _administracao;
        private readonly string _nome;
        public string Conexao { get; }

        private BancoTemporario(string administracao, string nome)
        {
            _administracao = administracao;
            _nome = nome;
            Conexao = new NpgsqlConnectionStringBuilder(administracao) { Database = nome }.ConnectionString;
        }

        public static async Task<BancoTemporario> CriarAsync(string prefixo)
        {
            var banco = new BancoTemporario(Environment.GetEnvironmentVariable("ZALEK_TEST_POSTGRES")!, prefixo + Guid.NewGuid().ToString("N"));
            await using var conexao = new NpgsqlConnection(banco._administracao);
            await conexao.OpenAsync();
            // Nome gerado internamente; nunca usa o banco da conexão de administração.
            await using var cmd = new NpgsqlCommand($"CREATE DATABASE {banco._nome}", conexao) { CommandTimeout = 120 };
            await cmd.ExecuteNonQueryAsync();
            return banco;
        }

        public ZalekDbContext Contexto() => new(new DbContextOptionsBuilder<ZalekDbContext>().UseNpgsql(Conexao).Options);

        public async ValueTask DisposeAsync()
        {
            await using var conexao = new NpgsqlConnection(_administracao);
            await conexao.OpenAsync();
            await using var cmd = new NpgsqlCommand($"DROP DATABASE IF EXISTS {_nome} WITH (FORCE)", conexao) { CommandTimeout = 120 };
            await cmd.ExecuteNonQueryAsync();
        }
    }
}

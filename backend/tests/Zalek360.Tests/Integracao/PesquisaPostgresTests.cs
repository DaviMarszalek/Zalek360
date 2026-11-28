using System.Collections.Concurrent;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Xunit.Abstractions;
using Zalek360.Application.Dtos;
using Zalek360.Domain.Entities;
using Zalek360.Domain.Enums;
using Zalek360.Infrastructure.Persistence;
using Zalek360.Infrastructure.Queries;
using Zalek360.Infrastructure.Repositories;
using Zalek360.Tests.Suporte;

namespace Zalek360.Tests.Integracao;

/// <summary>Banco migrado com clientes, produtos e orçamentos para a pesquisa universal (item 6). Um banco por classe.</summary>
public sealed class CenarioPesquisa : IAsyncLifetime
{
    private string? _administracao;
    private string? _nome;
    public string Conexao { get; private set; } = string.Empty;

    public Guid Omega { get; private set; }
    public Guid Joao { get; private set; }
    public Guid Academia { get; private set; }
    public Guid Caneca { get; private set; }
    public Guid Camiseta { get; private set; }
    public Guid Bone { get; private set; }

    public async Task InitializeAsync()
    {
        _administracao = Environment.GetEnvironmentVariable("ZALEK_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(_administracao)) return; // testes ignorados (o script de validação reprova)
        _nome = "pesquisa_test_" + Guid.NewGuid().ToString("N");
        await using (var conexao = new NpgsqlConnection(_administracao))
        {
            await conexao.OpenAsync();
            await using var cmd = new NpgsqlCommand($"CREATE DATABASE {_nome}", conexao) { CommandTimeout = 120 };
            await cmd.ExecuteNonQueryAsync();
        }
        Conexao = new NpgsqlConnectionStringBuilder(_administracao) { Database = _nome }.ConnectionString;

        await using var db = Contexto();
        await db.Database.MigrateAsync();

        var usuario = Usuario.Criar("Pesquisa", "pesquisa@teste.local", "x", PerfilUsuario.Gestor, Dados.Agora);
        var omega = Cliente.Criar(new DadosCliente(TipoPessoa.PessoaJuridica, Dados.CnpjMetalurgica, "Comercial Ômega Ltda.", "Padaria São João",
            "254.887.110", "Márcia Leal", "Compras", "4733221100", "47988776655", "compras@omega.com.br", null, null, null, null, null,
            "Blumenau", "SC"), Dados.Agora, usuario.Id);
        var joao = Cliente.Criar(Dados.ClientePf(), Dados.Agora, usuario.Id);
        var academia = Cliente.Criar(Dados.ClientePj(), Dados.Agora, usuario.Id);

        var caneca = Produto.Criar("Caneca Térmica", "Canecas", "Inox com tampa rosqueável");
        var camiseta = Produto.Criar("Camiseta Básica", "Vestuário", "Algodão penteado");
        var bone = Produto.Criar("Boné Trucker", "Acessórios", null);
        var tinta = MateriaPrima.Criar("Tinta Sublimática Azul", "ml", 100, 0);
        var linha = MateriaPrima.Criar("Linha de bordado", "m", 100, 0);
        db.AddRange(usuario, omega, joao, academia, caneca, camiseta, bone, tinta, linha);
        db.AddRange(FichaTecnicaMaterial.Criar(camiseta.Id, tinta.Id, 2), FichaTecnicaMaterial.Criar(bone.Id, linha.Id, 3));

        Orcamento Novo(int numero, Guid cliente, decimal valor, DateOnly? data = null, string produto = "Camisa Polo")
        {
            var dia = data ?? Dados.Hoje;
            var item = new DadosItemOrcamento(null, camiseta.Id, produto, null, 1, valor, 0, Dados.Personalizacao(), []);
            var o = Orcamento.Criar(numero, cliente, usuario.Id, dia, Dados.Comercial(dia.AddDays(15)), [item], Dados.Agora, usuario.Id);
            db.Add(o);
            return o;
        }
        Novo(124, joao.Id, 10m);
        Novo(1240, joao.Id, 11m);
        Novo(300, academia.Id, 124m);
        Novo(301, academia.Id, 50m);
        Novo(302, academia.Id, 50.5m);
        Novo(303, academia.Id, 1234.56m);
        Novo(304, omega.Id, 12m, new DateOnly(2026, 11, 25), "Caneca Térmica");
        Novo(305, academia.Id, 13m, new DateOnly(2025, 11, 25));
        var aguardando = Novo(306, academia.Id, 14m);
        aguardando.MarcarAguardandoRetorno(MeioContato.WhatsApp, Dados.Hoje, Dados.Agora, usuario.Id);
        Novo(307, academia.Id, 15m);
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlRawAsync("UPDATE orcamentos SET situacao = 'Aprovado' WHERE numero = 307");

        (Omega, Joao, Academia, Caneca, Camiseta, Bone) = (omega.Id, joao.Id, academia.Id, caneca.Id, camiseta.Id, bone.Id);
    }

    public ZalekDbContext Contexto(IInterceptor? interceptor = null)
    {
        var opcoes = new DbContextOptionsBuilder<ZalekDbContext>().UseNpgsql(Conexao);
        if (interceptor is not null) opcoes.AddInterceptors(interceptor);
        return new ZalekDbContext(opcoes.Options);
    }

    public async Task DisposeAsync()
    {
        if (_nome is null) return;
        await using var conexao = new NpgsqlConnection(_administracao);
        await conexao.OpenAsync();
        await using var cmd = new NpgsqlCommand($"DROP DATABASE IF EXISTS {_nome} WITH (FORCE)", conexao) { CommandTimeout = 120 };
        await cmd.ExecuteNonQueryAsync();
    }
}

/// <summary>Captura o SQL executado (confere LIKE em vez de strpos e a ausência de N+1).</summary>
public sealed class CapturaSql : DbCommandInterceptor
{
    public ConcurrentQueue<string> Comandos { get; } = new();
    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    { Comandos.Enqueue(command.CommandText); return result; }
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
        InterceptionResult<DbDataReader> result, CancellationToken ct = default)
    { Comandos.Enqueue(command.CommandText); return ValueTask.FromResult(result); }
}

public sealed class PesquisaPostgresTests(CenarioPesquisa cenario, ITestOutputHelper saida) : IClassFixture<CenarioPesquisa>
{
    private async Task<HashSet<Guid>> Clientes(string? busca, CapturaSql? captura = null)
    {
        await using var db = cenario.Contexto(captura);
        var r = await new ClienteQueries(db, new RelogioFixo()).ListarAsync(new ClienteFiltro(busca, null, null, 1, 100), CancellationToken.None);
        return r.Itens.Select(c => c.Id).ToHashSet();
    }

    private async Task<HashSet<Guid>> Produtos(string? busca, CapturaSql? captura = null)
    {
        await using var db = cenario.Contexto(captura);
        var r = await new GestaoCatalogoRepository(db).ListarAsync(busca, true, CancellationToken.None);
        return r.Select(p => p.Id).ToHashSet();
    }

    private async Task<int[]> Orcamentos(string? busca, CapturaSql? captura = null)
    {
        await using var db = cenario.Contexto(captura);
        var r = await new OrcamentoQueries(db, new RelogioFixo())
            .ListarAsync(new OrcamentoFiltro(busca, null, null, null, null, null, 1, 100), CancellationToken.None);
        return r.Itens.Select(o => o.Numero).OrderBy(n => n).ToArray();
    }

    [PostgresFact]
    public async Task Clientes_por_nome_razao_fantasia_email_cidade_sem_acento_nem_maiusculas()
    {
        Assert.Equal(new HashSet<Guid> { cenario.Omega }, await Clientes("padaria sao joao"));
        Assert.Equal(new HashSet<Guid> { cenario.Omega }, await Clientes("PADARIA SÃO"));
        Assert.Equal(new HashSet<Guid> { cenario.Omega }, await Clientes("omega ltda"));
        Assert.Equal(new HashSet<Guid> { cenario.Omega }, await Clientes("marcia leal"));
        Assert.Equal(new HashSet<Guid> { cenario.Omega }, await Clientes("compras@omega"));
        Assert.Equal(new HashSet<Guid> { cenario.Omega }, await Clientes("BLUMENAU"));
        Assert.Equal(new HashSet<Guid> { cenario.Joao, cenario.Academia }, await Clientes("joinville"));
        Assert.Equal(new HashSet<Guid> { cenario.Joao }, await Clientes("joão martins"));
    }

    [PostgresFact]
    public async Task Clientes_por_cnpj_cpf_e_telefones_com_e_sem_mascara()
    {
        foreach (var termo in new[] { "12.345.678/0001-95", "12345678000195", "12.345.678", "(47) 3322-1100", "4733221100", "98877-6655", "47 98877 6655" })
            Assert.Equal(new HashSet<Guid> { cenario.Omega }, await Clientes(termo));
        foreach (var termo in new[] { "318.442.960-16", "31844296016", "(47) 99654-7781" })
            Assert.Equal(new HashSet<Guid> { cenario.Joao }, await Clientes(termo));
        Assert.Equal(new HashSet<Guid> { cenario.Academia }, await Clientes("38.221.907/0001-53"));
    }

    [PostgresFact]
    public async Task Clientes_por_ie_com_e_sem_mascara()
    {
        Assert.Equal(new HashSet<Guid> { cenario.Omega }, await Clientes("254.887.110"));
        Assert.Equal(new HashSet<Guid> { cenario.Omega }, await Clientes("254887110"));
        Assert.Equal(new HashSet<Guid> { cenario.Omega }, await Clientes("887.110"));
    }

    [PostgresFact]
    public async Task Clientes_termo_vazio_nao_filtra_e_curingas_sao_literais()
    {
        var todos = new HashSet<Guid> { cenario.Omega, cenario.Joao, cenario.Academia };
        Assert.Equal(todos, await Clientes(null));
        Assert.Equal(todos, await Clientes("   "));
        Assert.Empty(await Clientes("100%"));   // sem escape, casaria com o telefone 4733221100
        Assert.Empty(await Clientes("_"));
        Assert.Empty(await Clientes("\\"));
        Assert.Empty(await Clientes("inexistente"));
    }

    [PostgresFact]
    public async Task Produtos_por_nome_descricao_materia_prima_e_categoria()
    {
        Assert.Equal(new HashSet<Guid> { cenario.Caneca }, await Produtos("TÉRMICA"));
        Assert.Equal(new HashSet<Guid> { cenario.Caneca }, await Produtos("tampa rosqueavel"));
        Assert.Equal(new HashSet<Guid> { cenario.Camiseta }, await Produtos("algodao"));
        Assert.Equal(new HashSet<Guid> { cenario.Camiseta }, await Produtos("tinta sublimatica"));
        Assert.Equal(new HashSet<Guid> { cenario.Camiseta }, await Produtos("Sublimática Azul"));
        Assert.Equal(new HashSet<Guid> { cenario.Bone }, await Produtos("bordado"));
        Assert.Equal(new HashSet<Guid> { cenario.Camiseta }, await Produtos("vestuario"));
        Assert.Equal(new HashSet<Guid> { cenario.Caneca, cenario.Camiseta, cenario.Bone }, await Produtos(" "));
        Assert.Empty(await Produtos("100%"));
    }

    [PostgresFact]
    public async Task Orcamentos_por_numero_nas_tres_formas_e_contem_no_numero()
    {
        Assert.Equal(new[] { 124, 300, 1240 }, await Orcamentos("124"));     // 124, 1240 (contém) e R$ 124,00 (nº 300)
        Assert.Equal(new[] { 124 }, await Orcamentos("000124"));
        Assert.Equal(new[] { 124 }, await Orcamentos("#000124"));
        Assert.Equal(new[] { 124 }, await Orcamentos("#124"));
        Assert.Equal(new[] { 300, 301, 302, 303, 304, 305, 306, 307 }, await Orcamentos("30"));
        Assert.Empty(await Orcamentos("#30"));
    }

    [PostgresFact]
    public async Task Orcamentos_por_valor_igual_nas_formas_aceitas()
    {
        Assert.Equal(new[] { 301 }, await Orcamentos("50"));
        Assert.Equal(new[] { 302 }, await Orcamentos("50,5"));
        Assert.Equal(new[] { 302 }, await Orcamentos("50.5"));
        Assert.Equal(new[] { 302 }, await Orcamentos("R$ 50,50"));
        Assert.Equal(new[] { 303 }, await Orcamentos("R$ 1.234,56"));
        Assert.Equal(new[] { 303 }, await Orcamentos("1234,56"));
        Assert.Empty(await Orcamentos("R$ 51"));
    }

    [PostgresFact]
    public async Task Orcamentos_por_data_completa_e_dia_mes()
    {
        Assert.Equal(new[] { 304 }, await Orcamentos("25/11/2026"));
        Assert.Equal(new[] { 305 }, await Orcamentos("25/11/2025"));
        Assert.Equal(new[] { 304, 305 }, await Orcamentos("25/11"));
        Assert.Empty(await Orcamentos("26/11"));
        Assert.Empty(await Orcamentos("31/02/2026"));
    }

    [PostgresFact]
    public async Task Orcamentos_por_status_cliente_e_produto_do_item()
    {
        Assert.Equal(new[] { 306 }, await Orcamentos("aguardando"));
        Assert.Equal(new[] { 306 }, await Orcamentos("Aguardando Retorno"));
        Assert.Equal(new[] { 307 }, await Orcamentos("APROVADO"));
        Assert.Equal(new[] { 124, 300, 301, 302, 303, 304, 305, 1240 }, await Orcamentos("em elaboracao"));
        Assert.Equal(new[] { 304 }, await Orcamentos("caneca termica"));
        Assert.Equal(new[] { 304 }, await Orcamentos("padaria são joão"));
        Assert.Equal(new[] { 124, 1240 }, await Orcamentos("joao martins"));
        Assert.Equal(new[] { 304 }, await Orcamentos("12.345.678/0001-95"));
        Assert.Equal(new[] { 124, 1240 }, await Orcamentos("318.442.960-16"));
        Assert.Equal(new[] { 124, 1240 }, await Orcamentos("31844296016"));
        var todos = await Orcamentos(null);
        Assert.Equal(10, todos.Length);
        Assert.Equal(todos, await Orcamentos("  "));
        Assert.Empty(await Orcamentos("100%"));
    }

    [PostgresFact]
    public async Task Sql_usa_like_escapado_sem_strpos_e_numero_fixo_de_comandos()
    {
        var data = new CapturaSql(); await Orcamentos("25/11/2026", data);
        Assert.DoesNotContain(data.Comandos, c => c.Contains("busca_normalizada")); // data não vira CPF/telefone
        var clientes = new CapturaSql(); await Clientes("(47) 3322-1100", clientes);
        var produtos = new CapturaSql(); await Produtos("tinta", produtos);
        var orcTexto = new CapturaSql(); await Orcamentos("em elaboracao", orcTexto);
        var orcNumero = new CapturaSql(); await Orcamentos("124", orcNumero);
        var orcData = new CapturaSql(); await Orcamentos("25/11", orcData);
        var orcPoucos = new CapturaSql(); await Orcamentos("aprovado", orcPoucos);

        foreach (var (nome, captura) in new[] { ("clientes", clientes), ("produtos", produtos), ("orcamentos/texto", orcTexto),
                     ("orcamentos/numero", orcNumero), ("orcamentos/dia-mes", orcData) })
        {
            var sql = string.Join("\n;\n", captura.Comandos);
            saida.WriteLine($"--- {nome} ---\n{sql}\n");
            Assert.DoesNotContain("strpos", sql, StringComparison.OrdinalIgnoreCase);
        }
        Assert.Contains("LIKE", string.Join(' ', clientes.Comandos));
        Assert.Contains("busca_normalizada", string.Join(' ', produtos.Comandos));
        Assert.Contains("produto_nome_normalizado", string.Join(' ', orcTexto.Comandos));
        Assert.Contains("ESCAPE", string.Join(' ', orcTexto.Comandos));
        // Sem N+1: a quantidade de comandos não depende de quantos orçamentos a pesquisa encontra (8 × 1).
        Assert.Equal(orcTexto.Comandos.Count, orcPoucos.Comandos.Count);
        Assert.Equal(orcTexto.Comandos.Count, orcNumero.Comandos.Count);
    }
}

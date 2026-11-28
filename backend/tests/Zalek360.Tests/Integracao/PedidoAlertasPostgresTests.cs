using System.Data.Common;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Zalek360.Application.Dtos;
using Zalek360.Domain.Entities;
using Zalek360.Domain.Enums;
using Zalek360.Infrastructure.Persistence;
using Zalek360.Infrastructure.Queries;
using Zalek360.Tests.Suporte;

namespace Zalek360.Tests.Integracao;

/// <summary>Item 3: alertas da lista de pedidos, filtro "Com pendência" e indicador do dashboard, com PostgreSQL real.</summary>
public sealed class PedidoAlertasPostgresTests
{
    private sealed class ContadorComandos : DbCommandInterceptor
    {
        public int Total;
        public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
        { Interlocked.Increment(ref Total); return result; }
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        { Interlocked.Increment(ref Total); return ValueTask.FromResult(result); }
    }

    private static async Task<T> Ler<T>(HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, $"HTTP {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<T>(PropostaApiTests.Json))!;
    }

    private static async Task<List<PedidoListaItemDto>> Todos(HttpClient c, string filtro)
    {
        var itens = new List<PedidoListaItemDto>();
        for (var pagina = 1; ; pagina++)
        {
            var lista = await Ler<ListaComContagemDto<PedidoListaItemDto>>(await c.GetAsync($"/api/pedidos?tamanhoPagina=100&pagina={pagina}{filtro}"));
            itens.AddRange(lista.Itens);
            if (pagina >= lista.TotalPaginas) return itens;
        }
    }

    /// <summary>Cria orçamento aprovado + pedido na data informada (o prazo é calculado pelo domínio a partir dela).</summary>
    private static Pedido NovoPedido(ZalekDbContext db, int numero, DateOnly data, DateTime agora, Guid usuario, Guid cliente, Guid produto)
    {
        var o = Orcamento.Criar(numero, cliente, usuario, data, Dados.Comercial(data.AddDays(15)), [Dados.Item(produto, 2, 40, 0)], agora, usuario);
        var p = EstoqueVendasApiTests.Pedido(o, numero, data, agora, usuario);
        db.AddRange(o, p);
        return p;
    }

    [PostgresFact]
    public async Task Lista_sinaliza_ficha_falta_e_prazo_filtra_pendencias_e_dashboard_conta_sem_N_mais_1()
    {
        var admin = Environment.GetEnvironmentVariable("ZALEK_TEST_POSTGRES")!;
        var nome = "alertas_test_" + Guid.NewGuid().ToString("N");
        await using var conexao = new NpgsqlConnection(admin); await conexao.OpenAsync();
        await using (var cmd = new NpgsqlCommand($"CREATE DATABASE {nome}", conexao) { CommandTimeout = 120 }) await cmd.ExecuteNonQueryAsync();
        try
        {
            var cs = new NpgsqlConnectionStringBuilder(admin) { Database = nome }.ConnectionString;
            await using (var db = new ZalekDbContext(new DbContextOptionsBuilder<ZalekDbContext>().UseNpgsql(cs).Options)) await db.Database.MigrateAsync();
            await using var f = new ApiPdfFactory(postgres: cs);
            await f.PrepararSeedAsync();
            using var c = await PropostaApiTests.Login(f, "gestao@zalekpersonalizados.com.br");
            var hoje = f.Relogio.HojeLocal; var agora = f.Relogio.AgoraUtc;

            Guid semFicha, comFalta, semAlerta, vencido, entregue, cancelado, legado, semReserva = Guid.Empty;
            using (var scope = f.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ZalekDbContext>();
                var u = await db.Usuarios.FirstAsync(); var cliente = await db.Clientes.FirstAsync(); var produto = await db.Produtos.FirstAsync();
                var tecido = MateriaPrima.Criar("Tecido azul alertas", "un", 2, 0);
                var linha = MateriaPrima.Criar("Linha branca alertas", "un", 1500, 0);
                var botao = MateriaPrima.Criar("Botão alertas", "un", 10, 0);
                db.AddRange(tecido, linha, botao);

                var a = NovoPedido(db, 9801, hoje, agora, u.Id, cliente.Id, produto.Id);
                db.Add(PendenciaFichaTecnicaPedido.Criar(a.Id, produto.Id, 2, agora));

                var b = NovoPedido(db, 9802, hoje, agora, u.Id, cliente.Id, produto.Id);
                db.Add(ReservaMateriaPrimaPedido.Criar(b.Id, tecido.Id, 5, agora, 2));          // faltam 3
                db.Add(ReservaMateriaPrimaPedido.Criar(b.Id, linha.Id, 2700, agora, 1500));     // faltam 1.200
                db.Add(ReservaMateriaPrimaPedido.Criar(b.Id, botao.Id, 4, agora, 4));           // completa: não falta
                var liberada = ReservaMateriaPrimaPedido.Criar(b.Id, botao.Id, 50, agora, 0);   // liberada: não conta
                liberada.DefinirSituacao(SituacaoReservaMaterial.Liberada); db.Add(liberada);

                var cOk = NovoPedido(db, 9803, hoje, agora, u.Id, cliente.Id, produto.Id);
                var resolvida = PendenciaFichaTecnicaPedido.Criar(cOk.Id, produto.Id, 2, agora); resolvida.Resolver(agora); db.Add(resolvida);
                db.Add(ReservaMateriaPrimaPedido.Criar(cOk.Id, botao.Id, 2, agora, 2));

                var antigo = hoje.AddDays(-60);
                var d = NovoPedido(db, 9804, antigo, agora, u.Id, cliente.Id, produto.Id);
                db.Add(ReservaMateriaPrimaPedido.Criar(d.Id, botao.Id, 1, agora, 1));           // completa: só o prazo sinaliza

                // Aberto sem nenhuma reserva ativa e sem pendência de ficha: materiais ainda não definidos.
                var sr = NovoPedido(db, 9808, hoje, agora, u.Id, cliente.Id, produto.Id);

                var e = NovoPedido(db, 9805, antigo, agora, u.Id, cliente.Id, produto.Id);
                foreach (var s in new[] { SituacaoPedido.EmProducao, SituacaoPedido.Pronto, SituacaoPedido.NotaFiscalEmitida, SituacaoPedido.Entregue }) e.AtualizarSituacao(s, null, agora, u.Id);
                db.Add(PendenciaFichaTecnicaPedido.Criar(e.Id, produto.Id, 2, agora));
                db.Add(ReservaMateriaPrimaPedido.Criar(e.Id, tecido.Id, 9, agora, 0));

                var g = NovoPedido(db, 9806, antigo, agora, u.Id, cliente.Id, produto.Id);
                g.AtualizarSituacao(SituacaoPedido.Cancelado, "Cliente desistiu", agora, u.Id);
                db.Add(PendenciaFichaTecnicaPedido.Criar(g.Id, produto.Id, 2, agora));
                db.Add(ReservaMateriaPrimaPedido.Criar(g.Id, tecido.Id, 9, agora, 0));

                // Legado sem controle de materiais: o detalhe não aponta pendência de ficha/material, então a lista também não.
                var h = NovoPedido(db, 9807, hoje, agora, u.Id, cliente.Id, produto.Id);
                db.Add(PendenciaFichaTecnicaPedido.Criar(h.Id, produto.Id, 2, agora));
                db.Add(ReservaMateriaPrimaPedido.Criar(h.Id, tecido.Id, 9, agora, 0));

                await db.SaveChangesAsync();
                await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE pedidos SET controle_materiais = false WHERE id = {h.Id}");
                Assert.True(a.PrazoEntrega >= hoje && d.PrazoEntrega < hoje);
                (semFicha, comFalta, semAlerta, vencido, entregue, cancelado, legado) = (a.Id, b.Id, cOk.Id, d.Id, e.Id, g.Id, h.Id);
                semReserva = sr.Id;
            }

            var todos = (await Todos(c, "")).ToDictionary(x => x.Id);
            var ficha = todos[semFicha].Alertas;
            Assert.True(ficha.SemFichaTecnica); Assert.False(ficha.FaltaMaterial || ficha.PrazoVencido); Assert.Empty(ficha.MateriaisEmFalta);
            var falta = todos[comFalta].Alertas;
            Assert.False(falta.SemFichaTecnica); Assert.True(falta.FaltaMaterial); Assert.False(falta.PrazoVencido);
            Assert.Equal(["Linha branca alertas (faltam 1.200 un)", "Tecido azul alertas (faltam 3 un)"], falta.MateriaisEmFalta);
            var nenhum = todos[semAlerta].Alertas;
            Assert.False(nenhum.SemFichaTecnica || nenhum.FaltaMaterial || nenhum.PrazoVencido); Assert.Empty(nenhum.MateriaisEmFalta);
            var prazo = todos[vencido].Alertas;
            Assert.True(prazo.PrazoVencido); Assert.False(prazo.SemFichaTecnica || prazo.FaltaMaterial);
            var naoDefinidos = todos[semReserva].Alertas;
            Assert.True(naoDefinidos.FaltaMaterial); Assert.False(naoDefinidos.SemFichaTecnica || naoDefinidos.PrazoVencido);
            Assert.Equal(["Materiais ainda não definidos"], naoDefinidos.MateriaisEmFalta);
            foreach (var fechado in new[] { entregue, cancelado, legado })
            {
                var al = todos[fechado].Alertas;
                Assert.False(al.SemFichaTecnica || al.FaltaMaterial || al.PrazoVencido); Assert.Empty(al.MateriaisEmFalta);
            }

            var com = await Ler<ListaComContagemDto<PedidoListaItemDto>>(await c.GetAsync("/api/pedidos?comPendencia=true&tamanhoPagina=100"));
            var idsCom = (await Todos(c, "&comPendencia=true")).Select(x => x.Id).ToHashSet();
            Assert.Subset(idsCom, new HashSet<Guid> { semFicha, comFalta, vencido, semReserva });
            Assert.DoesNotContain(semAlerta, idsCom); Assert.DoesNotContain(entregue, idsCom); Assert.DoesNotContain(cancelado, idsCom);
            Assert.DoesNotContain(legado, idsCom);
            Assert.Equal(0, com.ContagemPorSituacao["Entregue"]); Assert.Equal(0, com.ContagemPorSituacao["Cancelado"]);
            Assert.Equal(com.Total, com.ContagemPorSituacao["Todos"]);
            var idsSem = (await Todos(c, "&comPendencia=false")).Select(x => x.Id).ToHashSet();
            Assert.Subset(idsSem, new HashSet<Guid> { semAlerta, entregue, cancelado });
            Assert.Empty(idsSem.Intersect(idsCom));
            Assert.Equal(todos.Count, idsSem.Count + idsCom.Count);
            var abertosCom = await Ler<ListaComContagemDto<PedidoListaItemDto>>(await c.GetAsync("/api/pedidos?comPendencia=true&status=Aberto&tamanhoPagina=100"));
            Assert.All(abertosCom.Itens, x => Assert.Equal(SituacaoPedido.Aberto, x.Situacao));

            var dashboard = await Ler<DashboardDto>(await c.GetAsync("/api/dashboard"));
            Assert.Equal(com.Total, dashboard.Indicadores.PedidosComPendencia);

            // Prazo vencido usa a data local do fuso do sistema (America/Sao_Paulo, UTC−3), não a data UTC.
            var prazoOk = todos[semAlerta].PrazoEntrega;
            var diaSeguinteUtc = prazoOk.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            f.Relogio.Agora = diaSeguinteUtc.AddHours(2);   // 23h do dia do prazo em São Paulo
            Assert.False((await Todos(c, "")).Single(x => x.Id == semAlerta).Alertas.PrazoVencido);
            f.Relogio.Agora = diaSeguinteUtc.AddHours(4);   // 1h do dia seguinte em São Paulo
            Assert.True((await Todos(c, "")).Single(x => x.Id == semAlerta).Alertas.PrazoVencido);
            Assert.Contains(semAlerta, (await Todos(c, "&comPendencia=true")).Select(x => x.Id));
            f.Relogio.Agora = agora;

            // Sem N+1: o número de comandos SQL da lista não cresce com a quantidade de pedidos sinalizados nem de materiais em falta.
            var relogio = new RelogioFixo { Agora = agora };
            async Task<int> ContarComandos()
            {
                var contador = new ContadorComandos();
                await using var db = new ZalekDbContext(new DbContextOptionsBuilder<ZalekDbContext>().UseNpgsql(cs).AddInterceptors(contador).Options);
                await new PedidoQueries(db, relogio).ListarAsync(new PedidoFiltro(null, null, null, null, null, 1, 100, ComPendencia: true), CancellationToken.None);
                return contador.Total;
            }
            var antes = await ContarComandos();
            using (var scope = f.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ZalekDbContext>();
                var u = await db.Usuarios.FirstAsync(); var cliente = await db.Clientes.FirstAsync(); var produto = await db.Produtos.FirstAsync();
                var materiais = Enumerable.Range(1, 3).Select(i => MateriaPrima.Criar($"Material extra alertas {i}", "un", 0, 0)).ToList();
                db.AddRange(materiais);
                for (var i = 0; i < 8; i++)
                {
                    var p = NovoPedido(db, 9810 + i, hoje, agora, u.Id, cliente.Id, produto.Id);
                    db.Add(PendenciaFichaTecnicaPedido.Criar(p.Id, produto.Id, 2, agora));
                    foreach (var m in materiais) db.Add(ReservaMateriaPrimaPedido.Criar(p.Id, m.Id, 3, agora, 0));
                }
                await db.SaveChangesAsync();
            }
            var depois = await ContarComandos();
            Assert.Equal(3, antes);   // contagem por situação + total + página (com alertas)
            Assert.Equal(antes, depois);
        }
        finally
        {
            await using var cmd = new NpgsqlCommand($"DROP DATABASE {nome} WITH (FORCE)", conexao) { CommandTimeout = 120 };
            await cmd.ExecuteNonQueryAsync();
        }
    }
}

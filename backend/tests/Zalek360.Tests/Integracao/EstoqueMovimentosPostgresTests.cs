using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zalek360.Application.Dtos;
using Zalek360.Domain.Entities;
using Zalek360.Infrastructure.Persistence;

namespace Zalek360.Tests.Integracao;

/// <summary>Item 10: GET /api/estoque/movimentos (aba "Movimentações"), paginado e mais recente primeiro, com PostgreSQL real.</summary>
public sealed class EstoqueMovimentosPostgresTests
{
    private static async Task<T> Ler<T>(HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, $"HTTP {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync()}");
        return (await r.Content.ReadFromJsonAsync<T>(PropostaApiTests.Json))!;
    }

    [PostgresFact]
    public async Task Movimentos_de_todas_as_materias_sao_paginados_mais_recentes_primeiro_e_filtram_por_materia()
    {
        var admin = Environment.GetEnvironmentVariable("ZALEK_TEST_POSTGRES")!;
        var nome = "movimentos_test_" + Guid.NewGuid().ToString("N");
        await using var conexao = new NpgsqlConnection(admin); await conexao.OpenAsync();
        await using (var cmd = new NpgsqlCommand($"CREATE DATABASE {nome}", conexao) { CommandTimeout = 120 }) await cmd.ExecuteNonQueryAsync();
        try
        {
            var cs = new NpgsqlConnectionStringBuilder(admin) { Database = nome }.ConnectionString;
            await using (var db = new ZalekDbContext(new DbContextOptionsBuilder<ZalekDbContext>().UseNpgsql(cs).Options)) await db.Database.MigrateAsync();
            await using var f = new ApiPdfFactory(postgres: cs);
            await f.PrepararSeedAsync();

            using (var anonimo = f.CreateClient())
                Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync("/api/estoque/movimentos")).StatusCode);

            // Logins antes de avançar o relógio fixo: o token é emitido com o instante do relógio de teste.
            using var c = await PropostaApiTests.Login(f, "gestao@zalekpersonalizados.com.br");
            using var administrador = await PropostaApiTests.Login(f, "admin@zalekpersonalizados.com.br");
            f.Relogio.Avancar(TimeSpan.FromMinutes(1));
            var a = await Ler<MateriaPrimaDto>(await c.PostAsJsonAsync("/api/estoque/materias-primas", new MateriaPrimaRequest("Tecido movimentos", "un", 5, 0)));
            f.Relogio.Avancar(TimeSpan.FromMinutes(1));
            var b = await Ler<MateriaPrimaDto>(await c.PostAsJsonAsync("/api/estoque/materias-primas", new MateriaPrimaRequest("Linha movimentos", "un", 3, 0)));
            f.Relogio.Avancar(TimeSpan.FromMinutes(1));
            await Ler<MateriaPrimaDto>(await c.PutAsJsonAsync($"/api/estoque/materias-primas/{a.Id}", new MateriaPrimaRequest("Tecido movimentos", "un", 8, 0)));
            f.Relogio.Avancar(TimeSpan.FromMinutes(1));
            var compra = await Ler<CompraMateriaPrimaDto>(await c.PostAsJsonAsync("/api/estoque/compras", new CompraMateriaPrimaRequest(b.Id, 4, null, f.Relogio.HojeLocal)));
            await Ler<CompraMateriaPrimaDto>(await c.PatchAsJsonAsync($"/api/estoque/compras/{compra.Id}/situacao", new SituacaoCompraRequest(SituacaoCompraMateriaPrima.Recebida)));

            var primeira = await Ler<PaginaResultado<MovimentoMateriaPrimaDto>>(await c.GetAsync("/api/estoque/movimentos?pagina=1&tamanhoPagina=2"));
            Assert.Equal(1, primeira.Pagina); Assert.Equal(2, primeira.TamanhoPagina); Assert.Equal(2, primeira.Itens.Count);
            Assert.True(primeira.Total >= 4);
            Assert.Equal((b.Id, TipoMovimentoMateriaPrima.EntradaCompra, 4m, "Entrada de compra"),
                (primeira.Itens[0].MateriaPrimaId, primeira.Itens[0].Tipo, primeira.Itens[0].Variacao, primeira.Itens[0].TipoDescricao));
            Assert.Equal("Linha movimentos", primeira.Itens[0].MateriaPrimaNome); Assert.Equal(7, primeira.Itens[0].SaldoFisicoApos);
            Assert.Equal((a.Id, TipoMovimentoMateriaPrima.Ajuste, 3m), (primeira.Itens[1].MateriaPrimaId, primeira.Itens[1].Tipo, primeira.Itens[1].Variacao));

            var segunda = await Ler<PaginaResultado<MovimentoMateriaPrimaDto>>(await c.GetAsync("/api/estoque/movimentos?pagina=2&tamanhoPagina=2"));
            Assert.Equal(primeira.Total, segunda.Total);
            Assert.Empty(segunda.Itens.Select(x => x.Id).Intersect(primeira.Itens.Select(x => x.Id)));
            Assert.Equal(b.Id, segunda.Itens[0].MateriaPrimaId); Assert.Equal(3, segunda.Itens[0].Variacao);
            Assert.Equal(a.Id, segunda.Itens[1].MateriaPrimaId); Assert.Equal(5, segunda.Itens[1].Variacao);

            var todos = await Ler<PaginaResultado<MovimentoMateriaPrimaDto>>(await c.GetAsync("/api/estoque/movimentos?tamanhoPagina=100"));
            Assert.Equal(todos.Itens.OrderByDescending(x => x.CriadoEm).Select(x => x.CriadoEm), todos.Itens.Select(x => x.CriadoEm));
            Assert.Equal(Math.Min(100, todos.Total), todos.Itens.Count);

            var doTecido = await Ler<PaginaResultado<MovimentoMateriaPrimaDto>>(await administrador.GetAsync($"/api/estoque/movimentos?materiaPrimaId={a.Id}"));
            Assert.Equal(2, doTecido.Total); Assert.Equal(20, doTecido.TamanhoPagina);
            Assert.All(doTecido.Itens, x => Assert.Equal(a.Id, x.MateriaPrimaId));
            Assert.Equal(new decimal[] { 3, 5 }, doTecido.Itens.Select(x => x.Variacao).ToArray());

            var limitado = await Ler<PaginaResultado<MovimentoMateriaPrimaDto>>(await c.GetAsync("/api/estoque/movimentos?pagina=0&tamanhoPagina=1000"));
            Assert.Equal(1, limitado.Pagina); Assert.Equal(100, limitado.TamanhoPagina);
            var alem = await Ler<PaginaResultado<MovimentoMateriaPrimaDto>>(await c.GetAsync("/api/estoque/movimentos?pagina=999&tamanhoPagina=2"));
            Assert.Empty(alem.Itens); Assert.Equal(primeira.Total, alem.Total);

            var inexistente = await c.GetAsync($"/api/estoque/movimentos?materiaPrimaId={Guid.NewGuid()}");
            Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        }
        finally
        {
            await using var cmd = new NpgsqlCommand($"DROP DATABASE {nome} WITH (FORCE)", conexao) { CommandTimeout = 120 };
            await cmd.ExecuteNonQueryAsync();
        }
    }
}

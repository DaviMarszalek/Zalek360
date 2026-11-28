using System.Globalization;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Zalek360.Application.Common;
using Zalek360.Application.Dtos;
using Zalek360.Application.Interfaces;
using Zalek360.Domain.Common;
using Zalek360.Domain.Entities;
using Zalek360.Domain.Enums;
using Zalek360.Infrastructure.Persistence;

namespace Zalek360.Infrastructure.Queries;

internal sealed class PedidoQueries : IPedidoQueries
{
    private readonly ZalekDbContext _db;

    private readonly IClock _clock;
    public PedidoQueries(ZalekDbContext db, IClock clock) { _db = db; _clock = clock; }

    /// <summary>
    /// Pedido em andamento (nem entregue nem cancelado) com ao menos um alerta da lista: pendência de ficha técnica
    /// não resolvida, reserva com quantidade pendente (mesma regra de "falta" da aba de materiais) ou prazo anterior a
    /// <paramref name="hoje"/> (data local do fuso do sistema). Usado no filtro "Com pendência" e no indicador do dashboard.
    /// Ficha e falta só valem com controle de materiais ativo, como no detalhe do pedido (pedidos legados não sinalizam).
    /// </summary>
    internal static Expression<Func<Pedido, bool>> TemPendencia(ZalekDbContext db, DateOnly hoje) =>
        p => p.Situacao != SituacaoPedido.Entregue && p.Situacao != SituacaoPedido.Cancelado
             && (p.PrazoEntrega < hoje
                 || p.ControleMateriais && db.PendenciasFichaTecnicaPedido.Any(x => x.PedidoId == p.Id && x.ResolvidaEm == null)
                 || p.ControleMateriais && db.ReservasMateriasPrimasPedido.Any(x => x.PedidoId == p.Id && x.Situacao == SituacaoReservaMaterial.Reservada
                                                                                && x.QuantidadeReservada < x.Quantidade)
                 // Aberto sem nenhuma reserva ativa: o detalhe acusa e a produção é bloqueada ("materiais ainda não definidos").
                 || p.ControleMateriais && p.Situacao == SituacaoPedido.Aberto
                    && !db.ReservasMateriasPrimasPedido.Any(x => x.PedidoId == p.Id && x.Situacao == SituacaoReservaMaterial.Reservada));

    private static Expression<Func<T, bool>> Negar<T>(Expression<Func<T, bool>> condicao) =>
        Expression.Lambda<Func<T, bool>>(Expression.Not(condicao.Body), condicao.Parameters);

    /// <summary>"Nome (faltam 1.200 un)", com separador de milhar pt-BR sem depender da cultura do servidor.</summary>
    internal static string TextoFalta(string nome, string unidade, decimal falta) =>
        $"{nome} ({(falta == 1 ? "falta" : "faltam")} {falta.ToString("#,0", CultureInfo.InvariantCulture).Replace(",", ".")} {unidade})";

    public async Task<IReadOnlyList<PendenciaEstoquePedidoDto>> ListarPendenciasMateriaisAsync(CancellationToken ct)
    {
        var linhas = await _db.Pedidos.AsNoTracking().Where(p => p.ControleMateriais && p.Situacao == SituacaoPedido.Aberto)
            .Select(p => new {
                p.Id, p.Numero, p.PrazoEntrega,
                FaltaFicha = _db.PendenciasFichaTecnicaPedido.Any(x => x.PedidoId == p.Id && x.ResolvidaEm == null),
                FaltaSaldo = _db.ReservasMateriasPrimasPedido.Any(x => x.PedidoId == p.Id && x.Situacao == SituacaoReservaMaterial.Reservada && x.QuantidadeReservada < x.Quantidade),
                Inativo = _db.ReservasMateriasPrimasPedido.Any(x => x.PedidoId == p.Id && x.Situacao == SituacaoReservaMaterial.Reservada && !x.MateriaPrima.Ativo),
                SemReserva = !_db.ReservasMateriasPrimasPedido.Any(x => x.PedidoId == p.Id && x.Situacao == SituacaoReservaMaterial.Reservada)
            }).Where(x => x.FaltaFicha || x.FaltaSaldo || x.Inativo || x.SemReserva).OrderBy(x => x.PrazoEntrega).ThenBy(x => x.Numero).ToListAsync(ct);
        return linhas.Select(x => new PendenciaEstoquePedidoDto(x.Id, x.Numero, x.PrazoEntrega,
            string.Join("; ", new[] { x.FaltaFicha ? "Ficha técnica ausente" : null, x.FaltaSaldo ? "Saldo insuficiente" : null,
                x.Inativo ? "Material inativo" : null, x.SemReserva && !x.FaltaFicha ? "Materiais ainda não definidos" : null }.Where(s => s is not null)))).ToList();
    }

    public async Task<ListaComContagemDto<PedidoListaItemDto>> ListarAsync(PedidoFiltro filtro, CancellationToken ct)
    {
        if (!Enum.IsDefined(filtro.DataReferencia) || filtro.De > filtro.Ate || filtro.Ate == DateOnly.MaxValue)
            throw new ValidacaoException(CodigosErro.Validacao, "Informe um período válido; a data final deve ser igual ou posterior à inicial.", new Dictionary<string, string[]> { ["periodo"] = ["Revise as datas e a referência do período."] });
        var (pagina, tamanho) = Paginacao.Normalizar(filtro.Pagina, filtro.TamanhoPagina);
        var consulta = _db.Pedidos.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(filtro.Busca))
        {
            var numero = Projecoes.NumeroDaBusca(filtro.Busca);
            var termo = TextoBusca.Normalizar(filtro.Busca);
            var digitos = TextoBusca.SomenteDigitos(filtro.Busca);
            consulta = numero is { } n
                // "#000057" encontra o pedido; "#000124" encontra o pedido gerado pelo orçamento 124.
                ? consulta.Where(p => p.Numero == n || p.OrcamentoOrigem!.Numero == n || p.Cliente!.BuscaNormalizada.Contains(digitos))
                : consulta.Where(p => p.Cliente!.BuscaNormalizada.Contains(termo));
        }
        if (filtro.ResponsavelId is { } responsavel) consulta = consulta.Where(p => p.ResponsavelId == responsavel);
        if (filtro.ClienteId is { } clienteId) consulta = consulta.Where(p => p.ClienteId == clienteId);
        if (filtro.DataReferencia == DataReferenciaPedido.Entrega)
        {
            consulta = consulta.Where(p => p.Situacao == SituacaoPedido.Entregue && p.EntregueEm != null);
            if (filtro.De is { } de) { var inicio = _clock.InicioDoDiaLocalEmUtc(de); consulta = consulta.Where(p => p.EntregueEm >= inicio); }
            if (filtro.Ate is { } ate) { var fim = _clock.InicioDoDiaLocalEmUtc(ate.AddDays(1)); consulta = consulta.Where(p => p.EntregueEm < fim); }
        }
        else
        {
            if (filtro.De is { } de) consulta = consulta.Where(p => p.DataPedido >= de);
            if (filtro.Ate is { } ate) consulta = consulta.Where(p => p.DataPedido <= ate);
        }
        var hoje = _clock.HojeLocal;
        if (filtro.ComPendencia is { } comPendencia)
            consulta = consulta.Where(comPendencia ? TemPendencia(_db, hoje) : Negar(TemPendencia(_db, hoje)));

        var contagens = await consulta.GroupBy(p => p.Situacao).Select(g => new { g.Key, Total = g.Count() }).ToListAsync(ct);
        var contagemPorSituacao = Enum.GetValues<SituacaoPedido>().ToDictionary(
            s => s.ToString(), s => contagens.FirstOrDefault(c => c.Key == s)?.Total ?? 0);
        contagemPorSituacao["Todos"] = contagens.Sum(c => c.Total);

        if (filtro.Situacao is { } situacao) consulta = consulta.Where(p => p.Situacao == situacao);
        var total = await consulta.CountAsync(ct);
        var linhas = await consulta
            .OrderByDescending(p => p.Numero)
            .Skip((pagina - 1) * tamanho)
            .Take(tamanho)
            .Select(p => new
            {
                p.Id, p.Numero, p.OrcamentoOrigemId, OrcamentoNumero = p.OrcamentoOrigem!.Numero, p.ClienteId,
                ClienteTipo = p.Cliente!.TipoPessoa, ClienteRazao = p.Cliente.NomeRazaoSocial, ClienteFantasia = p.Cliente.NomeFantasia,
                p.DataPedido, p.ValorTotal, p.PrazoEntrega, p.ResponsavelId, Responsavel = p.Responsavel!.Nome, p.Situacao, p.CriadoEm, p.ControleMateriais,
                // Alertas no mesmo comando SQL da página (subconsulta EXISTS + coleção correlacionada): sem N+1.
                SemFicha = _db.PendenciasFichaTecnicaPedido.Any(x => x.PedidoId == p.Id && x.ResolvidaEm == null),
                SemReserva = !_db.ReservasMateriasPrimasPedido.Any(x => x.PedidoId == p.Id && x.Situacao == SituacaoReservaMaterial.Reservada),
                Faltas = _db.ReservasMateriasPrimasPedido
                    .Where(x => x.PedidoId == p.Id && x.Situacao == SituacaoReservaMaterial.Reservada && x.QuantidadeReservada < x.Quantidade)
                    .Select(x => new { x.MateriaPrima.Nome, x.MateriaPrima.Unidade, x.Quantidade, x.QuantidadeReservada })
                    .ToList()
            })
            .ToListAsync(ct);

        var itens = linhas.Select(p =>
        {
            var emAndamento = p.Situacao is not (SituacaoPedido.Entregue or SituacaoPedido.Cancelado);
            // Diferença calculada em memória: o SQLite dos testes não soma/subtrai decimal no banco.
            // Pedido legado (sem controle de materiais): o detalhe não aponta pendência de materiais/ficha; a lista também não.
            var faltas = !p.ControleMateriais ? new List<string>() : p.Faltas.OrderBy(x => TextoBusca.Normalizar(x.Nome), StringComparer.Ordinal)
                .Select(x => TextoFalta(x.Nome, x.Unidade, x.Quantidade - x.QuantidadeReservada)).ToList();
            // Mesmo critério de Estoque > pendências: sem reserva e sem pendência de ficha = materiais não definidos.
            if (p.ControleMateriais && p.Situacao == SituacaoPedido.Aberto && p.SemReserva && !p.SemFicha)
                faltas.Add("Materiais ainda não definidos");
            var alertas = emAndamento
                ? new AlertasPedidoDto(p.ControleMateriais && p.SemFicha, faltas.Count > 0, faltas, p.PrazoEntrega < hoje)
                : AlertasPedidoDto.Nenhum;
            return new PedidoListaItemDto(
                p.Id, p.Numero, p.OrcamentoOrigemId, p.OrcamentoNumero, p.ClienteId,
                Projecoes.NomeCliente(p.ClienteTipo, p.ClienteRazao, p.ClienteFantasia), p.DataPedido, p.ValorTotal, p.PrazoEntrega,
                p.ResponsavelId, p.Responsavel, p.Situacao, p.CriadoEm, alertas);
        }).ToList();
        var totalPaginas = Math.Max(1, (int)Math.Ceiling(total / (double)tamanho));
        return new ListaComContagemDto<PedidoListaItemDto>(itens, total, pagina, tamanho, totalPaginas, contagemPorSituacao);
    }

    public async Task<PedidoDetalheDto> ObterDetalheAsync(Guid id, CancellationToken ct)
    {
        var p = await _db.Pedidos.AsNoTracking()
                    .Include(x => x.Cliente)
                    .Include(x => x.Responsavel)
                    .Include(x => x.Itens).ThenInclude(i => i.Anexos)
                    .Include(x => x.OrcamentoOrigem).ThenInclude(o => o!.Decisao).ThenInclude(d => d!.RegistradoPor)
                    .AsSplitQuery()
                    .FirstOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new NaoEncontradoException("Pedido");

        var origem = p.OrcamentoOrigem!;
        var decisao = origem.Decisao;
        var itens = p.Itens.OrderBy(i => i.Ordem).Select(Projecoes.Item).ToList();
        return new PedidoDetalheDto(
            p.Id, p.Numero, p.Situacao, Projecoes.Card(p.Cliente!),
            new OrigemPedidoDto(origem.Id, origem.Numero, origem.Validade, decisao?.DataHora, decisao?.MeioContato, decisao?.RegistradoPor?.Nome),
            p.DataPedido, p.CriadoEm, p.PrazoEntrega, p.PrazoEstimadoDiasUteis, p.CondicaoPagamento, p.ObservacoesComerciais,
            p.ObservacaoDecisao, p.ResponsavelId, p.Responsavel?.Nome ?? "—", itens,
            new ResumoFinanceiroDto(itens.Count, itens.Sum(i => i.Quantidade), p.SubtotalProdutos, p.ValorPersonalizacao, p.Desconto, p.ValorTotal),
            p.ProximaSituacao, p.PodeCancelar, p.EntregueEm, p.CanceladoEm, p.MotivoCancelamento, p.Versao,
            p.NumeroNotaFiscal, p.DataEmissaoNotaFiscal);
    }

    public async Task<IReadOnlyList<HistoricoEventoDto>> ObterHistoricoAsync(Guid id, CancellationToken ct)
    {
        if (!await _db.Pedidos.AnyAsync(p => p.Id == id, ct)) throw new NaoEncontradoException("Pedido");
        var consulta = _db.HistoricoEventos.AsNoTracking()
            .Where(h => h.Escopo == EscopoHistorico.Pedido && h.PedidoId == id)
            .OrderBy(h => h.OcorridoEm).ThenBy(h => h.RegistradoEm);
        return await Projecoes.HistoricoAsync(_db, consulta, crescente: true, ct);
    }
}

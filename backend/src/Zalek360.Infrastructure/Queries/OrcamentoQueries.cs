using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Zalek360.Application.Common;
using Zalek360.Application.Dtos;
using Zalek360.Application.Interfaces;
using Zalek360.Domain.Common;
using Zalek360.Domain.Entities;
using Zalek360.Domain.Enums;
using Zalek360.Domain.Services;
using Zalek360.Infrastructure.Persistence;

namespace Zalek360.Infrastructure.Queries;

internal sealed class OrcamentoQueries : IOrcamentoQueries
{
    private readonly ZalekDbContext _db;
    private readonly IClock _clock;

    public OrcamentoQueries(ZalekDbContext db, IClock clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<ListaComContagemDto<OrcamentoListaItemDto>> ListarAsync(OrcamentoFiltro filtro, CancellationToken ct)
    {
        var (pagina, tamanho) = Paginacao.Normalizar(filtro.Pagina, filtro.TamanhoPagina);
        var consulta = AplicarFiltros(_db.Orcamentos.AsNoTracking(), filtro);

        // Contagem por situação respeitando os demais filtros (abas da lista).
        var contagens = await consulta.GroupBy(o => o.Situacao).Select(g => new { g.Key, Total = g.Count() }).ToListAsync(ct);
        var contagemPorSituacao = Enum.GetValues<SituacaoOrcamento>().ToDictionary(
            s => s.ToString(), s => contagens.FirstOrDefault(c => c.Key == s)?.Total ?? 0);
        contagemPorSituacao["Todos"] = contagens.Sum(c => c.Total);

        if (filtro.Situacao is { } situacao) consulta = consulta.Where(o => o.Situacao == situacao);
        var total = await consulta.CountAsync(ct);
        var itens = await Linhas(consulta.OrderByDescending(o => o.Numero).Skip((pagina - 1) * tamanho).Take(tamanho), ct);

        var totalPaginas = Math.Max(1, (int)Math.Ceiling(total / (double)tamanho));
        return new ListaComContagemDto<OrcamentoListaItemDto>(itens, total, pagina, tamanho, totalPaginas, contagemPorSituacao);
    }

    internal static async Task<List<OrcamentoListaItemDto>> Linhas(IQueryable<Orcamento> consulta, CancellationToken ct)
    {
        var linhas = await consulta
            .Select(o => new
            {
                o.Id, o.Numero, o.ClienteId, o.DataOrcamento, o.Validade, o.ValorTotal, o.ResponsavelId, o.Situacao,
                Itens = o.Itens.Count(),
                ClienteTipo = o.Cliente!.TipoPessoa,
                ClienteRazao = o.Cliente.NomeRazaoSocial,
                ClienteFantasia = o.Cliente.NomeFantasia,
                Responsavel = o.Responsavel!.Nome
            })
            .ToListAsync(ct);
        return linhas.Select(o => new OrcamentoListaItemDto(
            o.Id, o.Numero, o.ClienteId, Projecoes.NomeCliente(o.ClienteTipo, o.ClienteRazao, o.ClienteFantasia),
            o.DataOrcamento, o.Validade, o.Itens, o.ValorTotal, o.ResponsavelId, o.Responsavel, o.Situacao)).ToList();
    }

    private static IQueryable<Orcamento> AplicarFiltros(IQueryable<Orcamento> consulta, OrcamentoFiltro filtro)
    {
        if (InterpretadorBusca.Interpretar(filtro.Busca) is { } busca)
            consulta = consulta.Where(FiltroBusca(busca));
        if (filtro.ResponsavelId is { } responsavel) consulta = consulta.Where(o => o.ResponsavelId == responsavel);
        if (filtro.ClienteId is { } cliente) consulta = consulta.Where(o => o.ClienteId == cliente);
        if (filtro.De is { } de) consulta = consulta.Where(o => o.DataOrcamento >= de);
        if (filtro.Ate is { } ate) consulta = consulta.Where(o => o.DataOrcamento <= ate);
        return consulta;
    }

    /// <summary>
    /// Item 6 — alternativas combinadas com OU. Termo numérico (dígitos com máscara, <c>R$</c>, data): número que contém
    /// os dígitos (ou exato com <c>#</c>/zeros à esquerda), valor total igual, data de criação (completa ou dia/mês) e,
    /// a partir de 8 dígitos, CPF/CNPJ ou telefone do cliente. Demais termos: cliente, produto dos itens e situação.
    /// </summary>
    internal static Expression<Func<Orcamento, bool>> FiltroBusca(AlternativasBusca busca)
    {
        var alternativas = new List<Expression<Func<Orcamento, bool>>>();
        if (busca.NumeroExato is { } exato) alternativas.Add(o => o.Numero == exato);
        if (busca.NumeroContem is { } contem)
        {
            var padraoNumero = Pesquisa.Contem(contem);
            alternativas.Add(o => EF.Functions.Like(o.Numero.ToString(), padraoNumero, Pesquisa.Escape));
        }
        if (busca.Valor is { } valor) alternativas.Add(o => o.ValorTotal == valor);
        if (busca.Data is { } data) alternativas.Add(o => o.DataOrcamento == data);
        if (busca.DiaMes is { } diaMes)
        {
            var (dia, mes) = diaMes;
            alternativas.Add(o => o.DataOrcamento.Day == dia && o.DataOrcamento.Month == mes);
        }
        if (busca.CompararDigitos(8) && busca.NumeroExato is null)
        {
            var padraoDigitos = Pesquisa.Contem(busca.Digitos);
            alternativas.Add(o => EF.Functions.Like(o.Cliente!.BuscaNormalizada, padraoDigitos, Pesquisa.Escape));
        }

        // Texto: sempre que o termo não é numérico (ou é numérico sem nenhuma interpretação, ex.: "1,2,3").
        if (alternativas.Count == 0)
        {
            var padrao = Pesquisa.Contem(busca.Texto);
            alternativas.Add(o => EF.Functions.Like(o.Cliente!.BuscaNormalizada, padrao, Pesquisa.Escape));
            alternativas.Add(o => o.Itens.Any(i => EF.Functions.Like(i.ProdutoNomeNormalizado, padrao, Pesquisa.Escape)));
            if (busca.Situacoes.Count > 0)
            {
                var situacoes = busca.Situacoes.ToList();
                alternativas.Add(o => situacoes.Contains(o.Situacao));
            }
        }
        return Pesquisa.Ou(alternativas);
    }

    public async Task<OrcamentoDetalheDto> ObterDetalheAsync(Guid id, CancellationToken ct)
    {
        var o = await _db.Orcamentos.AsNoTracking()
                    .Include(x => x.Cliente)
                    .Include(x => x.Responsavel)
                    .Include(x => x.Itens).ThenInclude(i => i.Anexos)
                    .Include(x => x.Decisao).ThenInclude(d => d!.RegistradoPor)
                    .Include(x => x.PedidoGerado)
                    .AsSplitQuery()
                    .FirstOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new NaoEncontradoException("Orçamento");

        var itens = o.Itens.OrderBy(i => i.Ordem).Select(Projecoes.Item).ToList();
        var pedido = o.PedidoGerado is { } p
            ? new PedidoVinculadoDto(p.Id, p.Numero, p.Situacao, p.CriadoEm, p.PrazoEntrega)
            : null;
        var previsao = pedido?.PrazoEntrega ?? CalendarioDiasUteis.Adicionar(_clock.HojeLocal, o.PrazoEstimadoDiasUteis);
        var decisao = o.Decisao is { } d
            ? new DecisaoDto(d.Resultado, d.MeioContato, d.DataHora, d.Motivo, d.Observacao,
                d.Automatica ? "Sistema" : d.RegistradoPor?.Nome ?? "—", d.Automatica)
            : null;
        // Selecionados no orçamento ou, sem seleção, os principais do cliente.
        var endereco = await _db.EnderecosCliente.AsNoTracking()
            .Where(e => e.ClienteId == o.ClienteId && (o.EnderecoEntregaId == null ? e.Principal : e.Id == o.EnderecoEntregaId))
            .FirstOrDefaultAsync(ct);
        var contato = await _db.ContatosCliente.AsNoTracking()
            .Where(c => c.ClienteId == o.ClienteId && (o.ContatoClienteId == null ? c.Principal : c.Id == o.ContatoClienteId))
            .FirstOrDefaultAsync(ct);

        return new OrcamentoDetalheDto(
            o.Id, o.Numero, o.Situacao, Projecoes.Card(o.Cliente!), o.DataOrcamento, o.CriadoEm, o.Validade,
            o.PrazoEstimadoDiasUteis, previsao, o.CondicaoPagamento, o.ObservacoesComerciais, o.ResponsavelId,
            o.Responsavel?.Nome ?? "—", itens,
            new ResumoFinanceiroDto(itens.Count, itens.Sum(i => i.Quantidade), o.SubtotalProdutos, o.ValorPersonalizacao, o.Desconto, o.ValorTotal),
            decisao, pedido, o.AguardandoRetornoDesde, o.DataUltimaEdicao, o.PodeSerEditado, o.Versao,
            endereco is null ? null : Projecoes.Endereco(endereco), contato is null ? null : Projecoes.Contato(contato),
            o.EnderecoEntregaId, o.ContatoClienteId);
    }

    public async Task<IReadOnlyList<ItemDetalheDto>> ListarItensAsync(Guid id, CancellationToken ct)
    {
        if (!await _db.Orcamentos.AnyAsync(o => o.Id == id, ct)) throw new NaoEncontradoException("Orçamento");
        var itens = await _db.ItensOrcamento.AsNoTracking()
            .Include(i => i.Anexos)
            .Where(i => i.OrcamentoId == id)
            .OrderBy(i => i.Ordem)
            .ToListAsync(ct);
        return itens.Select(Projecoes.Item).ToList();
    }

    public async Task<IReadOnlyList<ContatoDto>> ListarContatosAsync(Guid id, CancellationToken ct)
    {
        if (!await _db.Orcamentos.AnyAsync(o => o.Id == id, ct)) throw new NaoEncontradoException("Orçamento");
        var linhas = await _db.ContatosOrcamento.AsNoTracking()
            .Where(c => c.OrcamentoId == id)
            .OrderByDescending(c => c.DataHora).ThenByDescending(c => c.CriadoEm)
            .Select(c => new { c.Id, c.Tipo, c.DataHora, c.Observacao, c.CriadoEm, Autor = c.RegistradoPor != null ? c.RegistradoPor.Nome : "—" })
            .ToListAsync(ct);
        return linhas.Select(c => new ContatoDto(c.Id, c.Tipo, c.DataHora, c.Observacao, c.Autor, c.CriadoEm)).ToList();
    }

    public async Task<IReadOnlyList<HistoricoEventoDto>> ObterHistoricoAsync(Guid id, string? categoria, CancellationToken ct)
    {
        if (!await _db.Orcamentos.AnyAsync(o => o.Id == id, ct)) throw new NaoEncontradoException("Orçamento");
        var consulta = _db.HistoricoEventos.AsNoTracking()
            .Where(h => h.Escopo == EscopoHistorico.Orcamento && h.OrcamentoId == id);
        consulta = categoria?.ToLowerInvariant() switch
        {
            "contatos" => consulta.Where(h => h.Tipo == TipoEventoHistorico.ContatoRegistrado),
            "alteracoes" => consulta.Where(h => h.Tipo != TipoEventoHistorico.ContatoRegistrado),
            _ => consulta
        };
        // Linha do tempo em ordem cronológica, como no protótipo (criação → ... → decisão → pedido gerado).
        return await Projecoes.HistoricoAsync(_db, consulta.OrderBy(h => h.OcorridoEm).ThenBy(h => h.RegistradoEm), crescente: true, ct);
    }
}

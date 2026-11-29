using Zalek360.Domain.Common;
using Zalek360.Domain.Enums;
using Zalek360.Domain.Services;

namespace Zalek360.Domain.Entities;

/// <summary>
/// UC04 — Pedido. Não existe criação manual: a única forma de criar é <see cref="CriarAPartirDe"/>,
/// a partir de um orçamento Aprovado (RN8/RN9). Pedidos nunca são excluídos, apenas cancelados (RN10).
/// </summary>
public class Pedido : RaizAgregado
{
    private readonly List<ItemPedido> _itens = new();

    public int Numero { get; private set; }
    public Guid OrcamentoOrigemId { get; private set; }
    public Orcamento? OrcamentoOrigem { get; private set; }
    public Guid ClienteId { get; private set; }
    public Cliente? Cliente { get; private set; }
    public Guid ResponsavelId { get; private set; }
    public Usuario? Responsavel { get; private set; }
    public SituacaoPedido Situacao { get; private set; }
    public DateOnly DataPedido { get; private set; }
    public int PrazoEstimadoDiasUteis { get; private set; }
    public DateOnly PrazoEntrega { get; private set; }
    public string? CondicaoPagamento { get; private set; }
    public string? ObservacoesComerciais { get; private set; }
    public string? ObservacaoDecisao { get; private set; }
    public decimal SubtotalProdutos { get; private set; }
    public decimal ValorPersonalizacao { get; private set; }
    public decimal Desconto { get; private set; }
    public decimal ValorTotal { get; private set; }
    public DateTime? EntregueEm { get; private set; }
    public DateTime? CanceladoEm { get; private set; }
    public string? MotivoCancelamento { get; private set; }
    /// <summary>Número da nota fiscal informado na etapa "Nota fiscal emitida" (o sistema não emite nota).</summary>
    public string? NumeroNotaFiscal { get; private set; }
    public DateOnly? DataEmissaoNotaFiscal { get; private set; }
    public bool ControleMateriais { get; private set; } = true;

    public IReadOnlyCollection<ItemPedido> Itens => _itens;

    private Pedido() { }

    public string NumeroFormatado => Formatos.NumeroDocumento(Numero);

    public const int TamanhoMaximoNumeroNotaFiscal = 20;

    /// <summary>Fluxo previsto: Aberto → Em produção → Pronto → Nota fiscal emitida → Entregue (etapa da NF obrigatória).</summary>
    public SituacaoPedido? ProximaSituacao => Situacao switch
    {
        SituacaoPedido.Aberto => SituacaoPedido.EmProducao,
        SituacaoPedido.EmProducao => SituacaoPedido.Pronto,
        SituacaoPedido.Pronto => SituacaoPedido.NotaFiscalEmitida,
        SituacaoPedido.NotaFiscalEmitida => SituacaoPedido.Entregue,
        _ => null
    };

    public bool PodeCancelar => Situacao is SituacaoPedido.Aberto or SituacaoPedido.EmProducao or SituacaoPedido.Pronto
        or SituacaoPedido.NotaFiscalEmitida;

    public void RegistrarRevisaoMateriais(DateTime agora, Guid usuarioId, bool ativarControle = false)
    {
        if (Situacao != SituacaoPedido.Aberto)
            throw new DomainException(CodigosErro.PedidoTransicaoInvalida, "Os materiais só podem ser ajustados enquanto o pedido aguarda produção.", CategoriaErro.Conflito);
        var ativado = ativarControle && !ControleMateriais;
        if (ativarControle) ControleMateriais = true;
        RegistrarHistorico(Evento(ativado ? TipoEventoHistorico.ControleMateriaisAtivado : TipoEventoHistorico.MateriaisPedidoAtualizados,
            ativado ? "Controle de materiais ativado" : "Materiais do pedido atualizados",
            ativado ? "Pedido legado passou a controlar materiais pela aplicação da ficha técnica." : "Necessidades, reservas e pendências revisadas.", agora, agora, usuarioId));
        MarcarAlteracao(agora, usuarioId);
        IncrementarVersao();
    }

    /// <summary>Fábrica única: herda cliente, itens, personalização, artes, valores, prazo, condições e observações.</summary>
    public static Pedido CriarAPartirDe(Orcamento orcamento, int numero, DateOnly dataAprovacaoLocal, DateTime agoraUtc, Guid? usuarioId)
    {
        if (orcamento.Situacao != SituacaoOrcamento.Aprovado || orcamento.Decisao?.Resultado != ResultadoDecisao.Aprovado)
            throw new DomainException(CodigosErro.PedidoOrigemInvalida,
                "Pedido deve ser originado de um orçamento aprovado.", CategoriaErro.Conflito);

        var pedido = new Pedido
        {
            Numero = numero,
            OrcamentoOrigemId = orcamento.Id,
            ClienteId = orcamento.ClienteId,
            ResponsavelId = orcamento.ResponsavelId,
            Situacao = SituacaoPedido.Aberto,
            DataPedido = dataAprovacaoLocal,
            PrazoEstimadoDiasUteis = orcamento.PrazoEstimadoDiasUteis,
            PrazoEntrega = CalendarioDiasUteis.Adicionar(dataAprovacaoLocal, orcamento.PrazoEstimadoDiasUteis),
            CondicaoPagamento = orcamento.CondicaoPagamento,
            ObservacoesComerciais = orcamento.ObservacoesComerciais,
            ObservacaoDecisao = orcamento.Decisao.Observacao,
            SubtotalProdutos = orcamento.SubtotalProdutos,
            ValorPersonalizacao = orcamento.ValorPersonalizacao,
            Desconto = orcamento.Desconto,
            ValorTotal = orcamento.ValorTotal
        };
        foreach (var item in orcamento.Itens.OrderBy(i => i.Ordem))
            pedido._itens.Add(ItemPedido.CopiarDe(pedido.Id, item, agoraUtc));
        pedido.MarcarCriacao(agoraUtc, usuarioId);

        var meio = orcamento.Decisao.MeioContato is { } m ? $", aprovado via {Rotulos.De(m)}" : string.Empty;
        var momento = orcamento.Decisao.DataHora;
        pedido.RegistrarHistorico(pedido.Evento(TipoEventoHistorico.PedidoCriado, "Pedido criado automaticamente",
            $"A partir do orçamento {orcamento.NumeroFormatado}{meio}", momento, agoraUtc, null));
        pedido.RegistrarHistorico(pedido.Evento(TipoEventoHistorico.PedidoStatusInicial, $"Status inicial: {Rotulos.De(SituacaoPedido.Aberto)}",
            "Aguardando início da produção", momento, agoraUtc, null, nova: Rotulos.De(SituacaoPedido.Aberto)));

        orcamento.RegistrarPedidoGerado(numero, pedido.Id, agoraUtc);
        return pedido;
    }

    /// <summary>
    /// Evolui o status conforme o fluxo previsto, um passo por vez; cancelamento exige motivo.
    /// Número (até 20 caracteres) e data de emissão da NF são opcionais e aceitos somente na transição para
    /// "Nota fiscal emitida"; a data não pode ser posterior a <paramref name="hojeLocal"/> (quando informado).
    /// </summary>
    public void AtualizarSituacao(SituacaoPedido? nova, string? observacao, DateTime agoraUtc, Guid usuarioId,
        string? numeroNotaFiscal = null, DateOnly? dataEmissaoNotaFiscal = null, DateOnly? hojeLocal = null)
    {
        if (nova is null)
            throw new DomainException(CodigosErro.PedidoTransicaoInvalida, "Selecione o novo status do pedido.", CategoriaErro.Validacao,
                new Dictionary<string, string[]> { ["novaSituacao"] = new[] { "Selecione o novo status do pedido." } });

        var texto = TextoOpcional.Limpar(observacao);
        if (texto?.Length > 500)
            throw new DomainException(CodigosErro.PedidoTransicaoInvalida, "Use no máximo 500 caracteres.", CategoriaErro.Validacao,
                new Dictionary<string, string[]> { ["observacao"] = new[] { "Use no máximo 500 caracteres." } });

        var numeroNf = TextoOpcional.Limpar(numeroNotaFiscal);
        if (nova != SituacaoPedido.NotaFiscalEmitida && (numeroNf is not null || dataEmissaoNotaFiscal is not null))
            throw new DomainException(CodigosErro.PedidoTransicaoInvalida,
                "Número e data da nota fiscal só podem ser informados ao marcar o pedido como Nota fiscal emitida.", CategoriaErro.Validacao,
                new Dictionary<string, string[]>
                {
                    [numeroNf is not null ? "numeroNotaFiscal" : "dataEmissaoNotaFiscal"] =
                        new[] { "Informe os dados da nota fiscal somente na etapa Nota fiscal emitida." }
                });
        if (numeroNf?.Length > TamanhoMaximoNumeroNotaFiscal)
            throw new DomainException(CodigosErro.PedidoTransicaoInvalida, "Número da nota fiscal muito longo.", CategoriaErro.Validacao,
                new Dictionary<string, string[]> { ["numeroNotaFiscal"] = new[] { "Use no máximo 20 caracteres." } });
        if (dataEmissaoNotaFiscal is { } dataNf && hojeLocal is { } hoje && dataNf > hoje)
            throw new DomainException(CodigosErro.PedidoTransicaoInvalida, "A data de emissão não pode ser futura.", CategoriaErro.Validacao,
                new Dictionary<string, string[]> { ["dataEmissaoNotaFiscal"] = new[] { "Informe uma data até hoje." } });

        var anterior = Situacao;
        if (nova == SituacaoPedido.Cancelado)
        {
            if (!PodeCancelar)
                throw new DomainException(CodigosErro.PedidoTransicaoInvalida,
                    $"Um pedido {Rotulos.De(Situacao)} não pode ser cancelado.", CategoriaErro.Conflito);
            if (texto is null)
                throw new DomainException(CodigosErro.PedidoCancelamentoSemMotivo, "Informe o motivo do cancelamento.", CategoriaErro.Validacao,
                    new Dictionary<string, string[]> { ["observacao"] = new[] { "Informe o motivo do cancelamento." } });
            Situacao = SituacaoPedido.Cancelado;
            CanceladoEm = agoraUtc;
            MotivoCancelamento = texto;
            RegistrarHistorico(Evento(TipoEventoHistorico.PedidoCancelado, "Pedido cancelado", $"Motivo: {texto}",
                agoraUtc, agoraUtc, usuarioId, Rotulos.De(anterior), Rotulos.De(Situacao)));
        }
        else
        {
            if (ProximaSituacao != nova)
                throw new DomainException(CodigosErro.PedidoTransicaoInvalida,
                    ProximaSituacao is { } proxima
                        ? $"O pedido está {Rotulos.De(Situacao)}; o próximo status permitido é {Rotulos.De(proxima)}."
                        : $"Um pedido {Rotulos.De(Situacao)} não pode mudar de status.",
                    CategoriaErro.Conflito);
            Situacao = nova.Value;
            if (Situacao == SituacaoPedido.Entregue) EntregueEm = agoraUtc;
            string? descricao = texto;
            if (Situacao == SituacaoPedido.NotaFiscalEmitida)
            {
                NumeroNotaFiscal = numeroNf;
                DataEmissaoNotaFiscal = dataEmissaoNotaFiscal;
                var nf = DescricaoNotaFiscal(numeroNf, dataEmissaoNotaFiscal);
                descricao = texto is null ? nf : $"{nf} · {texto}";
            }
            RegistrarHistorico(Evento(TipoEventoHistorico.PedidoStatusAlterado, $"Status alterado para {Rotulos.De(Situacao)}",
                descricao ?? $"De {Rotulos.De(anterior)} para {Rotulos.De(Situacao)}",
                agoraUtc, agoraUtc, usuarioId, Rotulos.De(anterior), Rotulos.De(Situacao)));
        }
        MarcarAlteracao(agoraUtc, usuarioId);
        IncrementarVersao();
    }

    /// <summary>"NF 123 emitida em 27/11/2026", "NF 123 emitida", "Nota fiscal emitida em 27/11/2026" ou "Nota fiscal emitida".</summary>
    private static string DescricaoNotaFiscal(string? numero, DateOnly? data) =>
        (numero is null ? "Nota fiscal emitida" : $"NF {numero} emitida") + (data is { } d ? $" em {Formatos.Data(d)}" : string.Empty);

    private HistoricoEvento Evento(TipoEventoHistorico tipo, string titulo, string? descricao, DateTime ocorridoEm, DateTime registradoEm,
        Guid? usuarioId, string? anterior = null, string? nova = null) =>
        HistoricoEvento.Criar(EscopoHistorico.Pedido, tipo, ClienteId, OrcamentoOrigemId, Id, titulo, descricao,
            ocorridoEm, registradoEm, usuarioId, anterior, nova);
}

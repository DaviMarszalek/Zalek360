using Zalek360.Domain.Common;
using Zalek360.Domain.Entities;
using Zalek360.Domain.Enums;
using Zalek360.Domain.Services;
using Zalek360.Tests.Suporte;

namespace Zalek360.Tests.Dominio;

public class PedidoTests
{
    private static (Orcamento Orcamento, Pedido Pedido, ArquivoAnexo Arte) Aprovar()
    {
        var arte = ArquivoAnexo.CriarPendente("logo-academia.pdf", 1_200_000, "2026/09/abc.pdf", Dados.Agora, Dados.UsuarioId);
        var o = Dados.OrcamentoAguardando(null, Dados.Item(Guid.NewGuid(), anexos: arte), Dados.Item(Guid.NewGuid(), 60, 24m, 5m));
        o.RegistrarDecisao(ResultadoDecisao.Aprovado, MeioContato.WhatsApp, Dados.Agora, Dados.Hoje, null, "Aprovado pelo Rafael.", Dados.Agora, Dados.UsuarioId);
        var p = Pedido.CriarAPartirDe(o, 57, Dados.Hoje, Dados.Agora, Dados.UsuarioId);
        return (o, p, arte);
    }

    [Fact]
    public void Pedido_herda_cliente_itens_personalizacao_valores_e_vinculo()
    {
        var (o, p, arte) = Aprovar();

        Assert.Equal(o.Id, p.OrcamentoOrigemId);
        Assert.Equal(o.ClienteId, p.ClienteId);
        Assert.Equal(SituacaoPedido.Aberto, p.Situacao);
        Assert.Equal(o.ValorTotal, p.ValorTotal);
        Assert.Equal(o.Desconto, p.Desconto);
        Assert.Equal(o.CondicaoPagamento, p.CondicaoPagamento);
        Assert.Equal("Aprovado pelo Rafael.", p.ObservacaoDecisao);
        Assert.Equal(2, p.Itens.Count);

        var itemOrigem = o.Itens.OrderBy(i => i.Ordem).First();
        var itemPedido = p.Itens.OrderBy(i => i.Ordem).First();
        Assert.Equal(itemOrigem.Id, itemPedido.ItemOrcamentoOrigemId);
        Assert.Equal(itemOrigem.TipoPersonalizacao, itemPedido.TipoPersonalizacao);
        Assert.Equal(itemOrigem.CorPeca, itemPedido.CorPeca);
        Assert.Equal(itemOrigem.ValorTotal, itemPedido.ValorTotal);

        var copia = Assert.Single(itemPedido.Anexos);
        Assert.Equal(arte.Id, copia.AnexoOrigemId);
        Assert.Equal(arte.ChaveArmazenamento, copia.ChaveArmazenamento);
        Assert.NotEqual(arte.Id, copia.Id);
    }

    [Fact]
    public void Prazo_de_entrega_conta_dias_uteis_a_partir_da_aprovacao()
    {
        var (_, p, _) = Aprovar();
        // 24/09/2026 (quinta) + 15 dias úteis = 15/10/2026 (como no protótipo).
        Assert.Equal(new DateOnly(2026, 10, 15), p.PrazoEntrega);
        Assert.Equal(new DateOnly(2026, 9, 28), CalendarioDiasUteis.Adicionar(new DateOnly(2026, 9, 25), 1));
    }

    [Fact]
    public void Geracao_do_pedido_registra_historico_nos_dois_lados()
    {
        var (o, p, _) = Aprovar();
        Assert.Contains(o.ExtrairHistoricoPendente(), e => e.Tipo == TipoEventoHistorico.PedidoGerado && e.PedidoId == p.Id);
        var eventosPedido = p.ExtrairHistoricoPendente();
        Assert.Contains(eventosPedido, e => e.Tipo == TipoEventoHistorico.PedidoCriado);
        Assert.Contains(eventosPedido, e => e.Tipo == TipoEventoHistorico.PedidoStatusInicial);
    }

    [Fact]
    public void Status_evolui_um_passo_por_vez()
    {
        var (_, p, _) = Aprovar();
        var pulo = Assert.Throws<DomainException>(() => p.AtualizarSituacao(SituacaoPedido.Entregue, null, Dados.Agora, Dados.UsuarioId));
        Assert.Equal(CodigosErro.PedidoTransicaoInvalida, pulo.Codigo);
        p.AtualizarSituacao(SituacaoPedido.EmProducao, null, Dados.Agora, Dados.UsuarioId);
        p.AtualizarSituacao(SituacaoPedido.Pronto, null, Dados.Agora, Dados.UsuarioId);
        p.AtualizarSituacao(SituacaoPedido.NotaFiscalEmitida, null, Dados.Agora, Dados.UsuarioId);
        p.AtualizarSituacao(SituacaoPedido.Entregue, null, Dados.Agora, Dados.UsuarioId);
        Assert.Equal(SituacaoPedido.Entregue, p.Situacao);
        Assert.NotNull(p.EntregueEm);
        Assert.False(p.PodeCancelar);
    }

    private static Pedido Pronto()
    {
        var (_, p, _) = Aprovar();
        p.AtualizarSituacao(SituacaoPedido.EmProducao, null, Dados.Agora, Dados.UsuarioId);
        p.AtualizarSituacao(SituacaoPedido.Pronto, null, Dados.Agora, Dados.UsuarioId);
        p.ExtrairHistoricoPendente();
        return p;
    }

    [Fact]
    public void Pronto_exige_nota_fiscal_antes_de_entregue()
    {
        var p = Pronto();
        Assert.Equal(SituacaoPedido.NotaFiscalEmitida, p.ProximaSituacao);
        var pulo = Assert.Throws<DomainException>(() => p.AtualizarSituacao(SituacaoPedido.Entregue, null, Dados.Agora, Dados.UsuarioId));
        Assert.Equal(CodigosErro.PedidoTransicaoInvalida, pulo.Codigo);
        Assert.Contains("Nota fiscal emitida", pulo.Message);
        Assert.Equal(SituacaoPedido.Pronto, p.Situacao);
    }

    [Fact]
    public void Nota_fiscal_grava_numero_e_data_e_registra_no_historico()
    {
        var p = Pronto();
        p.AtualizarSituacao(SituacaoPedido.NotaFiscalEmitida, null, Dados.Agora, Dados.UsuarioId, "  123  ", Dados.Hoje, Dados.Hoje);
        Assert.Equal(SituacaoPedido.NotaFiscalEmitida, p.Situacao);
        Assert.Equal("123", p.NumeroNotaFiscal);
        Assert.Equal(Dados.Hoje, p.DataEmissaoNotaFiscal);
        Assert.True(p.PodeCancelar);
        Assert.Equal(SituacaoPedido.Entregue, p.ProximaSituacao);
        var evento = Assert.Single(p.ExtrairHistoricoPendente());
        Assert.Equal("Status alterado para Nota fiscal emitida", evento.Titulo);
        Assert.Equal("NF 123 emitida em 24/09/2026", evento.Descricao);
        Assert.Equal("Nota fiscal emitida", evento.SituacaoNova);
        Assert.Equal("Nota fiscal emitida", Rotulos.De(SituacaoPedido.NotaFiscalEmitida));
    }

    [Theory]
    [InlineData(null, false, "Nota fiscal emitida")]
    [InlineData("A-77", false, "NF A-77 emitida")]
    [InlineData(null, true, "Nota fiscal emitida em 24/09/2026")]
    public void Historico_da_nota_fiscal_com_dados_opcionais(string? numero, bool comData, string descricao)
    {
        var p = Pronto();
        p.AtualizarSituacao(SituacaoPedido.NotaFiscalEmitida, null, Dados.Agora, Dados.UsuarioId, numero, comData ? Dados.Hoje : null, Dados.Hoje);
        Assert.Equal(descricao, Assert.Single(p.ExtrairHistoricoPendente()).Descricao);
        Assert.Equal(numero, p.NumeroNotaFiscal);
    }

    [Fact]
    public void Dados_da_nota_fiscal_sao_validados_e_recusados_fora_da_etapa()
    {
        var p = Pronto();
        var longo = Assert.Throws<DomainException>(() =>
            p.AtualizarSituacao(SituacaoPedido.NotaFiscalEmitida, null, Dados.Agora, Dados.UsuarioId, new string('9', 21), null, Dados.Hoje));
        Assert.True(longo.Erros.ContainsKey("numeroNotaFiscal"));
        var futura = Assert.Throws<DomainException>(() =>
            p.AtualizarSituacao(SituacaoPedido.NotaFiscalEmitida, null, Dados.Agora, Dados.UsuarioId, "1", Dados.Hoje.AddDays(1), Dados.Hoje));
        Assert.True(futura.Erros.ContainsKey("dataEmissaoNotaFiscal"));
        Assert.Equal(CategoriaErro.Validacao, futura.Categoria);
        Assert.Equal(SituacaoPedido.Pronto, p.Situacao);

        var (_, aberto, _) = Aprovar();
        var fora = Assert.Throws<DomainException>(() =>
            aberto.AtualizarSituacao(SituacaoPedido.EmProducao, null, Dados.Agora, Dados.UsuarioId, "123", null, Dados.Hoje));
        Assert.Equal(CategoriaErro.Validacao, fora.Categoria);
        Assert.True(fora.Erros.ContainsKey("numeroNotaFiscal"));
        Assert.Equal(SituacaoPedido.Aberto, aberto.Situacao);
        // Campos vazios equivalem a não informados.
        aberto.AtualizarSituacao(SituacaoPedido.EmProducao, null, Dados.Agora, Dados.UsuarioId, "   ", null, Dados.Hoje);
        Assert.Equal(SituacaoPedido.EmProducao, aberto.Situacao);
    }

    [Fact]
    public void Pedido_com_nota_fiscal_emitida_pode_ser_cancelado_com_motivo()
    {
        var p = Pronto();
        p.AtualizarSituacao(SituacaoPedido.NotaFiscalEmitida, null, Dados.Agora, Dados.UsuarioId, "55", null, Dados.Hoje);
        p.AtualizarSituacao(SituacaoPedido.Cancelado, "Nota cancelada; cliente desistiu.", Dados.Agora, Dados.UsuarioId);
        Assert.Equal(SituacaoPedido.Cancelado, p.Situacao);
        Assert.Equal("55", p.NumeroNotaFiscal);
    }

    [Fact]
    public void Cancelamento_exige_motivo()
    {
        var (_, p, _) = Aprovar();
        var ex = Assert.Throws<DomainException>(() => p.AtualizarSituacao(SituacaoPedido.Cancelado, "  ", Dados.Agora, Dados.UsuarioId));
        Assert.Equal(CodigosErro.PedidoCancelamentoSemMotivo, ex.Codigo);
        p.AtualizarSituacao(SituacaoPedido.Cancelado, "Cliente desistiu.", Dados.Agora, Dados.UsuarioId);
        Assert.Equal("Cliente desistiu.", p.MotivoCancelamento);
    }
}

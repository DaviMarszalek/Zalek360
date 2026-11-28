using Zalek360.Application.Common;
using Zalek360.Domain.Enums;

namespace Zalek360.Tests.Aplicacao;

/// <summary>Item 6 — interpretação do termo de pesquisa (número, valor, data, situação e texto).</summary>
public sealed class InterpretadorBuscaTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Termo_vazio_ou_so_espacos_nao_filtra(string? termo) => Assert.Null(InterpretadorBusca.Interpretar(termo));

    [Fact]
    public void Numero_simples_contem_no_numero_e_e_valor_igual()
    {
        var b = InterpretadorBusca.Interpretar(" 124 ")!;
        Assert.True(b.Numerico);
        Assert.Equal("124", b.NumeroContem);
        Assert.Null(b.NumeroExato);
        Assert.Equal(124m, b.Valor);
        Assert.Null(b.Data);
        Assert.Null(b.DiaMes);
        Assert.Empty(b.Situacoes);
    }

    [Theory]
    [InlineData("000124")]
    [InlineData("#000124")]
    [InlineData("#124")]
    [InlineData("# 000124")]
    public void Zeros_a_esquerda_ou_cerquilha_e_numero_exato_sem_valor(string termo)
    {
        var b = InterpretadorBusca.Interpretar(termo)!;
        Assert.Equal(124, b.NumeroExato);
        Assert.Null(b.NumeroContem);
        Assert.Null(b.Valor);
    }

    [Theory]
    [InlineData("50", 50.00)]
    [InlineData("50,5", 50.50)]
    [InlineData("50.5", 50.50)]
    [InlineData("50,50", 50.50)]
    [InlineData("R$ 50", 50.00)]
    [InlineData("r$50,5", 50.50)]
    [InlineData("R$ 1.234,56", 1234.56)]
    [InlineData("1.234,56", 1234.56)]
    [InlineData("1234,56", 1234.56)]
    [InlineData("1,234.56", 1234.56)]
    [InlineData("1.234", 1234.00)]
    [InlineData("1.234.567", 1234567.00)]
    [InlineData("0,99", 0.99)]
    public void Valor_em_reais(string termo, double esperado)
    {
        var b = InterpretadorBusca.Interpretar(termo)!;
        Assert.Equal((decimal)esperado, b.Valor);
    }

    [Theory]
    [InlineData("50,5")]
    [InlineData("50.5")]
    [InlineData("R$ 124")]
    [InlineData("1.234,56")]
    public void Valor_com_separador_ou_moeda_nao_vira_numero_de_orcamento(string termo)
    {
        var b = InterpretadorBusca.Interpretar(termo)!;
        Assert.Null(b.NumeroContem);
        Assert.Null(b.NumeroExato);
        Assert.NotNull(b.Valor);
    }

    [Theory]
    [InlineData("1,234")]      // 3 casas decimais
    [InlineData("50,555")]
    [InlineData("1.23.4")]     // grupo de milhar inválido
    [InlineData("1,2,3")]
    [InlineData("12.")]
    [InlineData("1.234.56")]
    public void Valor_invalido_nao_gera_alternativa_de_valor(string termo) => Assert.Null(InterpretadorBusca.Interpretar(termo)!.Valor);

    [Theory]
    [InlineData("25/11/2026", 2026, 11, 25)]
    [InlineData("25/11/26", 2026, 11, 25)]
    [InlineData("5/1/2027", 2027, 1, 5)]
    [InlineData("25-11-2026", 2026, 11, 25)]
    public void Data_completa(string termo, int ano, int mes, int dia)
    {
        var b = InterpretadorBusca.Interpretar(termo)!;
        Assert.Equal(new DateOnly(ano, mes, dia), b.Data);
        Assert.Null(b.DiaMes);
        Assert.Null(b.Valor);
        Assert.Null(b.NumeroContem);
        Assert.False(b.CompararDigitos(3)); // data não é comparada com CPF/CNPJ/telefone
    }

    [Fact]
    public void Valor_com_moeda_nao_e_comparado_como_documento()
    {
        var b = InterpretadorBusca.Interpretar("R$ 12.345.678,90")!;
        Assert.Equal(12345678.90m, b.Valor);
        Assert.False(b.CompararDigitos(8));
    }

    [Fact]
    public void Dia_e_mes_em_qualquer_ano()
    {
        var b = InterpretadorBusca.Interpretar("25/11")!;
        Assert.Equal((25, 11), b.DiaMes);
        Assert.Null(b.Data);
        Assert.Equal((29, 2), InterpretadorBusca.Interpretar("29/02")!.DiaMes);
    }

    [Theory]
    [InlineData("31/02/2026")]
    [InlineData("29/02/2026")]
    [InlineData("32/01")]
    [InlineData("10/13")]
    [InlineData("00/05")]
    public void Data_invalida_nao_gera_alternativa(string termo)
    {
        var b = InterpretadorBusca.Interpretar(termo)!;
        Assert.Null(b.Data);
        Assert.Null(b.DiaMes);
    }

    [Theory]
    [InlineData("aguardando", SituacaoOrcamento.AguardandoRetorno)]
    [InlineData("AGUARDANDO RETORNO", SituacaoOrcamento.AguardandoRetorno)]
    [InlineData("aprovado", SituacaoOrcamento.Aprovado)]
    [InlineData("Aprov", SituacaoOrcamento.Aprovado)]
    [InlineData("em elaboracao", SituacaoOrcamento.EmElaboracao)]
    [InlineData("Em Elaboração", SituacaoOrcamento.EmElaboracao)]
    [InlineData("expirado", SituacaoOrcamento.Expirado)]
    [InlineData("recusado", SituacaoOrcamento.Recusado)]
    [InlineData("cancelado", SituacaoOrcamento.Cancelado)]
    public void Situacao_pelo_rotulo_sem_acento_nem_maiusculas(string termo, SituacaoOrcamento esperada)
    {
        var b = InterpretadorBusca.Interpretar(termo)!;
        Assert.Equal(new[] { esperada }, b.Situacoes);
        Assert.False(b.Numerico);
    }

    [Fact]
    public void Situacao_exige_tres_letras_e_pode_casar_varias()
    {
        Assert.Empty(InterpretadorBusca.Interpretar("ap")!.Situacoes);
        Assert.Equal(new[] { SituacaoOrcamento.Aprovado, SituacaoOrcamento.Recusado, SituacaoOrcamento.Expirado, SituacaoOrcamento.Cancelado },
            InterpretadorBusca.Interpretar("ado")!.Situacoes);
    }

    [Theory]
    [InlineData("12.345.678/0001-95", "12345678000195")]
    [InlineData("(47) 3322-1100", "4733221100")]
    [InlineData("318.442.960-16", "31844296016")]
    [InlineData("+55 47 98877-6655", "5547988776655")]
    public void Documento_e_telefone_com_mascara_sao_numericos_com_digitos(string termo, string digitos)
    {
        var b = InterpretadorBusca.Interpretar(termo)!;
        Assert.True(b.Numerico);
        Assert.Equal(digitos, b.Digitos);
        Assert.True(b.CompararDigitos(8));
        Assert.Null(b.Data);
        Assert.Null(b.NumeroContem);
    }

    [Theory]
    [InlineData("Padaria São João", "padaria sao joao")]
    [InlineData("joao 123", "joao 123")]
    [InlineData("compras@omega.com.br", "compras@omega.com.br")]
    [InlineData("100%", "100%")]
    [InlineData("#", "#")]
    public void Texto_e_normalizado_e_nao_e_numerico(string termo, string texto)
    {
        var b = InterpretadorBusca.Interpretar(termo)!;
        Assert.Equal(texto, b.Texto);
        Assert.False(b.Numerico);
        Assert.Equal(string.Empty, b.Digitos);
        Assert.False(b.TemAlternativaNumerica);
    }

    [Fact]
    public void Numero_longo_nao_e_numero_de_orcamento_mas_compara_digitos()
    {
        var b = InterpretadorBusca.Interpretar("31844296016")!;
        Assert.Null(b.NumeroContem);
        Assert.Null(b.NumeroExato);
        Assert.Equal(31844296016m, b.Valor);
        Assert.True(b.CompararDigitos(8));
    }
}

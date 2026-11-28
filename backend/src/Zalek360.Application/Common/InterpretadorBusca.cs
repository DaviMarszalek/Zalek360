using System.Globalization;
using System.Text.RegularExpressions;
using Zalek360.Domain.Common;
using Zalek360.Domain.Enums;

namespace Zalek360.Application.Common;

/// <summary>
/// Alternativas extraídas de um termo de pesquisa (item 6). As consultas combinam com OU as alternativas preenchidas.
/// </summary>
/// <param name="Texto">Termo normalizado (<see cref="TextoBusca.Normalizar"/>), sempre preenchido.</param>
/// <param name="Numerico">Termo formado só por dígitos e caracteres de máscara (<c>. , / - ( ) # +</c>, espaços e <c>R$</c>).</param>
/// <param name="Digitos">Somente os dígitos do termo, quando ele é numérico; senão vazio.</param>
/// <param name="NumeroExato">Número de orçamento exato: <c>#000124</c> ou <c>000124</c> (com zeros à esquerda).</param>
/// <param name="NumeroContem">Dígitos que o número do orçamento deve conter: <c>124</c> encontra 124 e 1240.</param>
/// <param name="Valor">Valor total igual: <c>50</c>, <c>50,5</c>, <c>50.5</c>, <c>R$ 1.234,56</c>.</param>
/// <param name="Data">Data completa (<c>25/11/2026</c> ou <c>25/11/26</c>).</param>
/// <param name="DiaMes">Dia e mês em qualquer ano (<c>25/11</c>).</param>
/// <param name="Situacoes">Situações cujo rótulo exibido contém o termo (sem acentos/maiúsculas, mínimo de 3 letras).</param>
/// <param name="ComMoeda">Termo iniciado por <c>R$</c> (só valor).</param>
public sealed record AlternativasBusca(
    string Texto,
    bool Numerico,
    string Digitos,
    int? NumeroExato,
    string? NumeroContem,
    decimal? Valor,
    DateOnly? Data,
    (int Dia, int Mes)? DiaMes,
    IReadOnlyList<SituacaoOrcamento> Situacoes,
    bool ComMoeda = false)
{
    /// <summary>
    /// Comparar com CPF/CNPJ e telefones gravados só com dígitos (o termo pode vir com máscara). Datas e valores com
    /// <c>R$</c> não são comparados como documento/telefone.
    /// </summary>
    public bool CompararDigitos(int minimo) =>
        Numerico && !ComMoeda && Data is null && DiaMes is null && Digitos.Length >= minimo;

    /// <summary>Número, valor ou data reconhecidos no termo.</summary>
    public bool TemAlternativaNumerica => NumeroExato is not null || NumeroContem is not null || Valor is not null || Data is not null || DiaMes is not null;
}

/// <summary>Interpreta o termo da pesquisa no servidor, sem acesso a banco (testável isoladamente).</summary>
public static class InterpretadorBusca
{
    /// <summary>Tamanho mínimo do termo para comparar com os rótulos de situação (evita que "a" selecione todas).</summary>
    public const int MinimoSituacao = 3;

    private static readonly Regex Mascara = new(@"^[0-9\s.,/()#+\-]+$", RegexOptions.CultureInvariant);
    private static readonly Regex DataTexto = new(@"^(\d{1,2})[/-](\d{1,2})(?:[/-](\d{2}|\d{4}))?$", RegexOptions.CultureInvariant);
    private static readonly Regex NumeroDocumento = new(@"^#?\d+$", RegexOptions.CultureInvariant);
    private static readonly Regex ValorTexto = new(@"^\d[\d.,]*$", RegexOptions.CultureInvariant);

    private static readonly (SituacaoOrcamento Situacao, string Rotulo)[] RotulosSituacao =
        Enum.GetValues<SituacaoOrcamento>().Select(s => (s, TextoBusca.Normalizar(Rotulos.De(s)))).ToArray();

    /// <summary>Retorna <c>null</c> para termo vazio ou só com espaços (sem filtro).</summary>
    public static AlternativasBusca? Interpretar(string? busca)
    {
        if (string.IsNullOrWhiteSpace(busca)) return null;
        var bruto = busca.Trim();
        var texto = TextoBusca.Normalizar(bruto);

        var semMoeda = RemoverPrefixoMoeda(bruto, out var comMoeda);
        var numerico = semMoeda.Length > 0 && Mascara.IsMatch(semMoeda);
        var digitos = numerico ? TextoBusca.SomenteDigitos(semMoeda) : string.Empty;
        if (digitos.Length == 0) numerico = false;

        int? numeroExato = null; string? numeroContem = null; decimal? valor = null;
        DateOnly? data = null; (int, int)? diaMes = null;
        if (numerico)
        {
            var compacto = Regex.Replace(semMoeda, @"\s+", string.Empty);
            if (!comMoeda && NumeroDocumento.IsMatch(compacto) && digitos.Length <= 9)
            {
                if (compacto.StartsWith('#') || (digitos.Length > 1 && digitos[0] == '0'))
                    numeroExato = int.Parse(digitos, CultureInfo.InvariantCulture);
                else
                    numeroContem = digitos;
            }
            if (!compacto.StartsWith('#') && numeroExato is null)
                valor = LerValor(compacto);
            if (!comMoeda) (data, diaMes) = LerData(compacto);
        }

        var situacoes = texto.Length >= MinimoSituacao && !numerico
            ? RotulosSituacao.Where(r => r.Rotulo.Contains(texto, StringComparison.Ordinal)).Select(r => r.Situacao).ToList()
            : new List<SituacaoOrcamento>();

        return new AlternativasBusca(texto, numerico, digitos, numeroExato, numeroContem, valor, data, diaMes, situacoes, comMoeda);
    }

    private static string RemoverPrefixoMoeda(string termo, out bool comMoeda)
    {
        comMoeda = termo.StartsWith("R$", StringComparison.OrdinalIgnoreCase);
        return comMoeda ? termo[2..].Trim() : termo;
    }

    /// <summary>
    /// Valor em reais. Com vírgula e ponto, o último é o separador decimal; só vírgula = decimal; só ponto = decimal
    /// com 1–2 casas ou milhar com grupos de 3 (<c>1.234</c> = 1.234,00). Mais de 2 casas decimais não é valor.
    /// </summary>
    internal static decimal? LerValor(string termo)
    {
        if (!ValorTexto.IsMatch(termo) || !char.IsAsciiDigit(termo[^1]) || termo.Count(char.IsAsciiDigit) > 15) return null;
        var virgula = termo.LastIndexOf(',');
        var ponto = termo.LastIndexOf('.');
        char? decimalSep = null, milhar = null;
        if (virgula >= 0 && ponto >= 0) { decimalSep = virgula > ponto ? ',' : '.'; milhar = virgula > ponto ? '.' : ','; }
        else if (virgula >= 0) decimalSep = ',';
        else if (ponto >= 0)
        {
            var partes = termo.Split('.');
            if (partes.Length == 2 && partes[1].Length <= 2) decimalSep = '.';
            else milhar = '.';
        }

        string inteiro = termo, fracao = string.Empty;
        if (decimalSep is { } d)
        {
            var i = termo.LastIndexOf(d);
            inteiro = termo[..i];
            fracao = termo[(i + 1)..];
            if (fracao.Length is 0 or > 2 || !fracao.All(char.IsAsciiDigit)) return null;
        }
        if (milhar is { } m)
        {
            var grupos = inteiro.Split(m);
            if (grupos[0].Length is 0 or > 3 || grupos.Skip(1).Any(g => g.Length != 3)) return null;
            inteiro = string.Concat(grupos);
        }
        if (inteiro.Length == 0 || !inteiro.All(char.IsAsciiDigit)) return null;
        return decimal.Parse(fracao.Length == 0 ? inteiro : $"{inteiro}.{fracao}", NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
    }

    private static (DateOnly?, (int, int)?) LerData(string termo)
    {
        var m = DataTexto.Match(termo);
        if (!m.Success) return (null, null);
        var dia = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        var mes = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        if (!m.Groups[3].Success)
            // 29/02 é aceito: existe em anos bissextos.
            return mes is >= 1 and <= 12 && dia >= 1 && dia <= DateTime.DaysInMonth(2024, mes) ? (null, (dia, mes)) : (null, null);
        var ano = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
        if (m.Groups[3].Value.Length == 2) ano += 2000;
        return mes is >= 1 and <= 12 && ano is >= 1 and <= 9999 && dia >= 1 && dia <= DateTime.DaysInMonth(ano, mes)
            ? (new DateOnly(ano, mes, dia), null)
            : (null, null);
    }
}

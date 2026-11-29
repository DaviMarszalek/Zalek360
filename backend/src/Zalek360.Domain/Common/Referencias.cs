using System.Globalization;
using System.Text.RegularExpressions;

namespace Zalek360.Domain.Common;

/// <summary>Referência (código) de produto e matéria-prima: maiúsculas, [A-Z0-9-], 1 a 20 caracteres, única por tabela.</summary>
public static class Referencias
{
    public const int TamanhoMaximo = 20;
    public const string PrefixoProduto = "PRD-";
    public const string PrefixoMateriaPrima = "MP-";

    private static readonly Regex Formato = new("^[A-Z0-9-]{1,20}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>Trim + maiúsculas; null quando vazia (o serviço gera uma nova).</summary>
    public static string? Normalizar(string? referencia) =>
        string.IsNullOrWhiteSpace(referencia) ? null : referencia.Trim().ToUpperInvariant();

    public static bool Valida(string? referenciaNormalizada) => referenciaNormalizada is not null && Formato.IsMatch(referenciaNormalizada);

    /// <summary>PRD-0001 / MP-0001: quatro dígitos com zero à esquerda; acima de 9999 o número cresce naturalmente.</summary>
    public static string Formatar(string prefixo, long numero) =>
        prefixo + numero.ToString(numero < 10000 ? "D4" : "D", CultureInfo.InvariantCulture);

    /// <summary>Número de uma referência gerada (PRD-0042 → 42); null para referências editadas fora do padrão.</summary>
    public static long? NumeroGerado(string prefixo, string referencia)
    {
        if (!referencia.StartsWith(prefixo, StringComparison.Ordinal)) return null;
        var digitos = referencia[prefixo.Length..];
        return digitos.Length is >= 1 and <= 9 && digitos.All(char.IsAsciiDigit)
            ? long.Parse(digitos, CultureInfo.InvariantCulture) : null;
    }

    /// <summary>Referência provisória e única (derivada do id) quando o chamador não informa uma; o serviço sempre informa.</summary>
    internal static string Provisoria(string prefixo, Guid id) => prefixo + id.ToString("N")[..12].ToUpperInvariant();

    internal static string Exigir(string prefixo, string? referencia, Guid id)
    {
        var normalizada = Normalizar(referencia) ?? Provisoria(prefixo, id);
        if (!Valida(normalizada))
            throw new DomainException(CodigosErro.Validacao, "Referência inválida.", CategoriaErro.Validacao,
                new Dictionary<string, string[]> { ["referencia"] = [MensagemFormato] });
        return normalizada;
    }

    public const string MensagemFormato = "Use de 1 a 20 caracteres: letras, números e hífen.";
}

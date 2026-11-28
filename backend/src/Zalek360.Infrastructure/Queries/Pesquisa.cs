using System.Linq.Expressions;

namespace Zalek360.Infrastructure.Queries;

/// <summary>Apoio às pesquisas no servidor (item 6): padrões LIKE escapados e combinação de alternativas com OU.</summary>
internal static class Pesquisa
{
    /// <summary>Caractere de escape usado em todos os <c>EF.Functions.Like</c> da pesquisa.</summary>
    public const string Escape = "\\";

    /// <summary>Padrão <c>%termo%</c> com <c>\</c>, <c>%</c> e <c>_</c> escapados (o termo é tratado como literal).</summary>
    public static string Contem(string termo) =>
        "%" + termo.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";

    /// <summary>Combina os predicados com OU, reaproveitando o parâmetro do primeiro (traduzível pelo EF).</summary>
    public static Expression<Func<T, bool>> Ou<T>(IReadOnlyList<Expression<Func<T, bool>>> predicados)
    {
        if (predicados.Count == 0) throw new ArgumentException("Informe ao menos um predicado.", nameof(predicados));
        var parametro = predicados[0].Parameters[0];
        var corpo = predicados[0].Body;
        foreach (var p in predicados.Skip(1))
            corpo = Expression.OrElse(corpo, new TrocaParametro(p.Parameters[0], parametro).Visit(p.Body));
        return Expression.Lambda<Func<T, bool>>(corpo, parametro);
    }

    private sealed class TrocaParametro(ParameterExpression de, ParameterExpression para) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == de ? para : base.VisitParameter(node);
    }
}

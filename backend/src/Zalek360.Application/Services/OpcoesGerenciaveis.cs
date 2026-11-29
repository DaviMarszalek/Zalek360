using Zalek360.Domain.Common;
using Zalek360.Domain.Entities;

namespace Zalek360.Application.Services;

/// <summary>Item 9: associação de textos livres às listas gerenciáveis (cor da peça, cores da arte, local, categoria de matéria-prima).</summary>
public static class OpcoesGerenciaveis
{
    public sealed record Resultado(string? Texto, Guid? OpcaoId, string? Erro);

    /// <summary>
    /// Com id: precisa ser opção do tipo e ativa (ou a mesma já associada antes) e o texto passa a ser o nome dela.
    /// Sem id: o texto informado é mantido e associado à opção ativa de mesma chave (<see cref="TextoBusca.Chave"/>), se houver.
    /// </summary>
    public static Resultado Resolver(TipoOpcaoCatalogo tipo, Guid? id, string? texto, Guid? idAnterior, IReadOnlyList<OpcaoCatalogo> opcoes)
    {
        if (id is { } escolhido)
        {
            var opcao = opcoes.FirstOrDefault(o => o.Id == escolhido && o.Tipo == tipo);
            return opcao is null || !opcao.Ativo && escolhido != idAnterior
                ? new(texto, null, "Escolha uma opção ativa da lista.")
                : new(opcao.Nome, opcao.Id, null);
        }
        var limpo = TextoOpcional.Limpar(texto);
        if (limpo is null) return new(texto, null, null);
        var chave = TextoBusca.Chave(limpo);
        var associada = opcoes.Where(o => o.Tipo == tipo && o.Ativo && o.Chave == chave).OrderBy(o => o.Ordem).FirstOrDefault();
        return new(texto, associada?.Id, null);
    }
}

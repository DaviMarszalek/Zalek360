using Zalek360.Application.Common;
using Zalek360.Application.Dtos;
using Zalek360.Application.Interfaces;
using Zalek360.Domain.Common;
using Zalek360.Domain.Entities;

namespace Zalek360.Application.Services;

public sealed class ConfiguracaoCatalogoService(IGestaoCatalogoRepository repo, IUnitOfWork uow)
{
    public async Task<IReadOnlyList<OpcaoCatalogoDto>> ListarAsync(bool somenteAtivas, CancellationToken ct) =>
        (await repo.OpcoesAsync(somenteAtivas, ct)).Select(Mapear).ToList();

    public async Task<IReadOnlyList<string>> NomesAsync(TipoOpcaoCatalogo tipo, CancellationToken ct) =>
        (await repo.OpcoesAsync(true, ct)).Where(x => x.Tipo == tipo).Select(x => x.Nome).ToList();

    public async Task<OpcaoCatalogoDto> SalvarAsync(Guid? id, OpcaoCatalogoRequest r, CancellationToken ct)
    {
        var atual = id.HasValue ? await repo.OpcaoAsync(id.Value, ct) ?? throw new NaoEncontradoException("Opção") : null;
        if (atual is not null) Concorrencia.VerificarVersao(atual.Versao, r.Versao);
        var e = new Dictionary<string, string[]>();
        if (!Enum.IsDefined(r.Tipo) || atual is not null && atual.Tipo != r.Tipo) e["tipo"] = ["Selecione um tipo válido; o tipo de uma opção existente não pode ser alterado."];
        // Limites dos campos que guardam o texto da opção: categoria de produto/matéria-prima e cor da peça têm 50 caracteres.
        var limite = Limite(r.Tipo);
        if (string.IsNullOrWhiteSpace(r.Nome) || r.Nome.Trim().Length > limite) e["nome"] = [$"Informe um nome com até {limite} caracteres."];
        if (r.Ordem < 0 || r.Ordem > 9999) e["ordem"] = ["Informe uma ordem entre 0 e 9999."];
        if (e.Count > 0) throw new ValidacaoException(CodigosErro.Validacao, "Revise a opção.", e);
        var nome = r.Nome!.Trim();
        if ((await repo.OpcoesAsync(false, ct)).Any(x => x.Id != id && x.Tipo == r.Tipo && x.NomeNormalizado == nome.ToUpperInvariant()))
            throw new ConflitoException(CodigosErro.RegistroDuplicado, "Já existe uma opção desse tipo com o mesmo nome.");
        var opcao = atual ?? OpcaoCatalogo.Criar(r.Tipo, nome, r.Ordem);
        if (atual is null) repo.Adicionar(opcao);
        opcao.Atualizar(nome, r.Ativo, r.Ordem);
        await uow.SaveChangesAsync(ct);
        return Mapear(opcao);
    }
    /// <summary>Tipos que a operação diária pode cadastrar direto no orçamento; os demais só em Configurações (Administrador).</summary>
    public static readonly IReadOnlySet<TipoOpcaoCatalogo> TiposDoOrcamento =
        new HashSet<TipoOpcaoCatalogo> { TipoOpcaoCatalogo.CorPeca, TipoOpcaoCatalogo.CorArte, TipoOpcaoCatalogo.LocalAplicacao };

    /// <summary>
    /// "Cadastrar nova opção" no orçamento. Mesma validação do cadastro em Configurações (nome obrigatório, limite do tipo).
    /// Já existindo opção do tipo com a mesma chave (<see cref="OpcaoCatalogo.Chave"/>: sem acento, maiúsculas e espaços extras):
    /// ativa → devolve a existente (Criada = false), para o orçamento apenas selecioná-la; inativa → 409, pois reativar é
    /// decisão do Administrador em Configurações. Nova opção entra no fim da lista do tipo.
    /// </summary>
    public async Task<(OpcaoCatalogoDto Opcao, bool Criada)> CadastrarNoOrcamentoAsync(NovaOpcaoRequest r, CancellationToken ct)
    {
        if (r.Tipo is not { } tipo || !TiposDoOrcamento.Contains(tipo))
            throw new ValidacaoException(CodigosErro.Validacao, "Revise a opção.",
                new Dictionary<string, string[]> { ["tipo"] = ["No orçamento só é possível cadastrar cor da peça, cores da arte ou local de aplicação."] });
        var limite = Limite(tipo);
        if (string.IsNullOrWhiteSpace(r.Nome) || r.Nome.Trim().Length > limite)
            throw new ValidacaoException(CodigosErro.Validacao, "Revise a opção.",
                new Dictionary<string, string[]> { ["nome"] = [$"Informe um nome com até {limite} caracteres."] });
        var nome = r.Nome.Trim();
        var chave = TextoBusca.Chave(nome);
        var doTipo = (await repo.OpcoesAsync(false, ct)).Where(x => x.Tipo == tipo).ToList();
        if (Existente(doTipo) is { } existente) return (Usar(existente), false);
        var opcao = OpcaoCatalogo.Criar(tipo, nome, Math.Min(9999, doTipo.Count == 0 ? 0 : doTipo.Max(x => x.Ordem) + 1));
        if (await repo.GravarOpcaoNovaAsync(opcao, ct)) return (Mapear(opcao), true);
        // Corrida: outro cadastro simultâneo gravou a mesma opção entre a leitura e a gravação. Relê e aplica a mesma regra.
        var vencedora = Existente((await repo.OpcoesAsync(false, ct)).Where(x => x.Tipo == tipo).ToList())
            ?? throw new ConflitoException(CodigosErro.RegistroDuplicado, "Já existe uma opção desse tipo com o mesmo nome.");
        return (Usar(vencedora), false);

        OpcaoCatalogo? Existente(IEnumerable<OpcaoCatalogo> opcoes) =>
            opcoes.Where(x => x.Chave == chave || x.NomeNormalizado == nome.ToUpperInvariant()).OrderByDescending(x => x.Ativo).FirstOrDefault();
        static OpcaoCatalogoDto Usar(OpcaoCatalogo existente) => existente.Ativo
            ? Mapear(existente)
            : throw new ConflitoException(CodigosErro.RegistroDuplicado, "Essa opção já existe, mas está inativa. Peça ao Administrador para reativá-la em Configurações.",
                new Dictionary<string, string[]> { ["nome"] = ["Opção inativa: reative em Configurações."] });
    }

    private static int Limite(TipoOpcaoCatalogo tipo) =>
        tipo is TipoOpcaoCatalogo.CategoriaProduto or TipoOpcaoCatalogo.CategoriaMateriaPrima or TipoOpcaoCatalogo.CorPeca ? 50 : 100;

    private static OpcaoCatalogoDto Mapear(OpcaoCatalogo x) => new(x.Id, x.Tipo, x.Nome, x.Ativo, x.Ordem, x.Versao);
}

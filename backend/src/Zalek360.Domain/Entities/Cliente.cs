using System.Text.RegularExpressions;
using Zalek360.Domain.Common;
using Zalek360.Domain.Enums;

namespace Zalek360.Domain.Entities;

public sealed record DadosEnderecoCliente(
    Guid? Id, TipoEnderecoCliente? Tipo, string? Apelido, string? Cep, string? Logradouro, string? Numero,
    string? Complemento, string? Bairro, string? Cidade, string? Uf, bool Principal);

public sealed record DadosContatoCliente(
    Guid? Id, string? Nome, string? Cargo, string? Telefone, string? WhatsApp, string? Email, bool Principal);

/// <summary>
/// Dados do cadastro. Enderecos/Contatos nulos = compatibilidade: os campos planos montam o endereço e o contato
/// principais (os demais são mantidos). Com as listas, os campos planos de endereço/contato são ignorados.
/// </summary>
public sealed record DadosCliente(
    TipoPessoa? TipoPessoa,
    string? Documento,
    string? NomeRazaoSocial,
    string? NomeFantasia,
    string? InscricaoEstadual,
    string? ContatoNome,
    string? ContatoCargo,
    string? Telefone,
    string? WhatsApp,
    string? Email,
    string? Cep,
    string? Logradouro,
    string? Numero,
    string? Complemento,
    string? Bairro,
    string? Cidade,
    string? Uf,
    IReadOnlyList<DadosEnderecoCliente>? Enderecos = null,
    IReadOnlyList<DadosContatoCliente>? Contatos = null);

/// <summary>UC01 — Cliente PF ou PJ. RN1: precisa existir antes do orçamento. RN2: CPF/CNPJ único.</summary>
public class Cliente : RaizAgregado
{
    public static readonly string[] Ufs =
    {
        "AC","AL","AP","AM","BA","CE","DF","ES","GO","MA","MT","MS","MG","PA","PB",
        "PR","PE","PI","RJ","RN","RS","RO","RR","SC","SP","SE","TO"
    };

    internal static readonly Regex EmailRegex = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);

    private readonly List<EnderecoCliente> _enderecos = new();
    private readonly List<ContatoCliente> _contatos = new();

    public TipoPessoa TipoPessoa { get; private set; }
    /// <summary>CPF (11) ou CNPJ (14) somente com dígitos.</summary>
    public string Documento { get; private set; } = string.Empty;
    public string NomeRazaoSocial { get; private set; } = string.Empty;
    public string? NomeFantasia { get; private set; }
    public string? InscricaoEstadual { get; private set; }
    // Colunas planas: espelho do contato e do endereço principais (consumidores antigos continuam lendo daqui).
    public string? ContatoNome { get; private set; }
    public string? ContatoCargo { get; private set; }
    public string? Telefone { get; private set; }
    public string? WhatsApp { get; private set; }
    public string? Email { get; private set; }
    public string? EnderecoCep { get; private set; }
    public string? EnderecoLogradouro { get; private set; }
    public string? EnderecoNumero { get; private set; }
    public string? EnderecoComplemento { get; private set; }
    public string? EnderecoBairro { get; private set; }
    public string? EnderecoCidade { get; private set; }
    public string? EnderecoUf { get; private set; }
    /// <summary>
    /// Termos separados por espaço, nesta ordem: razão social, fantasia e contato principal (normalizados), e-mail, documento,
    /// telefone e WhatsApp (como gravados), inscrição estadual e cidade principal (normalizadas), dígitos da IE; depois, por
    /// ordem, logradouro, bairro e cidade de cada endereço e nome (normalizado), e-mail, telefone e WhatsApp de cada contato.
    /// Termos vazios são omitidos. Os backfills das migrations de busca repetem esta composição (paridade testada).
    /// </summary>
    public string BuscaNormalizada { get; private set; } = string.Empty;

    public IReadOnlyCollection<EnderecoCliente> Enderecos => _enderecos;
    public IReadOnlyCollection<ContatoCliente> Contatos => _contatos;

    private Cliente() { }

    public string NomeExibicao =>
        TipoPessoa == TipoPessoa.PessoaJuridica && !string.IsNullOrWhiteSpace(NomeFantasia) ? NomeFantasia! : NomeRazaoSocial;

    public string? CidadeUf =>
        EnderecoCidade is null ? null : EnderecoUf is null ? EnderecoCidade : $"{EnderecoCidade}/{EnderecoUf}";

    public EnderecoCliente? EnderecoPrincipal => _enderecos.FirstOrDefault(e => e.Principal);
    public ContatoCliente? ContatoPrincipal => _contatos.FirstOrDefault(c => c.Principal);

    public static Cliente Criar(DadosCliente dados, DateTime agoraUtc, Guid usuarioId, Guid? id = null)
    {
        var cliente = new Cliente { Id = id ?? Guid.NewGuid() };
        cliente.Aplicar(dados);
        cliente.MarcarCriacao(agoraUtc, usuarioId);
        cliente.RegistrarHistorico(HistoricoEvento.Criar(
            EscopoHistorico.Cliente, TipoEventoHistorico.ClienteCadastrado, cliente.Id, null, null,
            "Cliente cadastrado",
            $"{cliente.NomeExibicao} · {DocumentoFiscal.Rotulo(cliente.TipoPessoa)} {DocumentoFiscal.Formatar(cliente.Documento)}",
            agoraUtc, agoraUtc, usuarioId));
        return cliente;
    }

    public void Atualizar(DadosCliente dados, DateTime agoraUtc, Guid usuarioId)
    {
        var antes = (Documento, NomeRazaoSocial, NomeFantasia, Telefone, WhatsApp, Email, EnderecoCidade,
            Enderecos: AssinaturaEnderecos(), Contatos: AssinaturaContatos());
        Aplicar(dados);
        MarcarAlteracao(agoraUtc, usuarioId);
        IncrementarVersao();

        var alterados = new List<string>();
        if (antes.Documento != Documento) alterados.Add(DocumentoFiscal.Rotulo(TipoPessoa));
        if (antes.NomeRazaoSocial != NomeRazaoSocial || antes.NomeFantasia != NomeFantasia) alterados.Add("nome");
        if (antes.Telefone != Telefone || antes.WhatsApp != WhatsApp || antes.Email != Email) alterados.Add("contato");
        if (antes.EnderecoCidade != EnderecoCidade) alterados.Add("endereço");
        if (antes.Enderecos != AssinaturaEnderecos()) alterados.Add("endereços");
        if (antes.Contatos != AssinaturaContatos()) alterados.Add("contatos");
        RegistrarHistorico(HistoricoEvento.Criar(
            EscopoHistorico.Cliente, TipoEventoHistorico.ClienteAtualizado, Id, null, null,
            "Cadastro atualizado",
            alterados.Count > 0 ? "Campos alterados: " + string.Join(", ", alterados) : null,
            agoraUtc, agoraUtc, usuarioId));
    }

    /// <summary>Validação completa, devolvendo todos os erros por campo (UI destaca os campos, como no protótipo).</summary>
    public static IReadOnlyDictionary<string, string[]> Validar(DadosCliente d)
    {
        var erros = new ColetorErros();
        if (d.TipoPessoa is null)
        {
            erros.Adicionar("tipoPessoa", "Selecione o tipo de pessoa.");
            return erros.ParaDicionario();
        }

        var pf = d.TipoPessoa == TipoPessoa.PessoaFisica;
        var doc = DocumentoFiscal.Normalizar(d.Documento);
        if (doc.Length == 0)
            erros.Adicionar("documento", pf ? "Informe o CPF." : "Informe o CNPJ.");
        else if (!DocumentoFiscal.Valido(d.TipoPessoa.Value, doc))
            erros.Adicionar("documento", pf ? "CPF inválido. Confira os dígitos." : "CNPJ inválido. Confira os dígitos.");

        var nome = TextoOpcional.Limpar(d.NomeRazaoSocial);
        if (nome is null) erros.Adicionar("nomeRazaoSocial", pf ? "Informe o nome completo." : "Informe a razão social.");
        else if (nome.Length > 150) erros.Adicionar("nomeRazaoSocial", "Use no máximo 150 caracteres.");

        if ((TextoOpcional.Limpar(d.NomeFantasia)?.Length ?? 0) > 100) erros.Adicionar("nomeFantasia", "Use no máximo 100 caracteres.");
        if ((TextoOpcional.Limpar(d.InscricaoEstadual)?.Length ?? 0) > 20) erros.Adicionar("inscricaoEstadual", "Use no máximo 20 caracteres.");

        if (d.Contatos is null)
        {
            ContatoCliente.Validar(erros, "", d.ContatoNome, d.ContatoCargo, d.Telefone, d.WhatsApp, d.Email, nomes: ("contatoNome", "contatoCargo"));
            if (!ContatoCliente.TemMeio(d.Telefone, d.WhatsApp, d.Email))
                erros.Adicionar("contato", "Informe ao menos um meio de contato.");
        }
        else
        {
            for (var i = 0; i < d.Contatos.Count; i++)
            {
                var c = d.Contatos[i];
                var prefixo = $"contatos[{i}].";
                if (ContatoCliente.Vazio(c.Nome, c.Cargo, c.Telefone, c.WhatsApp, c.Email))
                    erros.Adicionar($"contatos[{i}]", "Preencha o contato ou remova-o da lista.");
                ContatoCliente.Validar(erros, prefixo, c.Nome, c.Cargo, c.Telefone, c.WhatsApp, c.Email, nomes: ("nome", "cargo"));
            }
            if (d.Contatos.Count(c => c.Principal) > 1) erros.Adicionar("contatos", "Marque apenas um contato principal.");
            if (!d.Contatos.Any(c => ContatoCliente.TemMeio(c.Telefone, c.WhatsApp, c.Email)))
                erros.Adicionar("contatos", "Informe ao menos um meio de contato (telefone, WhatsApp ou e-mail) em algum contato.");
            ValidarIds(erros, "contatos", d.Contatos.Select(c => c.Id));
        }

        if (d.Enderecos is null)
            EnderecoCliente.Validar(erros, "", d.Cep, d.Logradouro, d.Numero, d.Complemento, d.Bairro, d.Cidade, d.Uf, null);
        else
        {
            for (var i = 0; i < d.Enderecos.Count; i++)
            {
                var e = d.Enderecos[i];
                if (EnderecoCliente.Vazio(e.Cep, e.Logradouro, e.Numero, e.Complemento, e.Bairro, e.Cidade, e.Uf))
                    erros.Adicionar($"enderecos[{i}]", "Preencha o endereço ou remova-o da lista.");
                EnderecoCliente.Validar(erros, $"enderecos[{i}].", e.Cep, e.Logradouro, e.Numero, e.Complemento, e.Bairro, e.Cidade, e.Uf, e.Apelido);
            }
            if (d.Enderecos.Count(e => e.Principal) > 1) erros.Adicionar("enderecos", "Marque apenas um endereço principal.");
            ValidarIds(erros, "enderecos", d.Enderecos.Select(e => e.Id));
        }

        return erros.ParaDicionario();
    }

    private static void ValidarIds(ColetorErros erros, string lista, IEnumerable<Guid?> ids)
    {
        var informados = ids.Where(x => x.HasValue).Select(x => x!.Value).ToList();
        if (informados.Count != informados.Distinct().Count()) erros.Adicionar(lista, "Há itens repetidos na lista.");
    }

    private void Aplicar(DadosCliente d)
    {
        var erros = Validar(d);
        if (erros.Count > 0)
            throw new DomainException(CodigosErro.ClienteDadosInvalidos, "Corrija os campos destacados.", CategoriaErro.Validacao, erros);

        TipoPessoa = d.TipoPessoa!.Value;
        var pj = TipoPessoa == TipoPessoa.PessoaJuridica;
        Documento = DocumentoFiscal.Normalizar(d.Documento);
        NomeRazaoSocial = d.NomeRazaoSocial!.Trim();
        NomeFantasia = pj ? TextoOpcional.Limpar(d.NomeFantasia) : null;
        InscricaoEstadual = pj ? TextoOpcional.Limpar(d.InscricaoEstadual) : null;

        SincronizarEnderecos(d.Enderecos ?? EnderecosDosCamposPlanos(d));
        SincronizarContatos(d.Contatos ?? ContatosDosCamposPlanos(d, pj));
        Espelhar(pj);
        AtualizarBusca();
    }

    /// <summary>Compatibilidade: os campos planos definem o principal; os demais endereços continuam como estão.</summary>
    private List<DadosEnderecoCliente> EnderecosDosCamposPlanos(DadosCliente d)
    {
        var lista = new List<DadosEnderecoCliente>();
        var principal = EnderecoPrincipal;
        if (!EnderecoCliente.Vazio(d.Cep, d.Logradouro, d.Numero, d.Complemento, d.Bairro, d.Cidade, d.Uf))
            lista.Add(new(principal?.Id, principal?.Tipo ?? TipoEnderecoCliente.Principal, principal?.Apelido, d.Cep, d.Logradouro,
                d.Numero, d.Complemento, d.Bairro, d.Cidade, d.Uf, true));
        lista.AddRange(_enderecos.Where(e => !e.Principal).OrderBy(e => e.Ordem).Select(e => new DadosEnderecoCliente(
            e.Id, e.Tipo, e.Apelido, e.Cep, e.Logradouro, e.Numero, e.Complemento, e.Bairro, e.Cidade, e.Uf, false)));
        return lista;
    }

    private List<DadosContatoCliente> ContatosDosCamposPlanos(DadosCliente d, bool pj)
    {
        var lista = new List<DadosContatoCliente>();
        var principal = ContatoPrincipal;
        var nome = pj ? d.ContatoNome : null;
        var cargo = pj ? d.ContatoCargo : null;
        if (!ContatoCliente.Vazio(nome, cargo, d.Telefone, d.WhatsApp, d.Email))
            lista.Add(new(principal?.Id, nome, cargo, d.Telefone, d.WhatsApp, d.Email, true));
        lista.AddRange(_contatos.Where(c => !c.Principal).OrderBy(c => c.Ordem).Select(c => new DadosContatoCliente(
            c.Id, c.Nome, c.Cargo, c.Telefone, c.WhatsApp, c.Email, false)));
        return lista;
    }

    /// <summary>Exatamente um principal: o marcado ou, se nenhum (ex.: o principal foi removido), o primeiro da lista.</summary>
    private static int IndicePrincipal<T>(IReadOnlyList<T> itens, Func<T, bool> principal)
    {
        for (var i = 0; i < itens.Count; i++) if (principal(itens[i])) return i;
        return itens.Count > 0 ? 0 : -1;
    }

    private void SincronizarEnderecos(IReadOnlyList<DadosEnderecoCliente> itens)
    {
        var indicePrincipal = IndicePrincipal(itens, x => x.Principal);
        var mantidos = new HashSet<Guid>();
        for (var i = 0; i < itens.Count; i++)
        {
            var dado = itens[i];
            var existente = dado.Id is { } id ? _enderecos.FirstOrDefault(e => e.Id == id) : null;
            if (dado.Id.HasValue && existente is null)
                throw ItemDesconhecido($"enderecos[{i}].id", "Este endereço não pertence ao cliente. Recarregue a página.");
            var principal = i == indicePrincipal;
            if (existente is null)
            {
                existente = EnderecoCliente.Criar(Id, dado, principal, i);
                _enderecos.Add(existente);
            }
            else existente.Atualizar(dado, principal, i);
            mantidos.Add(existente.Id);
        }
        _enderecos.RemoveAll(e => !mantidos.Contains(e.Id));
    }

    private void SincronizarContatos(IReadOnlyList<DadosContatoCliente> itens)
    {
        var indicePrincipal = IndicePrincipal(itens, x => x.Principal);
        var mantidos = new HashSet<Guid>();
        for (var i = 0; i < itens.Count; i++)
        {
            var dado = itens[i];
            var existente = dado.Id is { } id ? _contatos.FirstOrDefault(c => c.Id == id) : null;
            if (dado.Id.HasValue && existente is null)
                throw ItemDesconhecido($"contatos[{i}].id", "Este contato não pertence ao cliente. Recarregue a página.");
            var principal = i == indicePrincipal;
            if (existente is null)
            {
                existente = ContatoCliente.Criar(Id, dado, principal, i);
                _contatos.Add(existente);
            }
            else existente.Atualizar(dado, principal, i);
            mantidos.Add(existente.Id);
        }
        _contatos.RemoveAll(c => !mantidos.Contains(c.Id));
    }

    private static DomainException ItemDesconhecido(string campo, string mensagem) =>
        new(CodigosErro.ClienteDadosInvalidos, "Corrija os campos destacados.", CategoriaErro.Validacao,
            new Dictionary<string, string[]> { [campo] = new[] { mensagem } });

    private void Espelhar(bool pj)
    {
        var c = ContatoPrincipal;
        ContatoNome = pj ? c?.Nome : null;
        ContatoCargo = pj ? c?.Cargo : null;
        Telefone = c?.Telefone;
        WhatsApp = c?.WhatsApp;
        Email = c?.Email;
        var e = EnderecoPrincipal;
        EnderecoCep = e?.Cep;
        EnderecoLogradouro = e?.Logradouro;
        EnderecoNumero = e?.Numero;
        EnderecoComplemento = e?.Complemento;
        EnderecoBairro = e?.Bairro;
        EnderecoCidade = e?.Cidade;
        EnderecoUf = e?.Uf;
    }

    private void AtualizarBusca()
    {
        var termos = new List<string>
        {
            TextoBusca.Normalizar(NomeRazaoSocial), TextoBusca.Normalizar(NomeFantasia), TextoBusca.Normalizar(ContatoNome),
            Email ?? string.Empty, Documento, Telefone ?? string.Empty, WhatsApp ?? string.Empty,
            TextoBusca.Normalizar(InscricaoEstadual), TextoBusca.Normalizar(EnderecoCidade), TextoBusca.SomenteDigitos(InscricaoEstadual)
        };
        foreach (var e in _enderecos.OrderBy(x => x.Ordem))
            termos.AddRange(new[] { TextoBusca.Normalizar(e.Logradouro), TextoBusca.Normalizar(e.Bairro), TextoBusca.Normalizar(e.Cidade) });
        foreach (var c in _contatos.OrderBy(x => x.Ordem))
            termos.AddRange(new[] { TextoBusca.Normalizar(c.Nome), c.Email ?? string.Empty, c.Telefone ?? string.Empty, c.WhatsApp ?? string.Empty });
        BuscaNormalizada = string.Join(' ', termos.Where(s => s.Length > 0));
    }

    private string AssinaturaEnderecos() => string.Join("|", _enderecos.OrderBy(x => x.Ordem).Select(e =>
        $"{e.Id}:{e.Tipo}:{e.Apelido}:{e.Cep}:{e.Logradouro}:{e.Numero}:{e.Complemento}:{e.Bairro}:{e.Cidade}:{e.Uf}:{e.Principal}"));

    private string AssinaturaContatos() => string.Join("|", _contatos.OrderBy(x => x.Ordem).Select(c =>
        $"{c.Id}:{c.Nome}:{c.Cargo}:{c.Telefone}:{c.WhatsApp}:{c.Email}:{c.Principal}"));
}

using Zalek360.Domain.Common;
using Zalek360.Domain.Enums;

namespace Zalek360.Domain.Entities;

/// <summary>Endereço do cliente (item 1). Exatamente um principal por cliente com endereços; o principal é espelhado em clientes.</summary>
public sealed class EnderecoCliente : Entidade
{
    public Guid ClienteId { get; private set; }
    public TipoEnderecoCliente Tipo { get; private set; }
    public string? Apelido { get; private set; }
    public string? Cep { get; private set; }
    public string? Logradouro { get; private set; }
    public string? Numero { get; private set; }
    public string? Complemento { get; private set; }
    public string? Bairro { get; private set; }
    public string? Cidade { get; private set; }
    public string? Uf { get; private set; }
    public bool Principal { get; private set; }
    public int Ordem { get; private set; }

    private EnderecoCliente() { }

    internal static EnderecoCliente Criar(Guid clienteId, DadosEnderecoCliente d, bool principal, int ordem)
    {
        var endereco = new EnderecoCliente { ClienteId = clienteId };
        endereco.Atualizar(d, principal, ordem);
        return endereco;
    }

    internal void Atualizar(DadosEnderecoCliente d, bool principal, int ordem)
    {
        Tipo = d.Tipo ?? (principal ? TipoEnderecoCliente.Principal : TipoEnderecoCliente.Outro);
        Apelido = TextoOpcional.Limpar(d.Apelido);
        Cep = TextoOpcional.Limpar(TextoBusca.SomenteDigitos(d.Cep));
        Logradouro = TextoOpcional.Limpar(d.Logradouro);
        Numero = TextoOpcional.Limpar(d.Numero);
        Complemento = TextoOpcional.Limpar(d.Complemento);
        Bairro = TextoOpcional.Limpar(d.Bairro);
        Cidade = TextoOpcional.Limpar(d.Cidade);
        Uf = TextoOpcional.Limpar(d.Uf)?.ToUpperInvariant();
        Principal = principal;
        Ordem = ordem;
    }

    internal static bool Vazio(params string?[] campos) => campos.All(c => TextoOpcional.Limpar(c) is null);

    /// <summary>Mesmas regras do endereço plano; <paramref name="prefixo"/> "" (campos planos) ou "enderecos[i].".</summary>
    internal static void Validar(ColetorErros erros, string prefixo, string? cep, string? logradouro, string? numero, string? complemento,
        string? bairro, string? cidade, string? uf, string? apelido)
    {
        var digitosCep = TextoBusca.SomenteDigitos(cep);
        if (digitosCep.Length > 0 && digitosCep.Length != 8) erros.Adicionar(prefixo + "cep", "CEP inválido.");
        var ufNormalizada = TextoOpcional.Limpar(uf)?.ToUpperInvariant();
        if (ufNormalizada is not null && !Cliente.Ufs.Contains(ufNormalizada)) erros.Adicionar(prefixo + "uf", "UF inválida.");
        foreach (var (valor, maximo, campo) in new[]
        {
            (logradouro, 150, "logradouro"), (cidade, 100, "cidade"), (numero, 20, "numero"), (complemento, 100, "complemento"),
            (bairro, 100, "bairro"), (apelido, 60, "apelido")
        })
            if ((TextoOpcional.Limpar(valor)?.Length ?? 0) > maximo) erros.Adicionar(prefixo + campo, $"Use no máximo {maximo} caracteres.");
    }

    /// <summary>"Rua X, 10 - Sala 2 - Centro - Joinville/SC - CEP 89201-000"; null quando vazio.</summary>
    public string? Formatado()
    {
        var rua = string.Join(", ", new[] { Logradouro, Numero }.Where(x => x is not null));
        var cidadeUf = Cidade is null ? Uf : Uf is null ? Cidade : $"{Cidade}/{Uf}";
        var cep = Cep is { Length: 8 } c ? $"CEP {c[..5]}-{c[5..]}" : null;
        var partes = new[] { rua.Length > 0 ? rua : null, Complemento, Bairro, cidadeUf, cep }.Where(x => x is not null).ToArray();
        return partes.Length == 0 ? null : string.Join(" - ", partes);
    }
}

/// <summary>Contato do cliente (item 1). Exatamente um principal por cliente com contatos; o principal é espelhado em clientes.</summary>
public sealed class ContatoCliente : Entidade
{
    public Guid ClienteId { get; private set; }
    public string? Nome { get; private set; }
    public string? Cargo { get; private set; }
    public string? Telefone { get; private set; }
    public string? WhatsApp { get; private set; }
    public string? Email { get; private set; }
    public bool Principal { get; private set; }
    public int Ordem { get; private set; }

    private ContatoCliente() { }

    internal static ContatoCliente Criar(Guid clienteId, DadosContatoCliente d, bool principal, int ordem)
    {
        var contato = new ContatoCliente { ClienteId = clienteId };
        contato.Atualizar(d, principal, ordem);
        return contato;
    }

    internal void Atualizar(DadosContatoCliente d, bool principal, int ordem)
    {
        Nome = TextoOpcional.Limpar(d.Nome);
        Cargo = TextoOpcional.Limpar(d.Cargo);
        Telefone = TextoOpcional.Limpar(TextoBusca.SomenteDigitos(d.Telefone));
        WhatsApp = TextoOpcional.Limpar(TextoBusca.SomenteDigitos(d.WhatsApp));
        Email = TextoOpcional.Limpar(d.Email)?.ToLowerInvariant();
        Principal = principal;
        Ordem = ordem;
    }

    internal static bool Vazio(params string?[] campos) => campos.All(c => TextoOpcional.Limpar(c) is null);

    internal static bool TemMeio(string? telefone, string? whatsapp, string? email) =>
        TextoBusca.SomenteDigitos(telefone).Length > 0 || TextoBusca.SomenteDigitos(whatsapp).Length > 0 || TextoOpcional.Limpar(email) is not null;

    /// <summary>Mesmas regras do contato plano; <paramref name="prefixo"/> "" (campos planos) ou "contatos[i].".</summary>
    internal static void Validar(ColetorErros erros, string prefixo, string? nome, string? cargo, string? telefone, string? whatsapp,
        string? email, (string Nome, string Cargo) nomes)
    {
        if ((TextoOpcional.Limpar(nome)?.Length ?? 0) > 100) erros.Adicionar(prefixo + nomes.Nome, "Use no máximo 100 caracteres.");
        if ((TextoOpcional.Limpar(cargo)?.Length ?? 0) > 60) erros.Adicionar(prefixo + nomes.Cargo, "Use no máximo 60 caracteres.");
        var tel = TextoBusca.SomenteDigitos(telefone);
        var wa = TextoBusca.SomenteDigitos(whatsapp);
        if (tel.Length > 0 && tel.Length is < 10 or > 11) erros.Adicionar(prefixo + "telefone", "Telefone inválido. Use DDD + número.");
        if (wa.Length > 0 && wa.Length is < 10 or > 11) erros.Adicionar(prefixo + "whatsApp", "WhatsApp inválido. Use DDD + número.");
        var mail = TextoOpcional.Limpar(email);
        if (mail is not null && (mail.Length > 150 || !Cliente.EmailRegex.IsMatch(mail))) erros.Adicionar(prefixo + "email", "E-mail inválido.");
    }
}

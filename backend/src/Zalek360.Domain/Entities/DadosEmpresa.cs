using System.Text.RegularExpressions;
using Zalek360.Domain.Common;
using Zalek360.Domain.Enums;

namespace Zalek360.Domain.Entities;

public sealed record DadosEmpresaEntrada(
    string? NomeFantasia, string? RazaoSocial, string? Cnpj, string? InscricaoEstadual,
    string? Cep, string? Logradouro, string? Numero, string? Complemento, string? Bairro, string? Cidade, string? Uf,
    string? Telefone, string? WhatsApp, string? Email, string? Site, Guid? LogoAnexoId);

/// <summary>
/// Identificação da empresa usada no PDF e na proposta (item 4). Linha única (<see cref="IdUnico"/>), todos os campos
/// opcionais; campo vazio no banco usa o valor de Empresa__* como reserva.
/// </summary>
public sealed class DadosEmpresa : Entidade
{
    public static readonly Guid IdUnico = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Regex EmailRegex = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled);

    public string? NomeFantasia { get; private set; }
    public string? RazaoSocial { get; private set; }
    /// <summary>CNPJ somente com dígitos.</summary>
    public string? Cnpj { get; private set; }
    public string? InscricaoEstadual { get; private set; }
    public string? Cep { get; private set; }
    public string? Logradouro { get; private set; }
    public string? Numero { get; private set; }
    public string? Complemento { get; private set; }
    public string? Bairro { get; private set; }
    public string? Cidade { get; private set; }
    public string? Uf { get; private set; }
    public string? Telefone { get; private set; }
    public string? WhatsApp { get; private set; }
    public string? Email { get; private set; }
    public string? Site { get; private set; }
    public Guid? LogoAnexoId { get; private set; }
    public int Versao { get; private set; }
    public DateTime? AtualizadoEm { get; private set; }
    public Guid? AtualizadoPorId { get; private set; }

    private DadosEmpresa() { }

    /// <summary>Configurado quando nome fantasia ou razão social estão preenchidos no banco.</summary>
    public bool Configurado => NomeFantasia is not null || RazaoSocial is not null;

    public static DadosEmpresa Criar(DadosEmpresaEntrada dados, DateTime agoraUtc, Guid? usuarioId)
    {
        var empresa = new DadosEmpresa { Id = IdUnico };
        empresa.Aplicar(dados, agoraUtc, usuarioId);
        return empresa;
    }

    public void Atualizar(DadosEmpresaEntrada dados, DateTime agoraUtc, Guid? usuarioId) => Aplicar(dados, agoraUtc, usuarioId);

    public static IReadOnlyDictionary<string, string[]> Validar(DadosEmpresaEntrada d)
    {
        var e = new ColetorErros();
        void Tamanho(string? valor, int maximo, string campo)
        {
            if ((TextoOpcional.Limpar(valor)?.Length ?? 0) > maximo) e.Adicionar(campo, $"Use no máximo {maximo} caracteres.");
        }
        Tamanho(d.NomeFantasia, 100, "nomeFantasia");
        Tamanho(d.RazaoSocial, 150, "razaoSocial");
        Tamanho(d.InscricaoEstadual, 20, "inscricaoEstadual");
        Tamanho(d.Logradouro, 150, "logradouro");
        Tamanho(d.Numero, 20, "numero");
        Tamanho(d.Complemento, 100, "complemento");
        Tamanho(d.Bairro, 100, "bairro");
        Tamanho(d.Cidade, 100, "cidade");
        Tamanho(d.Site, 150, "site");

        var cnpj = TextoBusca.SomenteDigitos(d.Cnpj);
        if (cnpj.Length > 0 && !DocumentoFiscal.Valido(TipoPessoa.PessoaJuridica, cnpj)) e.Adicionar("cnpj", "CNPJ inválido. Confira os dígitos.");
        else if (cnpj.Length == 0 && TextoOpcional.Limpar(d.Cnpj) is not null) e.Adicionar("cnpj", "CNPJ inválido. Confira os dígitos.");
        var cep = TextoBusca.SomenteDigitos(d.Cep);
        if (TextoOpcional.Limpar(d.Cep) is not null && cep.Length != 8) e.Adicionar("cep", "CEP inválido.");
        var uf = TextoOpcional.Limpar(d.Uf)?.ToUpperInvariant();
        if (uf is not null && !Cliente.Ufs.Contains(uf)) e.Adicionar("uf", "UF inválida.");
        foreach (var (valor, campo, rotulo) in new[] { (d.Telefone, "telefone", "Telefone"), (d.WhatsApp, "whatsApp", "WhatsApp") })
        {
            var digitos = TextoBusca.SomenteDigitos(valor);
            if (TextoOpcional.Limpar(valor) is not null && digitos.Length is < 10 or > 11) e.Adicionar(campo, $"{rotulo} inválido. Use DDD + número.");
        }
        var email = TextoOpcional.Limpar(d.Email);
        if (email is not null && (email.Length > 150 || !EmailRegex.IsMatch(email))) e.Adicionar("email", "E-mail inválido.");
        return e.ParaDicionario();
    }

    private void Aplicar(DadosEmpresaEntrada d, DateTime agoraUtc, Guid? usuarioId)
    {
        var erros = Validar(d);
        if (erros.Count > 0)
            throw new DomainException(CodigosErro.Validacao, "Corrija os campos destacados.", CategoriaErro.Validacao, erros);
        NomeFantasia = TextoOpcional.Limpar(d.NomeFantasia);
        RazaoSocial = TextoOpcional.Limpar(d.RazaoSocial);
        Cnpj = TextoOpcional.Limpar(TextoBusca.SomenteDigitos(d.Cnpj));
        InscricaoEstadual = TextoOpcional.Limpar(d.InscricaoEstadual);
        Cep = TextoOpcional.Limpar(TextoBusca.SomenteDigitos(d.Cep));
        Logradouro = TextoOpcional.Limpar(d.Logradouro);
        Numero = TextoOpcional.Limpar(d.Numero);
        Complemento = TextoOpcional.Limpar(d.Complemento);
        Bairro = TextoOpcional.Limpar(d.Bairro);
        Cidade = TextoOpcional.Limpar(d.Cidade);
        Uf = TextoOpcional.Limpar(d.Uf)?.ToUpperInvariant();
        Telefone = TextoOpcional.Limpar(TextoBusca.SomenteDigitos(d.Telefone));
        WhatsApp = TextoOpcional.Limpar(TextoBusca.SomenteDigitos(d.WhatsApp));
        Email = TextoOpcional.Limpar(d.Email)?.ToLowerInvariant();
        Site = TextoOpcional.Limpar(d.Site);
        LogoAnexoId = d.LogoAnexoId;
        AtualizadoEm = agoraUtc;
        AtualizadoPorId = usuarioId;
        Versao++;
    }

    /// <summary>Endereço em uma linha ("Rua X, 10 - Sala 2 - Centro - Joinville/SC - CEP 89201-000"); null se vazio.</summary>
    public string? EnderecoFormatado()
    {
        var rua = string.Join(", ", new[] { Logradouro, Numero }.Where(x => x is not null));
        var cidadeUf = Cidade is null ? Uf : Uf is null ? Cidade : $"{Cidade}/{Uf}";
        var cep = Cep is { Length: 8 } c ? $"CEP {c[..5]}-{c[5..]}" : null;
        var partes = new[] { rua.Length > 0 ? rua : null, Complemento, Bairro, cidadeUf, cep }.Where(x => x is not null).ToArray();
        return partes.Length == 0 ? null : string.Join(" - ", partes);
    }
}

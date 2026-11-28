namespace Zalek360.Application.Dtos;

/// <summary>PUT /api/configuracoes/empresa. Todos os campos são opcionais; Versao = versão em edição (0 antes do primeiro salvamento).</summary>
public sealed record DadosEmpresaRequest(
    string? NomeFantasia, string? RazaoSocial, string? Cnpj, string? InscricaoEstadual,
    string? Cep, string? Logradouro, string? Numero, string? Complemento, string? Bairro, string? Cidade, string? Uf,
    string? Telefone, string? WhatsApp, string? Email, string? Site, Guid? LogoAnexoId, int? Versao);

/// <summary>
/// GET/PUT /api/configuracoes/empresa (Administrador): valores gravados no banco (nulos = não informados) e, em
/// <see cref="Efetivo"/>, o que o PDF e a proposta usam (banco → Empresa__* → vazio, campo a campo).
/// </summary>
public sealed record DadosEmpresaDto(
    string? NomeFantasia, string? RazaoSocial, string? Cnpj, string? InscricaoEstadual,
    string? Cep, string? Logradouro, string? Numero, string? Complemento, string? Bairro, string? Cidade, string? Uf,
    string? Telefone, string? WhatsApp, string? Email, string? Site, Guid? LogoAnexoId, AnexoDto? Logo,
    int Versao, DateTime? AtualizadoEm, string? AtualizadoPor, bool Configurado, EmpresaPublicaDto Efetivo);

/// <summary>GET /api/empresa (Operação): dados públicos efetivos. Configurado = nome fantasia ou razão social gravados no banco.</summary>
public sealed record EmpresaPublicaDto(
    string NomeFantasia, string? RazaoSocial, string? Cnpj, string? InscricaoEstadual, string? Endereco,
    string? Telefone, string? WhatsApp, string? Email, string? Site, Guid? LogoAnexoId, bool Configurado);

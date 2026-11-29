using Zalek360.Application.Common;
using Zalek360.Application.Dtos;
using Zalek360.Application.Interfaces;
using Zalek360.Domain.Common;
using Zalek360.Domain.Entities;

namespace Zalek360.Application.Services;

/// <summary>
/// Dados da empresa (item 4). Precedência campo a campo: valor gravado no banco → Empresa__* (<see cref="EmpresaOptions"/>)
/// → vazio. O endereço é um bloco: se qualquer campo de endereço estiver no banco, usa o endereço do banco.
/// </summary>
public sealed class DadosEmpresaService(
    IDadosEmpresaRepository repositorio, IAnexoRepository anexos, IUsuarioRepository usuarios, IFileStorage armazenamento,
    EmpresaOptions reserva, IClock clock, IUsuarioAtual usuario, IUnitOfWork uow)
{
    private const long TamanhoMaximoLogo = 2L * 1024 * 1024;

    public async Task<DadosEmpresaDto> ObterConfiguracaoAsync(CancellationToken ct) =>
        await MapearAsync(await repositorio.ObterAsync(ct), ct);

    public async Task<EmpresaPublicaDto> ObterPublicoAsync(CancellationToken ct) => Publico(await repositorio.ObterAsync(ct));

    public async Task<DadosEmpresaDto> SalvarAsync(DadosEmpresaRequest r, CancellationToken ct)
    {
        await using var transacao = await uow.IniciarTransacaoAsync(ct);
        var atual = await repositorio.ObterAsync(ct);
        Concorrencia.VerificarVersao(atual?.Versao ?? 0, r.Versao);
        var entrada = new DadosEmpresaEntrada(r.NomeFantasia, r.RazaoSocial, r.Cnpj, r.InscricaoEstadual, r.Cep, r.Logradouro, r.Numero,
            r.Complemento, r.Bairro, r.Cidade, r.Uf, r.Telefone, r.WhatsApp, r.Email, r.Site, r.LogoAnexoId);
        var erros = DadosEmpresa.Validar(entrada);
        if (erros.Count > 0) throw new ValidacaoException(CodigosErro.Validacao, "Corrija os campos destacados.", erros);
        if (r.LogoAnexoId is { } logoId && logoId != atual?.LogoAnexoId)
        {
            // Logo pelo fluxo de anexos: upload pendente do próprio usuário, imagem PNG/JPG.
            var anexo = await anexos.ObterPorIdAsync(logoId, ct);
            if (anexo is null || !anexo.Pendente || anexo.CriadoPorId != usuario.Id || !anexo.EhImagem || anexo.TamanhoBytes > TamanhoMaximoLogo)
                throw new ValidacaoException(CodigosErro.Validacao, "Envie o logo como imagem PNG ou JPG de até 2 MB.",
                    new Dictionary<string, string[]> { ["logoAnexoId"] = ["Envie o logo como imagem PNG ou JPG de até 2 MB."] });
        }
        if (atual is null)
        {
            atual = DadosEmpresa.Criar(entrada, clock.AgoraUtc, usuario.Id);
            repositorio.Adicionar(atual);
        }
        else atual.Atualizar(entrada, clock.AgoraUtc, usuario.Id);
        await uow.SaveChangesAsync(ct);
        await transacao.ConfirmarAsync(ct);
        return await MapearAsync(atual, ct);
    }

    /// <summary>
    /// Valores efetivos para o PDF e a proposta, no formato das opções (o PDF nunca quebra: tudo pode ser vazio).
    /// A inscrição estadual não tem reserva em Empresa__*: vem só do banco.
    /// </summary>
    public async Task<(EmpresaOptions Empresa, byte[]? Logo, string? InscricaoEstadual)> ObterParaDocumentoAsync(CancellationToken ct)
    {
        var dados = await repositorio.ObterAsync(ct);
        var efetivo = new EmpresaOptions
        {
            NomeFantasia = Valor(dados?.NomeFantasia, reserva.NomeFantasia) ?? "",
            RazaoSocial = Valor(dados?.RazaoSocial, reserva.RazaoSocial) ?? "",
            Cnpj = Valor(dados?.Cnpj, reserva.Cnpj) ?? "",
            Telefone = Valor(dados?.Telefone, reserva.Telefone) ?? "",
            WhatsApp = Valor(dados?.WhatsApp, reserva.WhatsApp) ?? "",
            Email = Valor(dados?.Email, reserva.Email) ?? "",
            Site = Valor(dados?.Site, reserva.Site) ?? "",
            Endereco = Valor(dados?.EnderecoFormatado(), reserva.Endereco) ?? "",
            CaminhoLogo = reserva.CaminhoLogo,
            TextoRodape = reserva.TextoRodape
        };
        return (efetivo, dados?.LogoAnexoId is { } id ? await LerLogoAsync(id, ct) : null, TextoOpcional.Limpar(dados?.InscricaoEstadual));
    }

    public async Task<string> NomeEmpresaAsync(CancellationToken ct) =>
        Valor((await repositorio.ObterAsync(ct))?.NomeFantasia, reserva.NomeFantasia) ?? "";

    private async Task<byte[]?> LerLogoAsync(Guid id, CancellationToken ct)
    {
        try
        {
            var anexo = await anexos.ObterPorIdAsync(id, ct);
            if (anexo is null || !anexo.EhImagem || anexo.TamanhoBytes > TamanhoMaximoLogo) return null;
            await using var origem = await armazenamento.AbrirLeituraAsync(anexo.ChaveArmazenamento, ct);
            using var memoria = new MemoryStream();
            await origem.CopyToAsync(memoria, ct);
            return memoria.Length <= TamanhoMaximoLogo ? memoria.ToArray() : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Arquivo ausente no armazenamento: o PDF sai sem logo, como antes.
            return null;
        }
    }

    private EmpresaPublicaDto Publico(DadosEmpresa? d) => new(
        Valor(d?.NomeFantasia, reserva.NomeFantasia) ?? "", Valor(d?.RazaoSocial, reserva.RazaoSocial), Valor(d?.Cnpj, reserva.Cnpj),
        d?.InscricaoEstadual, Valor(d?.EnderecoFormatado(), reserva.Endereco), Valor(d?.Telefone, reserva.Telefone),
        Valor(d?.WhatsApp, reserva.WhatsApp), Valor(d?.Email, reserva.Email), Valor(d?.Site, reserva.Site), d?.LogoAnexoId,
        d?.Configurado ?? false);

    private async Task<DadosEmpresaDto> MapearAsync(DadosEmpresa? d, CancellationToken ct)
    {
        var logo = d?.LogoAnexoId is { } id ? await anexos.ObterPorIdAsync(id, ct) : null;
        var autor = d?.AtualizadoPorId is { } uid ? (await usuarios.ObterPorIdAsync(uid, ct))?.Nome : null;
        return new(d?.NomeFantasia, d?.RazaoSocial, d?.Cnpj, d?.InscricaoEstadual, d?.Cep, d?.Logradouro, d?.Numero, d?.Complemento,
            d?.Bairro, d?.Cidade, d?.Uf, d?.Telefone, d?.WhatsApp, d?.Email, d?.Site, d?.LogoAnexoId,
            logo is null ? null : AnexoService.Mapear(logo), d?.Versao ?? 0, d?.AtualizadoEm, autor, d?.Configurado ?? false, Publico(d));
    }

    private static string? Valor(string? banco, string? reservaValor) =>
        TextoOpcional.Limpar(banco) ?? TextoOpcional.Limpar(reservaValor);
}

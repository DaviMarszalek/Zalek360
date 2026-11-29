using Zalek360.Application.Services;
using Zalek360.Domain.Common;
using Zalek360.Domain.Entities;
using Zalek360.Domain.Enums;
using Zalek360.Tests.Suporte;

namespace Zalek360.Tests.Dominio;

/// <summary>Item 9 (M6): chave conservadora e associação de textos livres às listas gerenciáveis.</summary>
public class ListasGerenciaveisTests
{
    [Theory]
    [InlineData("  Azul   MARINHO ", "azul marinho")]
    [InlineData("Peito\tesquerdo", "peito esquerdo")]
    [InlineData("AÇAÍ", "acai")]
    [InlineData("Preta", "preta")]
    public void Chave_normaliza_e_colapsa_espacos_sem_juntar_variacoes(string texto, string chave) =>
        Assert.Equal(chave, TextoBusca.Chave(texto));

    [Fact]
    public void Preto_e_preta_ficam_em_chaves_diferentes() => Assert.NotEqual(TextoBusca.Chave("Preto"), TextoBusca.Chave("preta"));

    [Fact]
    public void Resolver_com_id_usa_o_nome_da_opcao_ativa_do_tipo_e_recusa_inativa_ou_de_outro_tipo()
    {
        var preto = OpcaoCatalogo.Criar(TipoOpcaoCatalogo.CorPeca, "Preto", 0);
        var inativa = OpcaoCatalogo.Criar(TipoOpcaoCatalogo.CorPeca, "Cinza", 1); inativa.Atualizar("Cinza", false, 1);
        var local = OpcaoCatalogo.Criar(TipoOpcaoCatalogo.LocalAplicacao, "Peito", 0);
        var opcoes = new[] { preto, inativa, local };

        Assert.Equal(new OpcoesGerenciaveis.Resultado("Preto", preto.Id, null),
            OpcoesGerenciaveis.Resolver(TipoOpcaoCatalogo.CorPeca, preto.Id, "texto ignorado", null, opcoes));
        Assert.NotNull(OpcoesGerenciaveis.Resolver(TipoOpcaoCatalogo.CorPeca, inativa.Id, null, null, opcoes).Erro);
        Assert.NotNull(OpcoesGerenciaveis.Resolver(TipoOpcaoCatalogo.CorPeca, local.Id, null, null, opcoes).Erro);
        Assert.NotNull(OpcoesGerenciaveis.Resolver(TipoOpcaoCatalogo.CorPeca, Guid.NewGuid(), null, null, opcoes).Erro);
        // A opção já associada ao item continua aceita depois de inativada.
        Assert.Equal(inativa.Id, OpcoesGerenciaveis.Resolver(TipoOpcaoCatalogo.CorPeca, inativa.Id, null, inativa.Id, opcoes).OpcaoId);
    }

    [Fact]
    public void Resolver_sem_id_mantem_o_texto_e_associa_pela_chave_somente_a_opcao_ativa()
    {
        var marinho = OpcaoCatalogo.Criar(TipoOpcaoCatalogo.CorPeca, "Azul marinho", 0);
        var inativa = OpcaoCatalogo.Criar(TipoOpcaoCatalogo.CorPeca, "Cinza", 1); inativa.Atualizar("Cinza", false, 1);
        var opcoes = new[] { marinho, inativa };
        Assert.Equal(new OpcoesGerenciaveis.Resultado(" AZUL  Marinho", marinho.Id, null),
            OpcoesGerenciaveis.Resolver(TipoOpcaoCatalogo.CorPeca, null, " AZUL  Marinho", null, opcoes));
        Assert.Null(OpcoesGerenciaveis.Resolver(TipoOpcaoCatalogo.CorPeca, null, "cinza", null, opcoes).OpcaoId);
        Assert.Null(OpcoesGerenciaveis.Resolver(TipoOpcaoCatalogo.CorPeca, null, "Azul royal", null, opcoes).OpcaoId);
        Assert.Null(OpcoesGerenciaveis.Resolver(TipoOpcaoCatalogo.CorArte, null, "Azul marinho", null, opcoes).OpcaoId);
    }

    [Fact]
    public void Pedido_copia_textos_e_referencias_das_opcoes_do_item()
    {
        var cor = Guid.NewGuid(); var arte = Guid.NewGuid(); var local = Guid.NewGuid();
        var item = Dados.Item(Guid.NewGuid()) with { Opcoes = new OpcoesItem(cor, arte, local) };
        var o = Dados.OrcamentoAguardando(null, item);
        Assert.Equal((cor, arte, local), (o.Itens.Single().CorPecaOpcaoId!.Value, o.Itens.Single().CorArteOpcaoId!.Value, o.Itens.Single().LocalAplicacaoOpcaoId!.Value));
        o.RegistrarDecisao(ResultadoDecisao.Aprovado, MeioContato.WhatsApp, Dados.Agora, Dados.Hoje, null, null, Dados.Agora, Dados.UsuarioId);
        var p = Pedido.CriarAPartirDe(o, 57, Dados.Hoje, Dados.Agora, Dados.UsuarioId).Itens.Single();
        Assert.Equal((cor, arte, local), (p.CorPecaOpcaoId!.Value, p.CorArteOpcaoId!.Value, p.LocalAplicacaoOpcaoId!.Value));
        Assert.Equal(("Azul marinho", "2 cores", "Peito esquerdo"), (p.CorPeca, p.CoresArte, p.LocalAplicacao));
    }
}

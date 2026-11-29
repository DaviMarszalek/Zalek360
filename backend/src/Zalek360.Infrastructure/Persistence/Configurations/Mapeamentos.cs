using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Zalek360.Domain.Entities;

namespace Zalek360.Infrastructure.Persistence.Configurations;

// Mapeamento físico baseado no Dicionário de Dados (seção 15). Valores monetários: numeric(10,2) (decimal, nunca float/double).
// Enums persistidos como texto legível. Nomes de colunas em snake_case pela ConvencaoNomes; os nomes que o dicionário
// define de forma diferente do nome da propriedade são declarados aqui explicitamente.

internal static class Tipos
{
    public const int Precisao = 10;
    public const int Escala = 2;
    public const int Enum = 30;
}

/// <summary>Colunas de pesquisa normalizada (TextoBusca): texto, default '' e índice GIN de trigramas (pg_trgm).</summary>
internal static class Busca
{
    public const string Extensao = "pg_trgm";

    public static void Indexar<T>(EntityTypeBuilder<T> b, System.Linq.Expressions.Expression<Func<T, object?>> coluna) where T : class =>
        b.HasIndex(coluna).HasMethod("gin").HasOperators("gin_trgm_ops");
}

/// <summary>Referências dos itens às listas gerenciáveis (item 9): FK opcional, ON DELETE RESTRICT (opção usada só é inativada).</summary>
internal static class Opcoes
{
    public static void Referenciar<T>(EntityTypeBuilder<T> b, params System.Linq.Expressions.Expression<Func<T, object?>>[] colunas) where T : class
    {
        foreach (var coluna in colunas)
            b.HasOne<OpcaoCatalogo>().WithMany().HasForeignKey(coluna).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class UsuarioMap : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> b)
    {
        b.ToTable("usuarios");
        b.HasKey(x => x.Id);
        b.Property(x => x.Nome).HasMaxLength(100).IsRequired();
        b.Property(x => x.Email).HasMaxLength(150).IsRequired();
        b.Property(x => x.SenhaHash).HasMaxLength(255).IsRequired();
        b.Property(x => x.Perfil).HasConversion<string>().HasMaxLength(Tipos.Enum).IsRequired();
        b.HasIndex(x => x.Email).IsUnique();
    }
}

internal sealed class ProdutoMap : IEntityTypeConfiguration<Produto>
{
    public void Configure(EntityTypeBuilder<Produto> b)
    {
        b.ToTable("produtos");
        b.HasKey(x => x.Id);
        b.Property(x => x.Nome).HasMaxLength(100).IsRequired();
        b.Property(x => x.Categoria).HasMaxLength(50).IsRequired();
        b.Property(x => x.DescricaoBase);
        b.Property(x => x.PrecoVenda).HasPrecision(12, 2);
        b.Property(x => x.Custo).HasPrecision(12, 2);
        b.Property(x => x.Versao).IsConcurrencyToken().HasDefaultValue(1);
        b.Property(x => x.BuscaNormalizada).IsRequired().HasDefaultValue(string.Empty);
        b.Property(x => x.Referencia).HasMaxLength(Domain.Common.Referencias.TamanhoMaximo).IsRequired();
        b.HasIndex(x => x.Nome).IsUnique();
        b.HasIndex(x => x.Referencia).IsUnique();
        Busca.Indexar(b, x => x.BuscaNormalizada);
    }
}

internal sealed class MateriaPrimaMap : IEntityTypeConfiguration<MateriaPrima>
{
    public void Configure(EntityTypeBuilder<MateriaPrima> b)
    {
        b.ToTable("materias_primas", t => {
            t.HasCheckConstraint("ck_materias_primas_quantidades",
                "quantidade_disponivel >= 0 AND estoque_minimo >= 0 AND quantidade_disponivel = CAST(quantidade_disponivel AS INTEGER) AND estoque_minimo = CAST(estoque_minimo AS INTEGER) AND saldo_reservado = CAST(saldo_reservado AS INTEGER)");
            // SQLite armazena decimal como texto; CAST evita comparacao lexicografica (6 > 10).
            t.HasCheckConstraint("ck_materias_primas_reservado", "CAST(saldo_reservado AS NUMERIC) >= 0 AND CAST(saldo_reservado AS NUMERIC) <= CAST(quantidade_disponivel AS NUMERIC)");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Nome).HasMaxLength(120).IsRequired();
        b.Property(x => x.Unidade).HasMaxLength(20).IsRequired();
        b.Property(x => x.QuantidadeDisponivel).HasPrecision(12, 3);
        b.Property(x => x.SaldoReservado).HasPrecision(12, 3);
        b.Ignore(x => x.SaldoDisponivel);
        b.Property(x => x.EstoqueMinimo).HasPrecision(12, 3);
        b.Property(x => x.Versao).IsConcurrencyToken();
        b.Property(x => x.BuscaNormalizada).IsRequired().HasDefaultValue(string.Empty);
        b.Property(x => x.Referencia).HasMaxLength(Domain.Common.Referencias.TamanhoMaximo).IsRequired();
        b.Property(x => x.Categoria).HasMaxLength(50);
        b.HasOne<OpcaoCatalogo>().WithMany().HasForeignKey(x => x.CategoriaOpcaoId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.Nome).IsUnique();
        b.HasIndex(x => x.Referencia).IsUnique();
        Busca.Indexar(b, x => x.BuscaNormalizada);
    }
}

internal sealed class CompraMateriaPrimaMap : IEntityTypeConfiguration<CompraMateriaPrima>
{
    public void Configure(EntityTypeBuilder<CompraMateriaPrima> b)
    {
        b.ToTable("compras_materias_primas", t => t.HasCheckConstraint("ck_compras_materias_primas_quantidade",
            "quantidade > 0 AND quantidade = CAST(quantidade AS INTEGER)"));
        b.HasKey(x => x.Id);
        b.Property(x => x.Quantidade).HasPrecision(12, 3);
        b.Property(x => x.Fornecedor).HasMaxLength(120);
        b.Property(x => x.Situacao).HasConversion<string>().HasMaxLength(Tipos.Enum).IsRequired();
        b.HasOne(x => x.MateriaPrima).WithMany().HasForeignKey(x => x.MateriaPrimaId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.MateriaPrimaId, x.Situacao, x.DataPrevista });
    }
}

internal sealed class FichaTecnicaMaterialMap : IEntityTypeConfiguration<FichaTecnicaMaterial>
{
    public void Configure(EntityTypeBuilder<FichaTecnicaMaterial> b)
    {
        b.ToTable("fichas_tecnicas_materias_primas", t => t.HasCheckConstraint("ck_fichas_tecnicas_quantidade",
            "quantidade_por_unidade > 0 AND quantidade_por_unidade = CAST(quantidade_por_unidade AS INTEGER)"));
        b.HasKey(x => x.Id);
        b.Property(x => x.QuantidadePorUnidade).HasPrecision(12, 3);
        b.HasOne<Produto>().WithMany().HasForeignKey(x => x.ProdutoId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<MateriaPrima>().WithMany().HasForeignKey(x => x.MateriaPrimaId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.ProdutoId, x.MateriaPrimaId }).IsUnique();
    }
}

internal sealed class ReservaMateriaPrimaPedidoMap : IEntityTypeConfiguration<ReservaMateriaPrimaPedido>
{
    public void Configure(EntityTypeBuilder<ReservaMateriaPrimaPedido> b)
    {
        b.ToTable("reservas_materias_primas_pedido", t => {
            t.HasCheckConstraint("ck_reservas_materias_primas_quantidade",
                "quantidade > 0 AND quantidade = CAST(quantidade AS INTEGER)");
            t.HasCheckConstraint("ck_reservas_materias_primas_reservada",
                "CAST(quantidade_reservada AS NUMERIC) >= 0 AND CAST(quantidade_reservada AS NUMERIC) <= CAST(quantidade AS NUMERIC) AND quantidade_reservada = CAST(quantidade_reservada AS INTEGER)");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Quantidade).HasPrecision(12, 3);
        b.Property(x => x.QuantidadeReservada).HasPrecision(12, 3);
        b.Ignore(x => x.QuantidadePendente);
        b.Property(x => x.Versao).IsConcurrencyToken();
        b.Property(x => x.Situacao).HasConversion<string>().HasMaxLength(Tipos.Enum).IsRequired();
        b.HasOne<Pedido>().WithMany().HasForeignKey(x => x.PedidoId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.MateriaPrima).WithMany().HasForeignKey(x => x.MateriaPrimaId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.PedidoId, x.MateriaPrimaId, x.Situacao });
        b.HasIndex(x => new { x.PedidoId, x.MateriaPrimaId }).IsUnique().HasFilter("situacao = 'Reservada'");
    }
}

internal sealed class MovimentoMateriaPrimaMap : IEntityTypeConfiguration<MovimentoMateriaPrima>
{
    public void Configure(EntityTypeBuilder<MovimentoMateriaPrima> b)
    {
        b.ToTable("movimentos_materias_primas", t =>
        {
            t.HasCheckConstraint("ck_movimentos_materias_primas_variacao",
                "variacao <> 0 AND variacao = CAST(variacao AS INTEGER)");
            t.HasCheckConstraint("ck_movimentos_materias_primas_saldos_inteiros",
                "(saldo_fisico_apos IS NULL OR saldo_fisico_apos = CAST(saldo_fisico_apos AS INTEGER)) AND (saldo_reservado_apos IS NULL OR saldo_reservado_apos = CAST(saldo_reservado_apos AS INTEGER))");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Variacao).HasPrecision(12, 3);
        b.Property(x => x.SaldoFisicoApos).HasPrecision(12, 3);
        b.Property(x => x.SaldoReservadoApos).HasPrecision(12, 3);
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(Tipos.Enum).IsRequired();
        b.Property(x => x.Observacao).HasMaxLength(300);
        b.HasOne(x => x.MateriaPrima).WithMany().HasForeignKey(x => x.MateriaPrimaId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Pedido).WithMany().HasForeignKey(x => x.PedidoId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.MateriaPrimaId, x.CriadoEm });
        b.HasIndex(x => x.PedidoId);
    }
}

internal sealed class PendenciaFichaTecnicaPedidoMap : IEntityTypeConfiguration<PendenciaFichaTecnicaPedido>
{
    public void Configure(EntityTypeBuilder<PendenciaFichaTecnicaPedido> b)
    {
        b.ToTable("pendencias_ficha_tecnica_pedido", t => t.HasCheckConstraint("ck_pendencias_ficha_quantidade", "quantidade_produto > 0"));
        b.HasKey(x => x.Id);
        b.HasOne<Pedido>().WithMany().HasForeignKey(x => x.PedidoId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Produto>().WithMany().HasForeignKey(x => x.ProdutoId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.PedidoId, x.ProdutoId }).IsUnique().HasFilter("resolvida_em IS NULL");
    }
}

internal sealed class ClienteMap : IEntityTypeConfiguration<Cliente>
{
    public void Configure(EntityTypeBuilder<Cliente> b)
    {
        b.ToTable("clientes");
        b.HasKey(x => x.Id);
        b.Property(x => x.TipoPessoa).HasConversion<string>().HasMaxLength(Tipos.Enum).IsRequired();
        b.Property(x => x.Documento).HasColumnName("cpf_cnpj").HasMaxLength(14).IsRequired();
        b.Property(x => x.NomeRazaoSocial).HasMaxLength(150).IsRequired();
        b.Property(x => x.NomeFantasia).HasMaxLength(100);
        b.Property(x => x.InscricaoEstadual).HasMaxLength(20);
        b.Property(x => x.ContatoNome).HasMaxLength(100);
        b.Property(x => x.ContatoCargo).HasMaxLength(60);
        b.Property(x => x.Telefone).HasMaxLength(15);
        b.Property(x => x.WhatsApp).HasColumnName("whatsapp").HasMaxLength(15);
        b.Property(x => x.Email).HasMaxLength(150);
        b.Property(x => x.EnderecoCep).HasMaxLength(8);
        b.Property(x => x.EnderecoLogradouro).HasMaxLength(150);
        b.Property(x => x.EnderecoNumero).HasMaxLength(20);
        b.Property(x => x.EnderecoComplemento).HasMaxLength(100);
        b.Property(x => x.EnderecoBairro).HasMaxLength(100);
        b.Property(x => x.EnderecoCidade).HasMaxLength(100);
        b.Property(x => x.EnderecoUf).HasMaxLength(2);
        // Texto livre: inclui todos os endereços e contatos (item 1).
        b.Property(x => x.BuscaNormalizada).IsRequired();
        b.Property(x => x.Versao).IsConcurrencyToken();
        b.Property(x => x.CriadoEm).HasColumnName("data_cadastro");

        // RN2 — CPF/CNPJ único garantido pelo banco (além da validação da aplicação).
        b.HasIndex(x => x.Documento).IsUnique();
        b.HasIndex(x => x.EnderecoCidade);
        b.HasIndex(x => x.TipoPessoa);
        Busca.Indexar(b, x => x.BuscaNormalizada);
        b.ToTable(t => t.HasCheckConstraint("ck_clientes_cpf_cnpj_tamanho", "length(cpf_cnpj) IN (11, 14)"));
        b.HasMany(x => x.Enderecos).WithOne().HasForeignKey(e => e.ClienteId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Contatos).WithOne().HasForeignKey(c => c.ClienteId).OnDelete(DeleteBehavior.Cascade);
        // Agregado sempre completo: sem as listas, editar o cliente criaria um segundo principal.
        b.Navigation(x => x.Enderecos).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
        b.Navigation(x => x.Contatos).UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
        b.Ignore(x => x.EnderecoPrincipal);
        b.Ignore(x => x.ContatoPrincipal);
    }
}

internal sealed class ObservacaoClienteMap : IEntityTypeConfiguration<ObservacaoCliente>
{
    public void Configure(EntityTypeBuilder<ObservacaoCliente> b)
    {
        b.ToTable("observacoes_cliente");
        b.HasKey(x => x.Id);
        b.Property(x => x.Texto).HasMaxLength(2000).IsRequired();
        b.HasOne<Cliente>().WithMany().HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Autor).WithMany().HasForeignKey(x => x.AutorId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.ClienteId, x.CriadoEm });
    }
}

internal sealed class OrcamentoMap : IEntityTypeConfiguration<Orcamento>
{
    public void Configure(EntityTypeBuilder<Orcamento> b)
    {
        b.ToTable("orcamentos", t =>
        {
            t.HasCheckConstraint("ck_orcamentos_valores", "desconto >= 0 AND valor_total >= 0");
            t.HasCheckConstraint("ck_orcamentos_validade", "validade >= data_criacao");
        });
        b.HasKey(x => x.Id);
        b.Property(x => x.Numero).IsRequired();
        b.Property(x => x.DataOrcamento).HasColumnName("data_criacao");
        b.Property(x => x.PrazoEstimadoDiasUteis).HasColumnName("prazo_estimado");
        b.Property(x => x.CondicaoPagamento).HasMaxLength(100);
        b.Property(x => x.ObservacoesComerciais).HasMaxLength(2000);
        b.Property(x => x.Situacao).HasConversion<string>().HasMaxLength(Tipos.Enum).IsRequired();
        b.Property(x => x.SubtotalProdutos).HasPrecision(Tipos.Precisao, Tipos.Escala);
        b.Property(x => x.ValorPersonalizacao).HasPrecision(Tipos.Precisao, Tipos.Escala);
        b.Property(x => x.Desconto).HasPrecision(Tipos.Precisao, Tipos.Escala);
        b.Property(x => x.ValorTotal).HasPrecision(Tipos.Precisao, Tipos.Escala);
        b.Property(x => x.Versao).IsConcurrencyToken();

        b.HasOne(x => x.Cliente).WithMany().HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Responsavel).WithMany().HasForeignKey(x => x.ResponsavelId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Itens).WithOne().HasForeignKey(i => i.OrcamentoId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Contatos).WithOne().HasForeignKey(c => c.OrcamentoId).OnDelete(DeleteBehavior.Cascade);
        // Endereço/contato do cliente escolhidos no orçamento; removidos do cadastro, o orçamento volta ao principal.
        b.HasOne<EnderecoCliente>().WithMany().HasForeignKey(x => x.EnderecoEntregaId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne<ContatoCliente>().WithMany().HasForeignKey(x => x.ContatoClienteId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.Decisao).WithOne().HasForeignKey<DecisaoOrcamento>(d => d.OrcamentoId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Itens).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Navigation(x => x.Contatos).UsePropertyAccessMode(PropertyAccessMode.Field);

        b.HasIndex(x => x.Numero).IsUnique();
        b.HasIndex(x => new { x.ClienteId, x.DataOrcamento });
        b.HasIndex(x => new { x.Situacao, x.Validade });
        b.HasIndex(x => x.DataOrcamento);
        b.HasIndex(x => x.ResponsavelId);
    }
}

internal sealed class ItemOrcamentoMap : IEntityTypeConfiguration<ItemOrcamento>
{
    public void Configure(EntityTypeBuilder<ItemOrcamento> b)
    {
        b.ToTable("itens_orcamento", t => t.HasCheckConstraint("ck_itens_orcamento_quantidade", "quantidade > 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.ProdutoNome).HasMaxLength(100).IsRequired();
        b.Property(x => x.ProdutoNomeNormalizado).IsRequired().HasDefaultValue(string.Empty);
        b.Property(x => x.ProdutoReferencia).HasMaxLength(Domain.Common.Referencias.TamanhoMaximo);
        b.Property(x => x.Descricao).HasMaxLength(500);
        b.Property(x => x.ValorUnitario).HasPrecision(Tipos.Precisao, Tipos.Escala);
        b.Property(x => x.CustoUnitarioInterno).HasPrecision(12, 2);
        b.Property(x => x.ValorPersonalizacaoUnitario).HasColumnName("valor_personalizacao_unit").HasPrecision(Tipos.Precisao, Tipos.Escala);
        b.Property(x => x.SubtotalProduto).HasPrecision(Tipos.Precisao, Tipos.Escala);
        b.Property(x => x.TotalPersonalizacao).HasPrecision(Tipos.Precisao, Tipos.Escala);
        b.Property(x => x.ValorTotal).HasPrecision(Tipos.Precisao, Tipos.Escala);
        b.Property(x => x.TipoPersonalizacao).HasMaxLength(100).IsRequired();
        b.Property(x => x.CorPeca).HasMaxLength(50).IsRequired();
        b.Property(x => x.CoresArte).HasMaxLength(100);
        b.Property(x => x.Medidas).HasMaxLength(100);
        b.Property(x => x.LocalAplicacao).HasMaxLength(100);
        b.Property(x => x.ReferenciaArte).HasMaxLength(500);
        b.Property(x => x.ObservacoesTecnicas).HasMaxLength(2000);

        b.HasOne<Produto>().WithMany().HasForeignKey(x => x.ProdutoId).OnDelete(DeleteBehavior.Restrict);
        Opcoes.Referenciar(b, x => x.CorPecaOpcaoId, x => x.CorArteOpcaoId, x => x.LocalAplicacaoOpcaoId);
        // Item removido na edição: anexos voltam a ser "pendentes" (FK nula) e são limpos pela rotina de limpeza.
        b.HasMany(x => x.Anexos).WithOne().HasForeignKey(a => a.ItemOrcamentoId).OnDelete(DeleteBehavior.SetNull);
        b.Navigation(x => x.Anexos).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.HasIndex(x => x.OrcamentoId);
        b.HasIndex(x => x.ProdutoId);
        Busca.Indexar(b, x => x.ProdutoNomeNormalizado);
    }
}

internal sealed class ArquivoAnexoMap : IEntityTypeConfiguration<ArquivoAnexo>
{
    public void Configure(EntityTypeBuilder<ArquivoAnexo> b)
    {
        b.ToTable("arquivos_anexos", t => t.HasCheckConstraint("ck_arquivos_anexos_tamanho", "tamanho_bytes > 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.NomeOriginal).HasColumnName("nome_arquivo").HasMaxLength(255).IsRequired();
        b.Property(x => x.Extensao).HasMaxLength(10).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        b.Property(x => x.ChaveArmazenamento).HasMaxLength(500).IsRequired();
        b.HasIndex(x => x.ItemOrcamentoId);
        b.HasIndex(x => x.ItemPedidoId);
        b.HasIndex(x => x.ChaveArmazenamento);
    }
}

internal sealed class ContatoOrcamentoMap : IEntityTypeConfiguration<ContatoOrcamento>
{
    public void Configure(EntityTypeBuilder<ContatoOrcamento> b)
    {
        b.ToTable("contatos_orcamento");
        b.HasKey(x => x.Id);
        b.Property(x => x.Tipo).HasColumnName("tipo_contato").HasConversion<string>().HasMaxLength(Tipos.Enum).IsRequired();
        b.Property(x => x.Observacao).HasMaxLength(2000).IsRequired();
        b.HasOne(x => x.RegistradoPor).WithMany().HasForeignKey(x => x.RegistradoPorId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.OrcamentoId, x.DataHora });
        b.HasIndex(x => x.RegistradoPorId);
    }
}

internal sealed class DecisaoOrcamentoMap : IEntityTypeConfiguration<DecisaoOrcamento>
{
    public void Configure(EntityTypeBuilder<DecisaoOrcamento> b)
    {
        b.ToTable("decisoes_orcamento");
        b.HasKey(x => x.Id);
        b.Property(x => x.Resultado).HasConversion<string>().HasMaxLength(Tipos.Enum).IsRequired();
        b.Property(x => x.MeioContato).HasConversion<string>().HasMaxLength(Tipos.Enum);
        b.Property(x => x.Motivo).HasMaxLength(100);
        b.Property(x => x.Observacao).HasMaxLength(2000);
        b.HasOne(x => x.RegistradoPor).WithMany().HasForeignKey(x => x.RegistradoPorId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.OrcamentoId).IsUnique();
        b.HasIndex(x => new { x.Resultado, x.DataHora });
        b.HasIndex(x => x.RegistradoPorId);
    }
}

internal sealed class PedidoMap : IEntityTypeConfiguration<Pedido>
{
    public void Configure(EntityTypeBuilder<Pedido> b)
    {
        b.ToTable("pedidos", t => t.HasCheckConstraint("ck_pedidos_valores", "desconto >= 0 AND valor_total >= 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.ControleMateriais).HasDefaultValue(true).ValueGeneratedNever();
        b.Property(x => x.Situacao).HasConversion<string>().HasMaxLength(Tipos.Enum).IsRequired();
        b.Property(x => x.PrazoEstimadoDiasUteis).HasColumnName("prazo_estimado");
        b.Property(x => x.CondicaoPagamento).HasMaxLength(100);
        b.Property(x => x.ObservacoesComerciais).HasMaxLength(2000);
        b.Property(x => x.ObservacaoDecisao).HasMaxLength(2000);
        b.Property(x => x.MotivoCancelamento).HasMaxLength(500);
        b.Property(x => x.NumeroNotaFiscal).HasMaxLength(Pedido.TamanhoMaximoNumeroNotaFiscal);
        b.Property(x => x.SubtotalProdutos).HasPrecision(Tipos.Precisao, Tipos.Escala);
        b.Property(x => x.ValorPersonalizacao).HasPrecision(Tipos.Precisao, Tipos.Escala);
        b.Property(x => x.Desconto).HasPrecision(Tipos.Precisao, Tipos.Escala);
        b.Property(x => x.ValorTotal).HasPrecision(Tipos.Precisao, Tipos.Escala);
        b.Property(x => x.Versao).IsConcurrencyToken();
        b.Property(x => x.CriadoEm).HasColumnName("data_criacao");

        // RN9 — todo pedido nasce de um orçamento (FK obrigatória e única: um orçamento gera no máximo um pedido).
        b.HasOne(x => x.OrcamentoOrigem).WithOne(o => o.PedidoGerado)
            .HasForeignKey<Pedido>(x => x.OrcamentoOrigemId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Cliente).WithMany().HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Responsavel).WithMany().HasForeignKey(x => x.ResponsavelId).OnDelete(DeleteBehavior.Restrict);
        b.HasMany(x => x.Itens).WithOne().HasForeignKey(i => i.PedidoId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Itens).UsePropertyAccessMode(PropertyAccessMode.Field);

        b.HasIndex(x => x.Numero).IsUnique();
        b.HasIndex(x => x.OrcamentoOrigemId).IsUnique();
        b.HasIndex(x => new { x.ClienteId, x.DataPedido });
        b.HasIndex(x => x.Situacao);
        b.HasIndex(x => x.DataPedido);
        b.HasIndex(x => x.ResponsavelId);
    }
}

internal sealed class ItemPedidoMap : IEntityTypeConfiguration<ItemPedido>
{
    public void Configure(EntityTypeBuilder<ItemPedido> b)
    {
        b.ToTable("itens_pedido", t => t.HasCheckConstraint("ck_itens_pedido_quantidade", "quantidade > 0"));
        b.HasKey(x => x.Id);
        b.Property(x => x.ProdutoNome).HasMaxLength(100).IsRequired();
        b.Property(x => x.ProdutoReferencia).HasMaxLength(Domain.Common.Referencias.TamanhoMaximo);
        b.Property(x => x.Descricao).HasMaxLength(500);
        b.Property(x => x.ValorUnitario).HasPrecision(Tipos.Precisao, Tipos.Escala);
        b.Property(x => x.ValorPersonalizacaoUnitario).HasColumnName("valor_personalizacao_unit").HasPrecision(Tipos.Precisao, Tipos.Escala);
        b.Property(x => x.SubtotalProduto).HasPrecision(Tipos.Precisao, Tipos.Escala);
        b.Property(x => x.TotalPersonalizacao).HasPrecision(Tipos.Precisao, Tipos.Escala);
        b.Property(x => x.ValorTotal).HasPrecision(Tipos.Precisao, Tipos.Escala);
        b.Property(x => x.TipoPersonalizacao).HasMaxLength(100).IsRequired();
        b.Property(x => x.CorPeca).HasMaxLength(50).IsRequired();
        b.Property(x => x.CoresArte).HasMaxLength(100);
        b.Property(x => x.Medidas).HasMaxLength(100);
        b.Property(x => x.LocalAplicacao).HasMaxLength(100);
        b.Property(x => x.ReferenciaArte).HasMaxLength(500);
        b.Property(x => x.ObservacoesTecnicas).HasMaxLength(2000);

        b.HasOne<Produto>().WithMany().HasForeignKey(x => x.ProdutoId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ItemOrcamento>().WithMany().HasForeignKey(x => x.ItemOrcamentoOrigemId).OnDelete(DeleteBehavior.Restrict);
        Opcoes.Referenciar(b, x => x.CorPecaOpcaoId, x => x.CorArteOpcaoId, x => x.LocalAplicacaoOpcaoId);
        b.HasMany(x => x.Anexos).WithOne().HasForeignKey(a => a.ItemPedidoId).OnDelete(DeleteBehavior.Restrict);
        b.Navigation(x => x.Anexos).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.HasIndex(x => x.PedidoId);
        b.HasIndex(x => x.ProdutoId);
        b.HasIndex(x => x.ItemOrcamentoOrigemId);
    }
}

internal sealed class HistoricoEventoMap : IEntityTypeConfiguration<HistoricoEvento>
{
    public void Configure(EntityTypeBuilder<HistoricoEvento> b)
    {
        b.ToTable("historico_eventos");
        b.HasKey(x => x.Id);
        b.Property(x => x.Escopo).HasConversion<string>().HasMaxLength(Tipos.Enum).IsRequired();
        b.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(40).IsRequired();
        b.Property(x => x.Titulo).HasMaxLength(200).IsRequired();
        b.Property(x => x.Descricao).HasMaxLength(4000);
        b.Property(x => x.SituacaoAnterior).HasMaxLength(40);
        b.Property(x => x.SituacaoNova).HasMaxLength(40);
        b.Property(x => x.MeioContato).HasConversion<string>().HasMaxLength(Tipos.Enum);

        b.HasOne<Cliente>().WithMany().HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Orcamento>().WithMany().HasForeignKey(x => x.OrcamentoId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Pedido>().WithMany().HasForeignKey(x => x.PedidoId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);

        b.HasIndex(x => new { x.ClienteId, x.OcorridoEm });
        b.HasIndex(x => new { x.OrcamentoId, x.OcorridoEm });
        b.HasIndex(x => new { x.PedidoId, x.OcorridoEm });
        b.HasIndex(x => x.UsuarioId);
    }
}

internal sealed class DadosEmpresaMap : IEntityTypeConfiguration<DadosEmpresa>
{
    public void Configure(EntityTypeBuilder<DadosEmpresa> b)
    {
        // Linha única: o id é fixo e a restrição impede uma segunda linha.
        b.ToTable("dados_empresa", t => t.HasCheckConstraint("ck_dados_empresa_linha_unica", $"id = '{DadosEmpresa.IdUnico}'"));
        b.HasKey(x => x.Id);
        b.Property(x => x.NomeFantasia).HasMaxLength(100);
        b.Property(x => x.RazaoSocial).HasMaxLength(150);
        b.Property(x => x.Cnpj).HasMaxLength(14);
        b.Property(x => x.InscricaoEstadual).HasMaxLength(20);
        b.Property(x => x.Cep).HasMaxLength(8);
        b.Property(x => x.Logradouro).HasMaxLength(150);
        b.Property(x => x.Numero).HasMaxLength(20);
        b.Property(x => x.Complemento).HasMaxLength(100);
        b.Property(x => x.Bairro).HasMaxLength(100);
        b.Property(x => x.Cidade).HasMaxLength(100);
        b.Property(x => x.Uf).HasMaxLength(2);
        b.Property(x => x.Telefone).HasMaxLength(11);
        b.Property(x => x.WhatsApp).HasColumnName("whatsapp").HasMaxLength(11);
        b.Property(x => x.Email).HasMaxLength(150);
        b.Property(x => x.Site).HasMaxLength(150);
        b.Property(x => x.Versao).IsConcurrencyToken();
        b.Property(x => x.AtualizadoPorId).HasColumnName("atualizado_por");
        b.Ignore(x => x.Configurado);
        b.HasOne<ArquivoAnexo>().WithMany().HasForeignKey(x => x.LogoAnexoId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.AtualizadoPorId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class EnderecoClienteMap : IEntityTypeConfiguration<EnderecoCliente>
{
    public void Configure(EntityTypeBuilder<EnderecoCliente> b)
    {
        b.ToTable("clientes_enderecos");
        b.HasKey(x => x.Id);
        b.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(Tipos.Enum).IsRequired();
        b.Property(x => x.Apelido).HasMaxLength(60);
        b.Property(x => x.Cep).HasMaxLength(8);
        b.Property(x => x.Logradouro).HasMaxLength(150);
        b.Property(x => x.Numero).HasMaxLength(20);
        b.Property(x => x.Complemento).HasMaxLength(100);
        b.Property(x => x.Bairro).HasMaxLength(100);
        b.Property(x => x.Cidade).HasMaxLength(100);
        b.Property(x => x.Uf).HasMaxLength(2);
        b.Property(x => x.Principal).ValueGeneratedNever();
        b.HasIndex(x => x.ClienteId).IsUnique().HasFilter("principal");
        b.HasIndex(x => new { x.ClienteId, x.Ordem });
    }
}

internal sealed class ContatoClienteMap : IEntityTypeConfiguration<ContatoCliente>
{
    public void Configure(EntityTypeBuilder<ContatoCliente> b)
    {
        b.ToTable("clientes_contatos");
        b.HasKey(x => x.Id);
        b.Property(x => x.Nome).HasMaxLength(100);
        b.Property(x => x.Cargo).HasMaxLength(60);
        // 15 como em clientes.telefone/whatsapp (origem da cópia na migration); o domínio grava 10–11 dígitos.
        b.Property(x => x.Telefone).HasMaxLength(15);
        b.Property(x => x.WhatsApp).HasColumnName("whatsapp").HasMaxLength(15);
        b.Property(x => x.Email).HasMaxLength(150);
        b.Property(x => x.Principal).ValueGeneratedNever();
        b.HasIndex(x => x.ClienteId).IsUnique().HasFilter("principal");
        b.HasIndex(x => new { x.ClienteId, x.Ordem });
    }
}

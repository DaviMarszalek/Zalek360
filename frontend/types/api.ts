// Contrato da API (espelha os DTOs da camada Application). Datas "AAAA-MM-DD" = DateOnly; ISO com "Z" = DateTime UTC.

export type TipoPessoa = "PessoaFisica" | "PessoaJuridica";
export type PerfilUsuario = "Atendente" | "Gestor" | "Operador" | "Administrador";
export type SituacaoOrcamento = "EmElaboracao" | "AguardandoRetorno" | "Aprovado" | "Recusado" | "Expirado" | "Cancelado";
/** Fluxo: Aberto → EmProducao → Pronto → NotaFiscalEmitida → Entregue (Cancelado até NotaFiscalEmitida). */
export type SituacaoPedido = "Aberto" | "EmProducao" | "Pronto" | "Entregue" | "Cancelado" | "NotaFiscalEmitida";
export type MeioContato = "WhatsApp" | "Ligacao" | "Email" | "Presencial" | "Outro";
export type ResultadoDecisao = "Aprovado" | "Recusado" | "Cancelado" | "Expirado";
export type CategoriaHistorico = "alteracao" | "contato" | "decisao" | "pedido";

export interface ErroApi {
  status: number;
  code: string;
  message: string;
  errors: Record<string, string[]>;
  details?: unknown;
  traceId?: string;
}

export interface Pagina<T> { itens: T[]; total: number; pagina: number; tamanhoPagina: number; totalPaginas: number }
export interface ListaComContagem<T> extends Pagina<T> { contagemPorSituacao: Record<string, number> }
export interface ListaFiltrada<T> { itens: T[]; total: number; totalSemFiltro: number }

export interface Usuario { id: string; nome: string; email: string; perfil: PerfilUsuario; iniciais: string }
export interface LoginResposta { usuario: Usuario; accessToken: string; expiraEm: string; manterConectado: boolean }

export interface Produto { id: string; nome: string; categoria: string; descricaoBase: string | null; precoVenda?: number | null; custo?: number | null; ativo?: boolean; usado?: boolean; versao?: number; materiais?: { materiaPrimaId: string; materiaPrimaNome: string; unidade: string; quantidadePorUnidade: number }[]; referencia?: string | null }
export interface ProdutoRequisicao { nome: string; categoria: string; descricaoBase: string; precoVenda?: number | null; custo?: number | null; materiais?: { materiaPrimaId: string; quantidadePorUnidade: number }[]; versao?: number; /** Vazia na criação = gerar (PRD-0001); vazia na edição = manter. */ referencia?: string | null }
export type TipoOpcaoCatalogo = "TipoPersonalizacao" | "CondicaoPagamento" | "MotivoDecisao" | "CategoriaProduto" | "CorPeca" | "CorArte" | "LocalAplicacao" | "CategoriaMateriaPrima";
export interface OpcaoCatalogo { id: string; tipo: TipoOpcaoCatalogo; nome: string; ativo: boolean; ordem: number; versao: number }
export interface OpcaoCatalogoRequisicao { tipo: TipoOpcaoCatalogo; nome: string; ativo: boolean; ordem: number; versao?: number }
/** Item 9: tipos que podem ser cadastrados direto no orçamento (POST /api/catalogo/opcoes). */
export type TipoOpcaoOrcamento = "CorPeca" | "CorArte" | "LocalAplicacao";
/** 201 = criada; 200 = já existia ativa com a mesma chave (devolve a existente); 409 = existe inativa. */
export interface NovaOpcaoRequisicao { tipo: TipoOpcaoOrcamento; nome: string }
export interface MateriaPrima { id: string; nome: string; unidade: string; quantidadeDisponivel: number; estoqueMinimo: number; quantidadeAReceber: number; quantidadeReservada: number; ativo: boolean; saldoDisponivel: number; quantidadePendente: number; noMinimo: boolean; faltaComprar: number; abaixoDoMinimo: boolean; quantidadeSugerida: number; referencia?: string | null; categoria?: string | null; categoriaOpcaoId?: string | null }
/** Vazia na criação = gerar (MP-0001); vazia na edição = manter. */
export interface MateriaPrimaRequisicao { nome: string; unidade?: string; quantidadeDisponivel: number; estoqueMinimo: number; referencia?: string | null;
  /** Item 9: com categoriaOpcaoId, a categoria é o nome da opção ativa; só texto, associado por nome; ambos omitidos na edição = manter. */
  categoria?: string | null; categoriaOpcaoId?: string | null }
export type SituacaoCompraMateriaPrima = "Planejada" | "Pedido" | "Recebida" | "Cancelada";
export interface CompraMateriaPrima { id: string; materiaPrimaId: string; materiaPrimaNome: string; unidade: string; quantidade: number; fornecedor: string | null; dataPrevista: string; situacao: SituacaoCompraMateriaPrima; criadaEm: string; aberta: boolean; situacaoDescricao: string; situacoesPermitidas: { valor: SituacaoCompraMateriaPrima; rotulo: string }[] }
export interface FichaTecnicaLinha { materiaPrimaId: string; materiaPrimaNome: string; unidade: string; quantidadePorUnidade: number }
export interface FichaTecnica { produtoId: string; produtoNome: string; materiais: FichaTecnicaLinha[] }
export interface ProdutoFichaTecnica {
  produtoId: string; produtoNome: string; categoria: string; descricaoBase: string | null; temFicha: boolean; materiais: FichaTecnicaLinha[];
}
export interface ReservaPedidoMaterial { id: string; materiaPrimaId: string; materiaPrimaNome: string; unidade: string; quantidade: number; situacao: "Reservada" | "Consumida" | "Liberada"; quantidadeReservada: number; quantidadePendente: number; ativa: boolean; consumida: boolean; situacaoDescricao: string }
export interface PendenciaEstoquePedido { pedidoId: string; pedidoNumero: number; prazoEntrega: string; descricao: string }
export interface MateriaisPedido { controleMateriais: boolean; podeEditarMateriais: boolean; podeAplicarFicha: boolean; temPendencia: boolean; podeIniciarProducao: boolean; reservas: ReservaPedidoMaterial[]; pendenciasFicha: { produtoId: string; produtoNome: string; quantidadeProduto: number; motivo: string }[] }
export interface MovimentoMateriaPrima { id: string; materiaPrimaId: string; materiaPrimaNome: string; pedidoId: string | null; pedidoNumero: number | null; variacao: number; tipo: "EntradaCompra" | "SaidaPedido" | "Ajuste" | "Reserva" | "LiberacaoReserva"; observacao: string | null; criadoEm: string; tipoDescricao: string; saldoFisicoApos: number | null; saldoReservadoApos: number | null; usuarioId: string | null }
export interface OpcoesOrcamento { extensoesPermitidas: string[]; tamanhoMaximoBytes: number; tiposPersonalizacao: string[]; condicoesPagamento: string[] }
export interface Anexo { id: string; nome: string; extensao: string; contentType: string; tamanhoBytes: number; ehImagem: boolean }

export interface ClienteCard {
  id: string; nome: string; tipoPessoa: TipoPessoa; documento: string; contatoNome: string | null; contatoCargo: string | null;
  telefone: string | null; whatsApp: string | null; email: string | null; cidade: string | null;
  /** Somente PJ; ausente/nulo quando não há IE. */
  inscricaoEstadual?: string | null;
}

export interface ClienteListaItem {
  id: string; tipoPessoa: TipoPessoa; nome: string; razaoSocial: string | null; documento: string; telefone: string | null;
  whatsApp: string | null; email: string | null; cidade: string | null;
  ultimoOrcamento: { id: string; numero: number; data: string } | null;
}

export interface Endereco { cep: string | null; logradouro: string | null; numero: string | null; complemento: string | null; bairro: string | null; cidade: string | null; uf: string | null }

export interface ClienteDetalhe {
  id: string; tipoPessoa: TipoPessoa; documento: string; nomeRazaoSocial: string; nomeFantasia: string | null; inscricaoEstadual: string | null; nomeExibicao: string;
  contatoNome: string | null; contatoCargo: string | null; telefone: string | null; whatsApp: string | null; email: string | null;
  endereco: Endereco; criadoEm: string; totalOrcamentos: number; totalPedidos: number; versao: number;
  /** Item 1: todos os endereços e contatos, por ordem; os campos planos acima espelham os principais. */
  enderecos?: EnderecoCliente[]; contatos?: ContatoCliente[];
}

export type TipoEnderecoCliente = "Principal" | "Entrega" | "Cobranca" | "Outro";
export interface EnderecoCliente { id: string; tipo: TipoEnderecoCliente; apelido: string | null; cep: string | null; logradouro: string | null; numero: string | null; complemento: string | null; bairro: string | null; cidade: string | null; uf: string | null; principal: boolean; ordem: number }
export interface ContatoCliente { id: string; nome: string | null; cargo: string | null; telefone: string | null; whatsApp: string | null; email: string | null; principal: boolean; ordem: number }
/** id nulo = novo item; itens ausentes da lista são removidos; sem principal marcado, o primeiro vira principal. */
export interface EnderecoClienteRequisicao { id?: string | null; tipo?: TipoEnderecoCliente | null; apelido?: string | null; cep?: string | null; logradouro?: string | null; numero?: string | null; complemento?: string | null; bairro?: string | null; cidade?: string | null; uf?: string | null; principal: boolean }
export interface ContatoClienteRequisicao { id?: string | null; nome?: string | null; cargo?: string | null; telefone?: string | null; whatsApp?: string | null; email?: string | null; principal: boolean }

export interface ClienteRequisicao {
  tipoPessoa: TipoPessoa | null; documento: string; nomeRazaoSocial: string; nomeFantasia: string; inscricaoEstadual: string; contatoNome: string; contatoCargo: string;
  telefone: string; whatsApp: string; email: string; cep: string; logradouro: string; numero: string; complemento: string; bairro: string;
  cidade: string; uf: string; observacaoInicial?: string; versao?: number;
  /** Item 1. Omitidas/null: os campos planos montam o principal. Informadas: campos planos de endereço/contato ignorados; erros em enderecos[i].campo / contatos[i].campo. */
  enderecos?: EnderecoClienteRequisicao[] | null; contatos?: ContatoClienteRequisicao[] | null;
}

export interface ClienteExistente { id: string; nome: string; tipoPessoa: TipoPessoa; documento: string; cidade: string | null; ultimoOrcamentoNumero: number | null }
export interface VerificacaoDocumento { valido: boolean; disponivel: boolean; mensagem: string | null; clienteExistente: ClienteExistente | null }

export interface OrcamentoResumo { id: string; numero: number; data: string; validade: string; situacao: SituacaoOrcamento; valorTotal: number; quantidadeItens: number; totalUnidades: number; responsavel: string }
export interface PedidoResumo { id: string; numero: number; data: string; prazoEntrega: string; situacao: SituacaoPedido; valorTotal: number; orcamentoId: string; orcamentoNumero: number; responsavel: string }

export interface HistoricoEvento {
  id: string; tipo: string; categoria: CategoriaHistorico; titulo: string; descricao: string | null; meioContato: MeioContato | null;
  ocorridoEm: string; autor: string; automatico: boolean; orcamentoId: string | null; orcamentoNumero: number | null;
  pedidoId: string | null; pedidoNumero: number | null; situacaoNova: string | null;
}

export interface ClienteVisaoGeral {
  totalOrcamentos: number; orcamentosAprovados: number; totalPedidos: number; totalEmPedidos: number;
  ultimoOrcamento: OrcamentoResumo | null; ultimoPedido: PedidoResumo | null; ultimasInteracoes: HistoricoEvento[];
}

export interface ObservacaoCliente { id: string; texto: string; criadoEm: string; autor: string; autorIniciais: string }

export interface Personalizacao { tipoPersonalizacao: string; corPeca: string; coresArte: string | null; medidas: string | null; localAplicacao: string | null; referenciaArte: string | null; observacoesTecnicas: string | null;
  corPecaOpcaoId?: string | null; corArteOpcaoId?: string | null; localAplicacaoOpcaoId?: string | null }

export interface ItemDetalhe {
  id: string; ordem: number; produtoId: string; produtoNome: string; descricao: string | null; quantidade: number; valorUnitario: number;
  valorPersonalizacaoUnitario: number; subtotalProduto: number; totalPersonalizacao: number; valorTotal: number;
  personalizacao: Personalizacao; anexos: Anexo[];
  /** Referência do produto no momento do orçamento/pedido (snapshot). */
  produtoReferencia?: string | null;
}

export interface ResumoFinanceiro { quantidadeItens: number; totalUnidades: number; subtotalProdutos: number; valorPersonalizacao: number; desconto: number; valorTotal: number }

export interface OrcamentoListaItem { id: string; numero: number; clienteId: string; cliente: string; data: string; validade: string; quantidadeItens: number; valorTotal: number; responsavelId: string; responsavel: string; situacao: SituacaoOrcamento }

export interface Decisao { resultado: ResultadoDecisao; meioContato: MeioContato | null; dataHora: string; motivo: string | null; observacao: string | null; registradoPor: string; automatica: boolean }
export interface PedidoVinculado { id: string; numero: number; situacao: SituacaoPedido; criadoEm: string; prazoEntrega: string }

export interface OrcamentoDetalhe {
  id: string; numero: number; situacao: SituacaoOrcamento; cliente: ClienteCard; dataOrcamento: string; criadoEm: string; validade: string;
  prazoEstimadoDiasUteis: number; previsaoEntrega: string; condicaoPagamento: string | null; observacoesComerciais: string | null;
  responsavelId: string; responsavel: string; itens: ItemDetalhe[]; resumo: ResumoFinanceiro; decisao: Decisao | null;
  pedido: PedidoVinculado | null; aguardandoRetornoDesde: string | null; dataUltimaEdicao: string | null; podeSerEditado: boolean; versao: number;
  /** Selecionados no orçamento ou, sem seleção (ids nulos), os principais do cliente. */
  enderecoEntrega?: EnderecoCliente | null; contatoCliente?: ContatoCliente | null; enderecoEntregaId?: string | null; contatoClienteId?: string | null;
}

export interface ItemOrcamentoRequisicao {
  id?: string | null; produtoId: string | null; descricao: string; quantidade: number | null; valorUnitario: number | null;
  valorPersonalizacaoUnitario: number | null; tipoPersonalizacao: string; corPeca: string; coresArte: string; medidas: string;
  localAplicacao: string; referenciaArte: string; observacoesTecnicas: string; anexoIds: string[];
  /** Item 9: com id, o texto vira o nome da opção ativa (senão 400); sem id, o texto é associado à opção ativa de mesmo nome normalizado. */
  corPecaOpcaoId?: string | null; corArteOpcaoId?: string | null; localAplicacaoOpcaoId?: string | null;
}

export interface OrcamentoRequisicao {
  clienteId: string | null; responsavelId: string | null; validade: string | null; prazoEstimadoDiasUteis: number | null;
  condicaoPagamento: string | null; observacoesComerciais: string; desconto: number | null; itens: ItemOrcamentoRequisicao[]; versao?: number;
  /** Devem pertencer ao cliente (senão 400); null = principal. */
  enderecoEntregaId?: string | null; contatoClienteId?: string | null;
}

export interface Calculo {
  itens: { subtotalProduto: number; totalPersonalizacao: number; valorTotal: number }[];
  quantidadeItens: number; totalUnidades: number; subtotalProdutos: number; valorPersonalizacao: number; desconto: number;
  valorTotal: number; descontoExcedeValor: boolean;
}

export interface ItemAnaliseRequest { id?: string | null; produtoId: string | null; quantidade: number | null; valorUnitario: number | null; valorPersonalizacaoUnitario: number | null }
export interface AnaliseOrcamentoRequest { orcamentoId: string | null; itens: ItemAnaliseRequest[]; desconto: number | null }
export interface ItemAnalise { indice: number; itemId: string | null; produtoId: string | null; custoUnitario: number | null; custoTotal: number | null; semFicha: boolean; materiais: { id: string; nome: string; unidade: string; necessario: number; disponivel: number; falta: number; ativo: boolean }[] }
export interface AnaliseOrcamento { receita: number; custoTotal: number | null; margemValor: number | null; margemPercentual: number | null; completa: boolean; itens: ItemAnalise[] }

export interface Contato { id: string; tipo: MeioContato; dataHora: string; observacao: string; registradoPor: string; criadoEm: string }
export interface DecisaoResultado { orcamento: OrcamentoDetalhe; pedidoGerado: PedidoVinculado | null; materiais: MateriaisPedido | null }

export interface PedidoListaItem {
  id: string; numero: number; orcamentoId: string; orcamentoNumero: number; clienteId: string; cliente: string; data: string;
  valorTotal: number; prazoEntrega: string; responsavelId: string; responsavel: string; situacao: SituacaoPedido; criadoEm: string;
  alertas: AlertasPedido;
}

/** Alertas calculados pela API só para pedidos não entregues/cancelados. `materiaisEmFalta`: "Nome (faltam N un)". */
export interface AlertasPedido { semFichaTecnica: boolean; faltaMaterial: boolean; materiaisEmFalta: string[]; prazoVencido: boolean }

/** PATCH /pedidos/{id}/status. Número (até 20) e data da NF só na transição para NotaFiscalEmitida; em outra transição → 400. */
export interface AtualizarSituacaoPedidoRequisicao { novaSituacao: SituacaoPedido; observacao?: string | null; versao?: number; numeroNotaFiscal?: string | null; dataEmissaoNotaFiscal?: string | null }
export interface PedidoDetalhe {
  id: string; numero: number; situacao: SituacaoPedido; cliente: ClienteCard;
  origem: { orcamentoId: string; orcamentoNumero: number; validadeOrcamento: string; aprovadoEm: string | null; meioContato: MeioContato | null; decisaoRegistradaPor: string | null };
  dataPedido: string; criadoEm: string; prazoEntrega: string; prazoEstimadoDiasUteis: number; condicaoPagamento: string | null;
  observacoesComerciais: string | null; observacaoDecisao: string | null; responsavelId: string; responsavel: string;
  itens: ItemDetalhe[]; resumo: ResumoFinanceiro; proximaSituacao: SituacaoPedido | null; podeCancelar: boolean;
  entregueEm: string | null; canceladoEm: string | null; motivoCancelamento: string | null; versao: number;
  /** Preenchidos na etapa "Nota fiscal emitida" (opcionais; data no formato AAAA-MM-DD). */
  numeroNotaFiscal?: string | null; dataEmissaoNotaFiscal?: string | null;
}

export interface Dashboard {
  indicadores: {
    orcamentosEmElaboracao: number; orcamentosCriadosHoje: number; aguardandoRetorno: number; aguardandoVencemEm3Dias: number;
    aprovadosNoMes: number; valorAprovadoNoMes: number; pedidosEmAndamento: number; pedidosConcluidosNoMes: number; mesReferencia: string; valorEntregueNoMes: number; inicioMes: string; fimMes: string; materiasParaReposicao: number;
    pedidosComPendencia: number;
  };
  orcamentosRecentes: OrcamentoListaItem[];
  aguardandoRetorno: { id: string; numero: number; cliente: string; valorTotal: number; apresentadoEm: string | null; validade: string; diasParaVencer: number }[];
  totalAguardandoRetorno: number;
}

export type CanalProposta = "Email" | "WhatsApp";
export interface ModeloProposta { id: string; canal: CanalProposta; assunto: string; mensagem: string; versao: number }
export interface EnvioProposta { id: string; situacao: "EmProcessamento" | "Enviado" | "NaoConfirmado"; destinatario: string; assunto: string; criadoEm: string; concluidoEm: string | null }
export interface PreparacaoProposta { emailDisponivel: boolean; email: string | null; whatsApp: string | null; assunto: string; mensagemEmail: string; mensagemWhatsApp: string; versao: number; ultimoEnvio: EnvioProposta | null }
export interface EnviarPropostaRequest { chaveEnvio: string; destinatario: string; assunto: string; mensagem: string; versao: number }

// Item 2 — consulta de CNPJ em bases públicas (falha/limite/não encontrado: encontrado=false + mensagem).
export interface InscricaoEstadual { numero: string; uf: string; ativa: boolean }
export interface ConsultaCnpj {
  encontrado: boolean; fonte: string | null; razaoSocial: string | null; nomeFantasia: string | null;
  telefone: string | null; email: string | null; endereco: Endereco | null; inscricoesEstaduais: InscricaoEstadual[]; mensagem: string | null;
}

/** Item 4 — dados da empresa. Campos nulos = não gravados no banco (o PDF usa Empresa__* como reserva). */
export interface EmpresaPublica {
  nomeFantasia: string; razaoSocial: string | null; cnpj: string | null; inscricaoEstadual: string | null; endereco: string | null;
  telefone: string | null; whatsApp: string | null; email: string | null; site: string | null; logoAnexoId: string | null; configurado: boolean;
}
export interface DadosEmpresaCampos {
  nomeFantasia: string | null; razaoSocial: string | null; cnpj: string | null; inscricaoEstadual: string | null;
  cep: string | null; logradouro: string | null; numero: string | null; complemento: string | null; bairro: string | null; cidade: string | null; uf: string | null;
  telefone: string | null; whatsApp: string | null; email: string | null; site: string | null; logoAnexoId: string | null;
}
export interface DadosEmpresa extends DadosEmpresaCampos {
  logo: Anexo | null; versao: number; atualizadoEm: string | null; atualizadoPor: string | null; configurado: boolean; efetivo: EmpresaPublica;
}
/** versao: a versão em edição (0 antes do primeiro salvamento); divergente → 409. */
export interface DadosEmpresaRequisicao extends Partial<DadosEmpresaCampos> { versao: number }

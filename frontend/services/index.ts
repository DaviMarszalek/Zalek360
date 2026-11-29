import { api } from "@/lib/api";
import axios from "axios";
import type {
  CanalProposta, EnvioProposta, ModeloProposta, PreparacaoProposta, EnviarPropostaRequest, AnaliseOrcamento, AnaliseOrcamentoRequest, OpcaoCatalogo, OpcaoCatalogoRequisicao, NovaOpcaoRequisicao, Anexo, Calculo, ClienteDetalhe, ClienteListaItem, ClienteRequisicao, ClienteVisaoGeral, Contato, Dashboard, DecisaoResultado,
  HistoricoEvento, ItemDetalhe, ListaComContagem, ListaFiltrada, LoginResposta, MeioContato, ObservacaoCliente, OpcoesOrcamento,
  OrcamentoDetalhe, OrcamentoListaItem, OrcamentoRequisicao, OrcamentoResumo, Pagina, PedidoDetalhe, PedidoListaItem, PedidoResumo,
  CompraMateriaPrima, FichaTecnica, MateriaPrima, MateriaPrimaRequisicao, MateriaisPedido, PendenciaEstoquePedido, MovimentoMateriaPrima, Produto, ProdutoFichaTecnica, ProdutoRequisicao, ResultadoDecisao, SituacaoCompraMateriaPrima, SituacaoOrcamento, SituacaoPedido, TipoPessoa, Usuario, VerificacaoDocumento,
  AtualizarSituacaoPedidoRequisicao,
} from "@/types/api";
import type { ConsultaCnpj } from "@/types/api";
import type { DadosEmpresa, DadosEmpresaRequisicao, EmpresaPublica } from "@/types/api";

type Params = Record<string, string | number | undefined | null>;
const limpar = (p: Params) => Object.fromEntries(Object.entries(p).filter(([, v]) => v !== undefined && v !== null && v !== ""));

/** Resposta da ViaCEP (API pública, sem autenticação). `erro` vem presente (bool ou string, a depender da versão) quando o CEP não existe. */
export interface EnderecoCep { cep: string; logradouro: string; complemento: string; bairro: string; localidade: string; uf: string; erro?: boolean | string }

const TEMPO_LIMITE_CEP_MS = 8_000;

/** Preenchimento automático de endereço a partir do CEP. Chamada direta ao provedor público (não passa pelo backend). */
export const cepService = {
  consultar: async (cepDigitos: string, signal?: AbortSignal): Promise<EnderecoCep | null> => {
    // Sem limite, uma resposta atrasada sobrescreveria o endereço que o usuário já digitou à mão.
    const controle = new AbortController();
    const limite = setTimeout(() => controle.abort(), TEMPO_LIMITE_CEP_MS);
    signal?.addEventListener("abort", () => controle.abort(), { once: true });
    try {
      const resposta = await fetch(`https://viacep.com.br/ws/${cepDigitos}/json/`, { signal: controle.signal });
      if (!resposta.ok) throw new Error("Falha ao consultar o CEP.");
      const dados: EnderecoCep = await resposta.json();
      return dados.erro ? null : dados;
    } finally {
      clearTimeout(limite);
    }
  },
};

export const authService = {
  login: (email: string, senha: string, manterConectado: boolean) =>
    api.post<LoginResposta>("/auth/login", { email, senha, manterConectado }).then((r) => r.data),
  logout: () => api.post("/auth/logout"),
  me: () => api.get<Usuario>("/auth/me").then((r) => r.data),
};

export const clientesService = {
  listar: (p: { busca?: string; tipo?: TipoPessoa | ""; cidade?: string; pagina?: number }) =>
    api.get<Pagina<ClienteListaItem>>("/clientes", { params: limpar({ ...p, tamanhoPagina: 20 }) }).then((r) => r.data),
  cidades: () => api.get<string[]>("/clientes/cidades").then((r) => r.data),
  verificarDocumento: (documento: string, tipo: TipoPessoa, excetoId?: string) =>
    api.get<VerificacaoDocumento>("/clientes/verificar-documento", { params: limpar({ documento, tipo, excetoId }) }).then((r) => r.data),
  criar: (dados: ClienteRequisicao) => api.post<ClienteDetalhe>("/clientes", dados).then((r) => r.data),
  atualizar: (id: string, dados: ClienteRequisicao) => api.put<ClienteDetalhe>(`/clientes/${id}`, dados).then((r) => r.data),
  obter: (id: string) => api.get<ClienteDetalhe>(`/clientes/${id}`).then((r) => r.data),
  visaoGeral: (id: string) => api.get<ClienteVisaoGeral>(`/clientes/${id}/visao-geral`).then((r) => r.data),
  orcamentos: (id: string, p: { de?: string; ate?: string; status?: SituacaoOrcamento | "" }) =>
    api.get<ListaFiltrada<OrcamentoResumo>>(`/clientes/${id}/orcamentos`, { params: limpar(p) }).then((r) => r.data),
  pedidos: (id: string, p: { de?: string; ate?: string; status?: SituacaoPedido | "" }) =>
    api.get<ListaFiltrada<PedidoResumo>>(`/clientes/${id}/pedidos`, { params: limpar(p) }).then((r) => r.data),
  historico: (id: string, p: { de?: string; ate?: string; tipo?: string; statusOrcamento?: string; statusPedido?: string }) =>
    api.get<HistoricoEvento[]>(`/clientes/${id}/historico`, { params: limpar(p) }).then((r) => r.data),
  observacoes: (id: string) => api.get<ObservacaoCliente[]>(`/clientes/${id}/observacoes`).then((r) => r.data),
  adicionarObservacao: (id: string, texto: string) => api.post<ObservacaoCliente>(`/clientes/${id}/observacoes`, { texto }).then((r) => r.data),
  /** Envia só os dígitos (a máscara tem "/"). CNPJ inválido: 400 CNPJ_INVALIDO. */
  consultarCnpj: (cnpj: string) => api.get<ConsultaCnpj>(`/clientes/cnpj/${cnpj.replace(/\D/g, "")}`).then((r) => r.data),
};

export const orcamentosService = {
  analisar: (dados: AnaliseOrcamentoRequest, signal?: AbortSignal) => api.post<AnaliseOrcamento>("/orcamentos/analise-interna", dados, { signal }).then(r => r.data),
  analiseInterna: (id: string, signal?: AbortSignal) => api.get<AnaliseOrcamento>(`/orcamentos/${id}/analise-interna`, { signal }).then(r => r.data),
  exportarPdf: async (id: string, inline = false, registrar = true) => {
    try {
      const url = `/orcamentos/${id}/${registrar ? "exportacoes" : "exportar-pdf"}`;
      const r = registrar
        ? await api.post<Blob>(url, null, { params: { inline }, responseType: "blob", headers: { Accept: "application/pdf" } })
        : await api.get<Blob>(url, { params: { inline }, responseType: "blob", headers: { Accept: "application/pdf" } });
      const disposicao = String(r.headers["content-disposition"] ?? "");
      const utf8 = disposicao.match(/filename\*=UTF-8''([^;]+)/i)?.[1];
      const simples = disposicao.match(/filename="([^"]+)"|filename=([^;]+)/i);
      let nome = simples?.[1] ?? simples?.[2]?.trim() ?? "Orcamento.pdf";
      if (utf8) { try { nome = decodeURIComponent(utf8); } catch { /* Usa filename simples. */ } }
      nome = nome.replace(/[\\/\x00-\x1f]/g, "-");
      return { arquivo: r.data, nome };
    } catch (erro) {
      if (axios.isAxiosError(erro) && erro.response?.data instanceof Blob) {
        try { erro.response.data = JSON.parse(await erro.response.data.text()); } catch { /* erroDaApi usa mensagem genérica. */ }
      }
      throw erro;
    }
  },
  listar: (p: { busca?: string; status?: SituacaoOrcamento | ""; responsavelId?: string; clienteId?: string; de?: string; ate?: string; pagina?: number }) =>
    api.get<ListaComContagem<OrcamentoListaItem>>("/orcamentos", { params: limpar({ ...p, tamanhoPagina: 20 }) }).then((r) => r.data),
  obter: (id: string) => api.get<OrcamentoDetalhe>(`/orcamentos/${id}`).then((r) => r.data),
  criar: (dados: OrcamentoRequisicao) => api.post<OrcamentoDetalhe>("/orcamentos", dados).then((r) => r.data),
  atualizar: (id: string, dados: OrcamentoRequisicao) => api.put<OrcamentoDetalhe>(`/orcamentos/${id}`, dados).then((r) => r.data),
  calcular: (itens: { quantidade: number | null; valorUnitario: number | null; valorPersonalizacaoUnitario: number | null }[], desconto: number | null) =>
    api.post<Calculo>("/orcamentos/calculo", { itens, desconto }).then((r) => r.data),
  itens: (id: string) => api.get<ItemDetalhe[]>(`/orcamentos/${id}/itens`).then((r) => r.data),
  historico: (id: string, categoria?: string) =>
    api.get<HistoricoEvento[]>(`/orcamentos/${id}/historico`, { params: limpar({ categoria }) }).then((r) => r.data),
  contatos: (id: string) => api.get<Contato[]>(`/orcamentos/${id}/contatos`).then((r) => r.data),
  registrarContato: (id: string, dados: { tipo: MeioContato | null; dataHora: string | null; observacao: string }) =>
    api.post<Contato>(`/orcamentos/${id}/contatos`, dados).then((r) => r.data),
  marcarAguardando: (id: string, meioApresentacao: MeioContato | null, versao: number) =>
    api.post<OrcamentoDetalhe>(`/orcamentos/${id}/aguardando-retorno`, { meioApresentacao, versao }).then((r) => r.data),
  registrarDecisao: (id: string, dados: { resultado: ResultadoDecisao | null; meioContato: MeioContato | null; dataHora: string | null; motivo: string; observacao: string; versao: number }) =>
    api.post<DecisaoResultado>(`/orcamentos/${id}/decisao`, dados).then((r) => r.data),
  motivos: () => api.get<string[]>("/orcamentos/motivos-decisao").then((r) => r.data),
};

export const pedidosService = {
  listar: (p: { busca?: string; status?: SituacaoPedido | ""; responsavelId?: string; clienteId?: string; dataReferencia?: "Criacao" | "Entrega"; de?: string; ate?: string; pagina?: number; comPendencia?: boolean }) =>
    api.get<ListaComContagem<PedidoListaItem>>("/pedidos", { params: limpar({ ...p, comPendencia: p.comPendencia ? "true" : undefined, tamanhoPagina: 20 }) }).then((r) => r.data),
  obter: (id: string) => api.get<PedidoDetalhe>(`/pedidos/${id}`).then((r) => r.data),
  historico: (id: string) => api.get<HistoricoEvento[]>(`/pedidos/${id}/historico`).then((r) => r.data),
  /** `notaFiscal` só na transição para "Nota fiscal emitida" (em outra transição a API recusa com 400). */
  atualizarStatus: (id: string, novaSituacao: SituacaoPedido, observacao: string, versao: number,
    notaFiscal?: Pick<AtualizarSituacaoPedidoRequisicao, "numeroNotaFiscal" | "dataEmissaoNotaFiscal">) =>
    api.patch<PedidoDetalhe>(`/pedidos/${id}/status`, { novaSituacao, observacao, versao, ...notaFiscal } satisfies AtualizarSituacaoPedidoRequisicao).then((r) => r.data),
};

export const anexosService = {
  enviar: (arquivo: File, aoProgredir?: (percentual: number) => void) => {
    const form = new FormData();
    form.append("arquivo", arquivo);
    return api.post<Anexo>("/anexos", form, {
      headers: { "Content-Type": "multipart/form-data" },
      timeout: 300_000,
      onUploadProgress: (e) => aoProgredir?.(e.total ? Math.round((e.loaded / e.total) * 100) : 0),
    }).then((r) => r.data);
  },
  remover: (id: string) => api.delete(`/anexos/${id}`),
  url: (id: string, inline = false) => `/api/anexos/${id}/download${inline ? "?inline=true" : ""}`,
};

export const dashboardService = { obter: () => api.get<Dashboard>("/dashboard").then((r) => r.data) };
export const empresaService = { obter: () => api.get<EmpresaPublica>("/empresa").then((r) => r.data) };

export const catalogoService = {
  listarProdutos: (busca: string, incluirInativos: boolean, signal?: AbortSignal) => api.get<Produto[]>("/produtos/catalogo", { params: { busca, incluirInativos }, signal }).then(r => r.data),
  obterProduto: (id: string) => api.get<Produto>(`/produtos/${id}`).then(r => r.data),
  atualizarProduto: (id: string, dados: ProdutoRequisicao) => api.put<Produto>(`/produtos/${id}`, dados).then(r => r.data),
  duplicarProduto: (id: string, nome: string) => api.post<Produto>(`/produtos/${id}/duplicar`, { nome }).then(r => r.data),
  situacaoProduto: (id: string, ativo: boolean, versao?: number) => api.patch<Produto>(`/produtos/${id}/status`, { ativo, versao }).then(r => r.data),
  excluirProduto: (id: string, versao?: number) => api.delete(`/produtos/${id}`, { params: { versao } }),
  opcoesAtivas: () => api.get<OpcaoCatalogo[]>("/catalogo/opcoes").then(r => r.data),
  cadastrarOpcao: (dados: NovaOpcaoRequisicao) => api.post<OpcaoCatalogo>("/catalogo/opcoes", dados).then(r => r.data),
  produtos: () => api.get<Produto[]>("/produtos").then((r) => r.data),
  criarProduto: (dados: ProdutoRequisicao) => api.post<Produto>("/produtos", dados).then((r) => r.data),
  opcoes: () => api.get<OpcoesOrcamento>("/produtos/opcoes").then((r) => r.data),
  responsaveis: () => api.get<Usuario[]>("/usuarios/responsaveis").then((r) => r.data),
};

export const configuracoesService = {
  opcoes: () => api.get<OpcaoCatalogo[]>("/configuracoes/opcoes").then(r => r.data),
  criarOpcao: (dados: OpcaoCatalogoRequisicao) => api.post<OpcaoCatalogo>("/configuracoes/opcoes", dados).then(r => r.data),
  atualizarOpcao: (id: string, dados: OpcaoCatalogoRequisicao) => api.put<OpcaoCatalogo>(`/configuracoes/opcoes/${id}`, dados).then(r => r.data),
  dadosEmpresa: () => api.get<DadosEmpresa>("/configuracoes/empresa").then(r => r.data),
  salvarDadosEmpresa: (dados: DadosEmpresaRequisicao) => api.put<DadosEmpresa>("/configuracoes/empresa", dados).then(r => r.data),
};

export const estoqueService = {
  pendencias: () => api.get<PendenciaEstoquePedido[]>("/estoque/pendencias").then((r) => r.data),
  materias: () => api.get<MateriaPrima[]>("/estoque/materias-primas").then((r) => r.data),
  movimentos: (materiaPrimaId: string) => api.get<MovimentoMateriaPrima[]>(`/estoque/materias-primas/${materiaPrimaId}/movimentos`).then((r) => r.data),
  listarMovimentos: (p: { pagina?: number; materiaPrimaId?: string }) =>
    api.get<Pagina<MovimentoMateriaPrima>>("/estoque/movimentos", { params: limpar({ ...p, tamanhoPagina: 20 }) }).then((r) => r.data),
  criarMateria: (dados: MateriaPrimaRequisicao) => api.post<MateriaPrima>("/estoque/materias-primas", dados).then((r) => r.data),
  atualizarMateria: (id: string, dados: MateriaPrimaRequisicao) => api.put<MateriaPrima>(`/estoque/materias-primas/${id}`, dados).then((r) => r.data),
  definirMateriaAtiva: (id: string, ativo: boolean) => api.patch<MateriaPrima>(`/estoque/materias-primas/${id}/status`, { ativo }).then((r) => r.data),
  fichas: () => api.get<ProdutoFichaTecnica[]>("/estoque/fichas-tecnicas").then((r) => r.data),
  salvarFicha: (produtoId: string, materiais: { materiaPrimaId: string; quantidadePorUnidade: number }[]) => api.put<FichaTecnica>(`/estoque/fichas-tecnicas/${produtoId}`, { produtoId, materiais }).then((r) => r.data),
  compras: () => api.get<CompraMateriaPrima[]>("/estoque/compras").then((r) => r.data),
  criarCompra: (dados: { materiaPrimaId: string; quantidade: number; fornecedor: string; dataPrevista: string }) => api.post<CompraMateriaPrima>("/estoque/compras", dados).then((r) => r.data),
  atualizarSituacaoCompra: (id: string, situacao: SituacaoCompraMateriaPrima) => api.patch<CompraMateriaPrima>(`/estoque/compras/${id}/situacao`, { situacao }).then((r) => r.data),
  reservasPedido: (pedidoId: string) => api.get<MateriaisPedido>(`/pedidos/${pedidoId}/materiais`).then((r) => r.data),
  aplicarFichaPedido: (pedidoId: string) => api.post<MateriaisPedido>(`/pedidos/${pedidoId}/materiais/ficha-tecnica`).then((r) => r.data),
  atualizarMateriaisPedido: (pedidoId: string, materiais: { materiaPrimaId: string; quantidade: number }[]) => api.put<MateriaisPedido>(`/pedidos/${pedidoId}/materiais`, materiais).then((r) => r.data),
};

export const propostaService = {
  preparar: (id: string) => api.get<PreparacaoProposta>(`/orcamentos/${id}/proposta`).then(r => r.data),
  enviar: (id: string, dados: EnviarPropostaRequest) => api.post<{ envio: EnvioProposta; orcamento: OrcamentoDetalhe }>(`/orcamentos/${id}/proposta/email`, dados).then(r => r.data),
  consultar: (id: string, chave: string) => api.get<EnvioProposta>(`/orcamentos/${id}/proposta/email/${chave}`).then(r => r.data),
  confirmar: (id: string, canal: CanalProposta, versao: number) => api.post<OrcamentoDetalhe>(`/orcamentos/${id}/proposta/confirmacao`, { canal, versao }).then(r => r.data),
  pdf: async (id: string) => {
    try { return (await api.post<Blob>(`/orcamentos/${id}/proposta/pdf`, null, { responseType: "blob" })).data; }
    catch (erro) { if (axios.isAxiosError(erro) && erro.response?.data instanceof Blob) { try { erro.response.data = JSON.parse(await erro.response.data.text()); } catch { } } throw erro; }
  },
  modelos: () => api.get<{ emailDisponivel: boolean; modelos: ModeloProposta[] }>("/configuracoes/modelos-proposta").then(r => r.data),
  salvarModelo: (id: string, dados: { assunto: string; mensagem: string; versao: number }) => api.put<ModeloProposta>(`/configuracoes/modelos-proposta/${id}`, dados).then(r => r.data),
};

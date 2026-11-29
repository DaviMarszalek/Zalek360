"use client";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useEffect, useRef, useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { AlertTriangle, Building2, CheckCircle2, Loader2, Search, User } from "lucide-react";
import { Aviso, Botao, CabecalhoPagina, Campo, Cartao, Entrada, AreaTexto } from "@/components/ui";
import { Voltar } from "@/features/comum";
import { useToast } from "@/components/ui/toast";
import { cepService, clientesService } from "@/services";
import { useUsuarioAtual } from "@/hooks";
import { erroCampo, erroDaApi } from "@/lib/api";
import { cn } from "@/lib/utils";
import { documento as fmtDocumento, mascaraCep, mascaraDocumento, numeroDocumento, somenteDigitos, telefone } from "@/utils/formatos";
import type { ClienteDetalhe, ClienteExistente, ClienteRequisicao, ErroApi, TipoPessoa, VerificacaoDocumento } from "@/types/api";
import { aplicarConsulta, cnpjValido } from "./consultaCnpj";
import { ListaContatos, ListaEnderecos } from "./ListasContatosEnderecos";
import {
  contatosIniciais, contatoVazio, deVisaoPlana, enderecosIniciais, enderecoVazio, marcarPrincipal, paraEnvio, religarErros, removerItem, visaoPlana,
  type ContatoForm, type EnderecoForm,
} from "./regrasListas";
import { PainelConsultaCnpj } from "./PainelConsultaCnpj";

type AbaFormulario = "identificacao" | "contato" | "endereco" | "observacoes";
const abaPorCampo: Record<string, AbaFormulario> = {
  tipoPessoa: "identificacao", documento: "identificacao", nomeRazaoSocial: "identificacao", nomeFantasia: "identificacao", inscricaoEstadual: "identificacao",
  contato: "contato", contatoNome: "contato", contatoCargo: "contato", telefone: "contato", whatsApp: "contato", email: "contato",
  cep: "endereco", logradouro: "endereco", numero: "endereco", complemento: "endereco", bairro: "endereco", cidade: "endereco", uf: "endereco",
  observacaoInicial: "observacoes",
};
const ordemAbas: AbaFormulario[] = ["identificacao", "contato", "endereco", "observacoes"];
const rotuloAba: Record<AbaFormulario, string> = { identificacao: "Identificação", contato: "Contato", endereco: "Endereço", observacoes: "Observações" };
const abaDoCampo = (campo: string): AbaFormulario | undefined =>
  campo.startsWith("contatos") ? "contato" : campo.startsWith("enderecos") ? "endereco" : abaPorCampo[campo];
function primeiraAbaComErro(erros: Record<string, string[]>): AbaFormulario | undefined {
  return ordemAbas.find((aba) => Object.entries(erros).some(([campo, mensagens]) => abaDoCampo(campo) === aba && mensagens.length > 0));
}

function inicial(c?: ClienteDetalhe, nome?: string | null, doc?: string | null): ClienteRequisicao {
  if (c) return {
    tipoPessoa: c.tipoPessoa, documento: mascaraDocumento(c.documento, c.tipoPessoa), nomeRazaoSocial: c.nomeRazaoSocial, nomeFantasia: c.nomeFantasia ?? "",
    inscricaoEstadual: c.inscricaoEstadual ?? "",
    contatoNome: c.contatoNome ?? "", contatoCargo: c.contatoCargo ?? "", telefone: telefone(c.telefone), whatsApp: telefone(c.whatsApp), email: c.email ?? "",
    cep: mascaraCep(c.endereco.cep ?? ""), logradouro: c.endereco.logradouro ?? "", numero: c.endereco.numero ?? "", complemento: c.endereco.complemento ?? "",
    bairro: c.endereco.bairro ?? "", cidade: c.endereco.cidade ?? "", uf: c.endereco.uf ?? "", versao: c.versao,
  };
  const digitos = somenteDigitos(doc);
  const tipo: TipoPessoa = digitos.length === 11 ? "PessoaFisica" : "PessoaJuridica";
  return { tipoPessoa: tipo, documento: digitos ? mascaraDocumento(digitos, tipo) : "", nomeRazaoSocial: nome ?? "", nomeFantasia: nome ?? "", inscricaoEstadual: "", contatoNome: "", contatoCargo: "",
    telefone: "", whatsApp: "", email: "", cep: "", logradouro: "", numero: "", complemento: "", bairro: "", cidade: "", uf: "", observacaoInicial: "" };
}

function CartaoDuplicado({ existente }: { existente: ClienteExistente }) {
  return (
    <div className="mt-3 rounded-lg border border-amber-200 bg-amber-50 p-4 text-sm">
      <p className="flex items-center gap-2 font-medium text-amber-900"><AlertTriangle className="h-4 w-4" />Este {existente.tipoPessoa === "PessoaFisica" ? "CPF" : "CNPJ"} já está cadastrado</p>
      <div className="mt-3 rounded-md border border-amber-200 bg-white p-3">
        <p className="font-medium">{existente.nome}</p>
        <p className="numero mt-0.5 text-xs text-texto-fraco">{fmtDocumento(existente.documento)}{existente.cidade && ` · ${existente.cidade}`}{existente.ultimoOrcamentoNumero && ` · último orçamento ${numeroDocumento(existente.ultimoOrcamentoNumero)}`}</p>
      </div>
      <p className="mt-2 text-amber-900/80">Não é possível cadastrar o mesmo documento duas vezes. Use o cadastro existente.</p>
      <div className="mt-3 flex flex-wrap gap-2">
        <Link href={`/clientes/${existente.id}`}><Botao variante="secundaria" tamanho="sm">Abrir cliente</Botao></Link>
        <Link href={`/orcamentos/novo?clienteId=${existente.id}`}><Botao tamanho="sm">Criar orçamento para este cliente</Botao></Link>
      </div>
    </div>
  );
}

export function FormularioCliente({ cliente }: { cliente?: ClienteDetalhe }) {
  const { data: usuario } = useUsuarioAtual();
  const router = useRouter();
  const params = useSearchParams();
  const qc = useQueryClient();
  const toast = useToast();
  const edicao = !!cliente;
  const [f, setF] = useState<ClienteRequisicao>(() => inicial(cliente, params.get("nome"), params.get("documento")));
  const [erro, setErro] = useState<ErroApi | null>(null);
  const [verificacao, setVerificacao] = useState<VerificacaoDocumento | null>(null);
  const [verificando, setVerificando] = useState(false);
  const [erroVerificacao, setErroVerificacao] = useState(false);
  const [criarOrcamento, setCriarOrcamento] = useState(false);
  const [aba, setAba] = useState<"identificacao" | "contato" | "endereco" | "observacoes">("identificacao");
  // Item 1 — listas de contatos e endereços (o 1º item de cada lista mantém os ids históricos dos campos).
  const [contatos, setContatos] = useState<ContatoForm[]>(() => contatosIniciais(cliente));
  const [enderecos, setEnderecos] = useState<EnderecoForm[]>(() => enderecosIniciais(cliente));
  const indicesEnviados = useRef<{ contatos: number[]; enderecos: number[] }>({ contatos: [], enderecos: [] });
  // CEP digitado pelo usuário (e em qual endereço): só ele dispara o ViaCEP. CEP vindo da consulta de CNPJ nunca aciona o preenchimento.
  const [cepDigitado, setCepDigitado] = useState<{ chave: string; cep: string } | null>(null);
  const pj = f.tipoPessoa === "PessoaJuridica";
  const fAtual = useRef(f);
  fAtual.current = f;

  // Item 2 — consulta de CNPJ em bases públicas. Uma consulta por CNPJ (a chave da query deduplica blur + clique e
  // guarda o resultado); o resultado só vale para o CNPJ atualmente digitado.
  const digitosDocumento = somenteDigitos(f.documento);
  const cnpjOk = pj && cnpjValido(digitosDocumento);
  const [alvoCnpj, setAlvoCnpj] = useState<string | null>(null);
  const [cnpjDispensado, setCnpjDispensado] = useState<string | null>(null);
  const [pedidoFocoPainel, setPedidoFocoPainel] = useState({ cnpj: "", n: 0 });
  const [preenchidosPorAba, setPreenchidosPorAba] = useState<Partial<Record<AbaFormulario, number>>>({});
  const [anuncio, setAnuncio] = useState("");
  const [focarAnuncio, setFocarAnuncio] = useState(0);
  const regiaoAnuncio = useRef<HTMLDivElement>(null);
  const verificacaoPendente = useRef<{ digitos: string; promessa: Promise<VerificacaoDocumento | null> } | null>(null);
  const verificacaoFeita = useRef<{ digitos: string; resultado: VerificacaoDocumento } | null>(null);
  const consultaCnpj = useQuery({
    queryKey: ["consulta-cnpj", alvoCnpj],
    queryFn: () => clientesService.consultarCnpj(alvoCnpj!),
    enabled: !!alvoCnpj,
    staleTime: Infinity,
    gcTime: 10 * 60_000,
    retry: false,
    refetchOnWindowFocus: false,
  });
  const consultaValeAgora = pj && alvoCnpj !== null && alvoCnpj === digitosDocumento;
  const buscandoCnpj = consultaValeAgora && consultaCnpj.isFetching;

  const set = <K extends keyof ClienteRequisicao>(campo: K, valor: ClienteRequisicao[K]) => {
    setF((v) => ({ ...v, [campo]: valor }));
    limparErros((k) => k === campo);
  };

  /** Remove do resumo de erros as chaves indicadas (ex.: o campo editado). */
  function limparErros(remover: (chave: string) => boolean) {
    setErro((atual) => {
      if (!atual || !Object.keys(atual.errors).some(remover)) return atual;
      return { ...atual, errors: Object.fromEntries(Object.entries(atual.errors).filter(([k]) => !remover(k))) };
    });
  }

  const meiosContato = ["telefone", "whatsApp", "email"];
  function alterarContato(indice: number, campo: keyof ContatoForm, valor: string) {
    setContatos((lista) => lista.map((c, i) => (i === indice ? { ...c, [campo]: valor } : c)));
    limparErros((k) => k === `contatos[${indice}].${campo}` || k === `contatos[${indice}]` || (meiosContato.includes(campo) && (k === "contatos" || k === "contato")));
  }
  function alterarEndereco(indice: number, campo: keyof EnderecoForm, valor: string) {
    setEnderecos((lista) => lista.map((e, i) => (i === indice ? { ...e, [campo]: valor } : e)));
    limparErros((k) => k === `enderecos[${indice}].${campo}` || k === `enderecos[${indice}]`);
  }
  function digitarCep(indice: number, valor: string) {
    alterarEndereco(indice, "cep", valor);
    setCepDigitado({ chave: enderecos[indice].chave, cep: somenteDigitos(valor) });
  }
  // Remover ou incluir itens muda os índices: os erros por item daquela lista deixam de valer.
  const limparErrosDaLista = (lista: "contatos" | "enderecos") => limparErros((k) => k.startsWith(lista) || (lista === "contatos" && k === "contato"));

  // UC01 — preenchimento automático de endereço pelo CEP (ViaCEP), no endereço em que o CEP foi digitado. A chave da consulta
  // inclui os dígitos, e a resposta só é aplicada se aquele endereço ainda tiver o mesmo CEP.
  const cepConsulta = cepDigitado?.cep ?? "";
  const consultaCep = useQuery({
    queryKey: ["cep", cepConsulta],
    queryFn: ({ signal }) => cepService.consultar(cepConsulta, signal),
    enabled: cepConsulta.length === 8,
    staleTime: 30 * 60_000,
    retry: false,
  });

  useEffect(() => {
    const endereco = consultaCep.data;
    if (!endereco || !cepDigitado) return;
    setEnderecos((lista) => lista.map((v) => v.chave !== cepDigitado.chave || somenteDigitos(v.cep) !== cepDigitado.cep ? v : ({
      ...v,
      logradouro: endereco.logradouro || v.logradouro,
      bairro: endereco.bairro || v.bairro,
      cidade: endereco.localidade || v.cidade,
      uf: endereco.uf || v.uf,
      complemento: endereco.complemento || v.complemento,
    })));
  }, [consultaCep.data]); // eslint-disable-line react-hooks/exhaustive-deps
  const enderecoDoCep = cepDigitado && cepConsulta.length === 8 ? enderecos.find((e) => e.chave === cepDigitado.chave) : undefined;
  const situacaoCep = enderecoDoCep && somenteDigitos(enderecoDoCep.cep) === cepConsulta ? {
    chave: enderecoDoCep.chave, buscando: consultaCep.isFetching, falhou: consultaCep.isError,
    naoEncontrado: consultaCep.data === null, preenchido: !!consultaCep.data,
  } : null;

  /** Verifica duplicidade uma vez por documento (blur e clique no botão compartilham a mesma chamada). */
  function garantirVerificacao(d: string, tipo: TipoPessoa): Promise<VerificacaoDocumento | null> {
    if (verificacaoFeita.current?.digitos === d) return Promise.resolve(verificacaoFeita.current.resultado);
    if (verificacaoPendente.current?.digitos === d) return verificacaoPendente.current.promessa;
    const promessa = (async () => {
      setVerificando(true); setErroVerificacao(false);
      try {
        const v = await clientesService.verificarDocumento(d, tipo, cliente?.id);
        if (somenteDigitos(fAtual.current.documento) === d) { setVerificacao(v); verificacaoFeita.current = { digitos: d, resultado: v }; }
        return v;
      } catch { setVerificacao(null); setErroVerificacao(true); return null; }
      finally { setVerificando(false); if (verificacaoPendente.current?.digitos === d) verificacaoPendente.current = null; }
    })();
    verificacaoPendente.current = { digitos: d, promessa };
    return promessa;
  }

  async function verificarDocumento() {
    const d = somenteDigitos(f.documento);
    if (!d || !f.tipoPessoa) { setVerificacao(null); return null; }
    return garantirVerificacao(d, f.tipoPessoa);
  }

  /**
   * Consulta o CNPJ: só PJ com DV válido; a duplicidade vem antes (CNPJ já cadastrado não é consultado).
   * Ao sair do campo nunca repete um CNPJ já consultado; o botão reaproveita o resultado e só tenta de novo
   * quando a consulta anterior não encontrou dados.
   */
  async function consultarCnpj(origem: "auto" | "botao") {
    const d = somenteDigitos(f.documento);
    if (!pj || !cnpjValido(d)) return;
    const v = await garantirVerificacao(d, "PessoaJuridica");
    if (somenteDigitos(fAtual.current.documento) !== d || fAtual.current.tipoPessoa !== "PessoaJuridica" || v?.clienteExistente) return;
    if (origem === "auto") { setAlvoCnpj(d); return; }
    setCnpjDispensado(null);
    setAnuncio("");
    if (alvoCnpj === d && consultaCnpj.data && !consultaCnpj.data.encontrado) void consultaCnpj.refetch();
    setAlvoCnpj(d);
    setPedidoFocoPainel((atual) => ({ cnpj: d, n: atual.n + 1 }));
  }

  function aoSairDoDocumento() {
    const d = somenteDigitos(f.documento);
    const cnpjSalvoSemMudanca = edicao && d === somenteDigitos(cliente?.documento);
    if (cnpjOk && !cnpjSalvoSemMudanca) void consultarCnpj("auto");
    else void verificarDocumento();
  }

  function aplicarDadosCnpj(resultado: ReturnType<typeof aplicarConsulta>) {
    // A consulta trabalha com a visão plana: identificação no formulário; contato e endereço vão para os principais.
    const plano = resultado.formulario;
    setF((v) => ({ ...v, nomeRazaoSocial: plano.nomeRazaoSocial, nomeFantasia: plano.nomeFantasia, inscricaoEstadual: plano.inscricaoEstadual }));
    const listas = deVisaoPlana(plano, contatos, enderecos);
    setContatos(listas.contatos);
    setEnderecos(listas.enderecos);
    const campos = new Set<string>(resultado.campos);
    const iContato = contatos.findIndex((c) => c.principal);
    const iEndereco = enderecos.findIndex((e) => e.principal);
    limparErros((k) => campos.has(k)
      || [...campos].some((c) => k === `contatos[${iContato}].${c}` || k === `enderecos[${iEndereco}].${c}`)
      || ((k === "contatos" || k === "contato") && (campos.has("telefone") || campos.has("email"))));
    setPreenchidosPorAba(resultado.porAba);
    setCnpjDispensado(alvoCnpj);
    const resumo = ordemAbas.filter((a) => resultado.porAba[a]).map((a) => `${rotuloAba[a]} (${resultado.porAba[a]})`);
    setAnuncio(resumo.length > 0
      ? `Dados do CNPJ aplicados em: ${resumo.join(", ")}. Confira antes de salvar.`
      : "Nenhum campo alterado: os campos já preenchidos foram mantidos.");
    setFocarAnuncio((n) => n + 1);
  }

  useEffect(() => { if (focarAnuncio > 0) regiaoAnuncio.current?.focus(); }, [focarAnuncio]);

  const salvar = useMutation({
    mutationFn: () => {
      // Sempre envia as listas (sem itens totalmente vazios); os campos planos espelham os principais (compatibilidade).
      const envio = paraEnvio(contatos, enderecos, pj);
      indicesEnviados.current = { contatos: envio.indicesContatos, enderecos: envio.indicesEnderecos };
      const c = envio.contatos.find((x) => x.principal);
      const e = envio.enderecos.find((x) => x.principal);
      const corpo: ClienteRequisicao = { ...f, documento: somenteDigitos(f.documento), nomeFantasia: pj ? f.nomeFantasia : "", inscricaoEstadual: pj ? f.inscricaoEstadual : "",
        contatoNome: c?.nome ?? "", contatoCargo: c?.cargo ?? "", telefone: c?.telefone ?? "", whatsApp: c?.whatsApp ?? "", email: c?.email ?? "",
        cep: e?.cep ?? "", logradouro: e?.logradouro ?? "", numero: e?.numero ?? "", complemento: e?.complemento ?? "", bairro: e?.bairro ?? "",
        cidade: e?.cidade ?? "", uf: e?.uf ?? "", contatos: envio.contatos, enderecos: envio.enderecos };
      return edicao ? clientesService.atualizar(cliente!.id, corpo) : clientesService.criar(corpo);
    },
    onSuccess: (c) => {
      qc.invalidateQueries({ queryKey: ["clientes"] });
      qc.setQueryData(["cliente", c.id], c);
      toast("sucesso", edicao ? "Cadastro atualizado." : `Cliente ${c.nomeExibicao} cadastrado.`);
      router.push(criarOrcamento ? `/orcamentos/novo?clienteId=${c.id}` : `/clientes/${c.id}`);
    },
    onError: (e) => {
      const bruto = erroDaApi(e);
      const api = { ...bruto, errors: religarErros(bruto.errors ?? {}, indicesEnviados.current.contatos, indicesEnviados.current.enderecos) };
      setErro(api);
      const primeiraAba = primeiraAbaComErro(api.errors);
      if (primeiraAba) setAba(primeiraAba);
      const existente = (api.details as { clienteExistente?: ClienteExistente } | undefined)?.clienteExistente;
      if (existente) setVerificacao({ valido: true, disponivel: false, mensagem: api.message, clienteExistente: existente });
      window.scrollTo({ top: 0, behavior: "smooth" });
    },
  });

  const erroDoc = erroCampo(erro, "documento") ?? (verificacao && !verificacao.valido ? verificacao.mensagem ?? undefined : undefined);
  const e = (c: string) => erroCampo(erro, c);
  const qtdErros = erro ? Object.values(erro.errors).reduce((total, mensagens) => total + mensagens.length, 0) : 0;
  const abaPrimeiroErro = erro ? primeiraAbaComErro(erro.errors) : undefined;
  const mensagemPrimeiroErro = abaPrimeiroErro
    ? Object.entries(erro?.errors ?? {}).find(([campo, mensagens]) => abaDoCampo(campo) === abaPrimeiroErro && mensagens.length > 0)?.[1][0]
    : undefined;
  const painelVisivel = consultaValeAgora && !!consultaCnpj.data?.encontrado && !consultaCnpj.isFetching
    && !verificacao?.clienteExistente && cnpjDispensado !== alvoCnpj;
  const mensagemCnpj = buscandoCnpj ? "Buscando dados do CNPJ..."
    : !consultaValeAgora || verificacao?.clienteExistente ? ""
    : consultaCnpj.isError ? "Não foi possível consultar o CNPJ agora. Preencha os dados manualmente."
    : consultaCnpj.data && !consultaCnpj.data.encontrado ? consultaCnpj.data.mensagem ?? "Dados do CNPJ não encontrados. Preencha os dados manualmente."
    : anuncio ? anuncio
    : painelVisivel ? "Dados do CNPJ encontrados. Confira o painel antes de aplicar."
    : "";
  const contarErrosNaAba = (abaAlvo: AbaFormulario) => Object.entries(erro?.errors ?? {})
    .filter(([campo]) => abaDoCampo(campo) === abaAlvo)
    .reduce((total, [, mensagens]) => total + mensagens.length, 0);

  if (usuario && usuario.perfil !== "Administrador" && usuario.perfil !== "Gestor")
    return <Aviso tipo="erro" titulo="Acesso somente para consulta">O cadastro e a edição de clientes não estão disponíveis para este perfil.</Aviso>;

  return (
    <form onSubmit={(ev) => { ev.preventDefault(); setCriarOrcamento(false); salvar.mutate(); }} noValidate className="mx-auto w-full max-w-4xl space-y-5">
      <CabecalhoPagina titulo={edicao ? "Editar cliente" : "Novo cliente"} voltar={<Voltar href={cliente ? `/clientes/${cliente.id}` : "/clientes"}>Clientes</Voltar>} />
      {erro && qtdErros > 0 && !(verificacao?.clienteExistente) && <Aviso tipo="erro"
        titulo={abaPrimeiroErro && mensagemPrimeiroErro ? `${rotuloAba[abaPrimeiroErro]}: ${mensagemPrimeiroErro}` : "Corrija os campos destacados para salvar o cliente."}>
        {qtdErros} {qtdErros === 1 ? "campo precisa" : "campos precisam"} de atenção.
      </Aviso>}
      {erro && qtdErros === 0 && <Aviso tipo="erro">{erro.message}</Aviso>}

      {erroVerificacao && <Aviso tipo="alerta">Não foi possível consultar o documento agora. Ele será validado ao salvar o cliente.</Aviso>}
      <div className="rounded-lg border border-borda bg-white p-1.5" role="tablist" aria-label="Seções do cadastro">
        {([
          ["identificacao", "Identificação"],
          ["contato", "Contato"],
          ["endereco", "Endereço"],
          ...(!edicao ? [["observacoes", "Observações"]] : []),
        ] as [AbaFormulario, string][]).map(([id, rotulo]) => {
          const errosDaAba = contarErrosNaAba(id);
          return (
          <button key={id} type="button" role="tab" aria-selected={aba === id} tabIndex={aba === id ? 0 : -1}
            onKeyDown={evento => {
              const botoes = Array.from(evento.currentTarget.parentElement!.querySelectorAll<HTMLButtonElement>('[role="tab"]'));
              const indice = botoes.indexOf(evento.currentTarget);
              const alvo = evento.key === "ArrowRight" ? (indice + 1) % botoes.length : evento.key === "ArrowLeft" ? (indice - 1 + botoes.length) % botoes.length : evento.key === "Home" ? 0 : evento.key === "End" ? botoes.length - 1 : -1;
              if (alvo >= 0) { evento.preventDefault(); botoes[alvo].click(); botoes[alvo].focus(); }
            }}
            onClick={() => setAba(id)}
            className={cn("rounded-md px-4 py-2.5 text-sm font-medium transition-colors", aba === id ? "bg-primaria text-white" : "text-texto-suave hover:bg-slate-50")}>
            {rotulo}{errosDaAba > 0 && <span aria-label={`${errosDaAba} erros na aba ${rotulo}`} title={`${errosDaAba} erros`}
              className="inline-flex h-5 min-w-5 items-center justify-center rounded-full bg-red-600 px-1 text-[11px] font-semibold text-white">{errosDaAba}</span>}
            {!!preenchidosPorAba[id] && <span aria-label={`${preenchidosPorAba[id]} preenchidos pela consulta de CNPJ`} title="Preenchidos pela consulta de CNPJ"
              className="ml-1.5 inline-flex h-5 min-w-5 items-center justify-center rounded-full border border-emerald-300 bg-emerald-50 px-1 text-[11px] font-semibold text-emerald-800">+{preenchidosPorAba[id]}</span>}
          </button>
        );})}
      </div>

      <div ref={regiaoAnuncio} tabIndex={-1} role="status" aria-live="polite" data-testid="status-consulta-cnpj"
        className={cn("text-[13px] text-texto-suave outline-none", !mensagemCnpj && "sr-only")}>{mensagemCnpj}</div>
      {painelVisivel && consultaCnpj.data && <PainelConsultaCnpj key={alvoCnpj} consulta={consultaCnpj.data} formulario={visaoPlana(f, contatos, enderecos)}
        pedidoFoco={pedidoFocoPainel.cnpj === alvoCnpj ? pedidoFocoPainel.n : 0} aoAplicar={aplicarDadosCnpj} aoDescartar={() => { setCnpjDispensado(alvoCnpj); setAnuncio(""); }} />}

      {aba === "identificacao" && <Cartao titulo="Identificação">
        {!edicao && (
          <div className="mb-5 grid max-w-md grid-cols-2 gap-2" role="radiogroup" aria-label="Tipo de pessoa">
            {(["PessoaJuridica", "PessoaFisica"] as TipoPessoa[]).map((t) => (
              <button key={t} type="button" role="radio" aria-checked={f.tipoPessoa === t}
                onClick={() => { set("tipoPessoa", t); set("documento", mascaraDocumento(f.documento, t)); setVerificacao(null); verificacaoFeita.current = null; setPreenchidosPorAba({}); setAnuncio(""); }}
                className={cn("flex items-center gap-2.5 rounded-lg border px-4 py-3 text-left text-sm transition-colors",
                  f.tipoPessoa === t ? "border-primaria bg-primaria-clara text-primaria" : "border-borda hover:bg-slate-50")}>
                {t === "PessoaJuridica" ? <Building2 className="h-4 w-4" /> : <User className="h-4 w-4" />}
                <span className="font-medium">{t === "PessoaJuridica" ? "Pessoa jurídica" : "Pessoa física"}</span>
              </button>))}
          </div>)}
        <div className="grid gap-4 md:grid-cols-2">
          <Campo rotulo={pj ? "CNPJ" : "CPF"} obrigatorio htmlFor="documento" erro={erroDoc}
            ajuda={verificando ? <span className="inline-flex items-center gap-1"><Loader2 className="h-3 w-3 animate-spin" />Verificando...</span>
              : verificacao?.valido && verificacao.disponivel ? <span className="inline-flex items-center gap-1 text-emerald-700"><CheckCircle2 className="h-3.5 w-3.5" />{verificacao.mensagem}</span> : "A validação é feita ao sair do campo."}>
            <Entrada id="documento" className="numero" inputMode="numeric" placeholder={pj ? "00.000.000/0000-00" : "000.000.000-00"} value={f.documento}
              invalido={!!erroDoc || (verificacao ? !verificacao.disponivel : false)}
              onChange={(ev) => { set("documento", mascaraDocumento(ev.target.value, f.tipoPessoa ?? "PessoaJuridica")); setVerificacao(null); verificacaoFeita.current = null; setPreenchidosPorAba({}); setAnuncio(""); }}
              onBlur={aoSairDoDocumento} />
            {verificacao?.clienteExistente && <CartaoDuplicado existente={verificacao.clienteExistente} />}
          </Campo>
          {pj ? (
            <div className="md:pt-6">
              <Botao variante="secundaria" icone={<Search className="h-4 w-4" aria-hidden />} carregando={buscandoCnpj}
                disabled={!cnpjOk || !!verificacao?.clienteExistente} onClick={() => void consultarCnpj("botao")}>Buscar dados do CNPJ</Botao>
              <p className="mt-1 text-xs text-texto-fraco">{!cnpjOk ? "Digite um CNPJ válido para buscar os dados públicos." : "Você confere os dados antes de aplicar."}</p>
            </div>
          ) : <div className="hidden md:block" />}
          <Campo rotulo={pj ? "Razão social" : "Nome completo"} obrigatorio htmlFor="nome" erro={e("nomeRazaoSocial")}>
            <Entrada id="nome" value={f.nomeRazaoSocial} onChange={(ev) => set("nomeRazaoSocial", ev.target.value)} invalido={!!e("nomeRazaoSocial")} maxLength={150} />
          </Campo>
          {pj && <Campo rotulo="Nome fantasia" htmlFor="fantasia" erro={e("nomeFantasia")} ajuda="Nome usado nas listas e no dia a dia.">
            <Entrada id="fantasia" value={f.nomeFantasia} onChange={(ev) => set("nomeFantasia", ev.target.value)} maxLength={100} />
          </Campo>}
          {pj && <Campo rotulo="Inscrição estadual" htmlFor="inscricaoEstadual" erro={e("inscricaoEstadual")} ajuda="Deixe em branco se isento.">
            <Entrada id="inscricaoEstadual" value={f.inscricaoEstadual} onChange={(ev) => set("inscricaoEstadual", ev.target.value)} maxLength={20} placeholder="Inscrição estadual" />
          </Campo>}
        </div>
      </Cartao>}

      {aba === "contato" && <Cartao titulo="Contatos">
        <ListaContatos contatos={contatos} pj={pj} erro={e}
          aoAlterar={alterarContato}
          aoAdicionar={() => { setContatos((l) => [...l, contatoVazio(false)]); limparErrosDaLista("contatos"); }}
          aoRemover={(chave) => { setContatos((l) => removerItem(l, chave, contatoVazio)); limparErrosDaLista("contatos"); }}
          aoMarcarPrincipal={(chave) => { setContatos((l) => marcarPrincipal(l, chave)); limparErros((k) => k === "contatos"); }} />
      </Cartao>}

      {aba === "endereco" && <Cartao titulo="Endereços">
        <ListaEnderecos enderecos={enderecos} erro={e} cep={situacaoCep}
          aoAlterar={alterarEndereco} aoDigitarCep={digitarCep}
          aoAdicionar={() => { setEnderecos((l) => [...l, enderecoVazio(false)]); limparErrosDaLista("enderecos"); }}
          aoRemover={(chave) => { setEnderecos((l) => removerItem(l, chave, enderecoVazio)); limparErrosDaLista("enderecos"); }}
          aoMarcarPrincipal={(chave) => { setEnderecos((l) => marcarPrincipal(l, chave)); limparErros((k) => k === "enderecos"); }} />
      </Cartao>}

      {!edicao && aba === "observacoes" && <Cartao titulo="Observações internas">
        <Campo erro={e("observacaoInicial")} ajuda="Visível apenas para a equipe. Novas observações podem ser adicionadas depois no cadastro.">
          <AreaTexto value={f.observacaoInicial} onChange={(ev) => set("observacaoInicial", ev.target.value)} maxLength={2000} placeholder="Preferências de contato, forma de pagamento habitual, cuidados com a arte..." />
        </Campo>
      </Cartao>}

      <div className="sticky bottom-0 -mx-4 flex flex-wrap justify-end gap-2 border-t border-borda bg-fundo/95 px-4 py-3 backdrop-blur sm:mx-0 sm:rounded-lg sm:border">
        <Botao variante="secundaria" onClick={() => router.back()}>Cancelar</Botao>
        {!edicao && <Botao variante="secundaria" carregando={salvar.isPending && criarOrcamento} disabled={salvar.isPending}
          onClick={() => { setCriarOrcamento(true); salvar.mutate(); }}>Salvar e criar orçamento</Botao>}
        <Botao type="submit" carregando={salvar.isPending && !criarOrcamento} disabled={salvar.isPending}>{edicao ? "Salvar alterações" : "Salvar cliente"}</Botao>
      </div>
    </form>
  );
}

"use client";
import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useRouter, useSearchParams } from "next/navigation";
import { Pencil, Plus } from "lucide-react";
import { Abas, AcoesLinha, idAba, idPainel, Aviso, Botao, CabecalhoPagina, Campo, Carregando, Cartao, Entrada, ErroCarregamento, Modal, Selecao } from "@/components/ui";
import { abaConfiguracoesDaUrl, abasConfiguracoes, urlDaAbaConfiguracoes, type AbaConfiguracoes } from "./abas";
import { DadosEmpresaFormulario } from "./DadosEmpresa";
import { ModelosProposta } from "./ModelosProposta";
import { useUsuarioAtual } from "@/hooks";
import { configuracoesService } from "@/services";
import { erroDaApi } from "@/lib/api";
import type { OpcaoCatalogo, OpcaoCatalogoRequisicao, TipoOpcaoCatalogo } from "@/types/api";

const tipos: Record<TipoOpcaoCatalogo, string> = { CategoriaProduto: "Categorias de produtos", TipoPersonalizacao: "Tipos de personalização", CondicaoPagamento: "Condições de pagamento", MotivoDecisao: "Motivos de decisão", CorPeca: "Cores da peça", CorArte: "Cores da arte", LocalAplicacao: "Locais de aplicação", CategoriaMateriaPrima: "Categorias de matéria-prima" };

/** Mesmo limite do backend: categorias e cor da peça guardam até 50 caracteres; os demais, 100. */
const limiteNome = (tipo: TipoOpcaoCatalogo) => ["CategoriaProduto", "CategoriaMateriaPrima", "CorPeca"].includes(tipo) ? 50 : 100;

function FormularioOpcao({ opcao, tipo, aoSalvar }: { opcao?: OpcaoCatalogo; tipo: TipoOpcaoCatalogo; aoSalvar: () => Promise<void> }) {
  const [nome, setNome] = useState(opcao?.nome ?? "");
  const [ordem, setOrdem] = useState(opcao?.ordem ?? 0);
  const [ativo, setAtivo] = useState(opcao?.ativo ?? true);
  const salvar = useMutation({ mutationFn: () => {
    const dados: OpcaoCatalogoRequisicao = { nome, ordem, ativo, tipo, versao: opcao?.versao };
    return opcao ? configuracoesService.atualizarOpcao(opcao.id, dados) : configuracoesService.criarOpcao(dados);
  }, onSuccess: aoSalvar });
  const erro = salvar.isError ? erroDaApi(salvar.error) : null;
  return <form className="space-y-4" onSubmit={ev => { ev.preventDefault(); salvar.mutate(); }}>
    {erro && <Aviso tipo="erro">{erro.message}</Aviso>}
    <Campo rotulo="Nome da opção" htmlFor="opcao-nome" erro={erro?.errors.nome?.[0]}><Entrada id="opcao-nome" value={nome} maxLength={limiteNome(tipo)} onChange={ev => setNome(ev.target.value)} /></Campo>
    <Campo rotulo="Ordem de exibição" htmlFor="opcao-ordem" erro={erro?.errors.ordem?.[0]}><Entrada id="opcao-ordem" type="number" min={0} max={9999} step={1} value={ordem} onChange={ev => setOrdem(Number(ev.target.value))} /></Campo>
    <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={ativo} onChange={ev => setAtivo(ev.target.checked)} />Opção ativa</label>
    <p className="text-sm text-texto-fraco">Desativar retira a opção das novas seleções. Os valores já registrados em produtos, orçamentos e pedidos são preservados.</p>
    <div className="flex justify-end"><Botao type="submit" carregando={salvar.isPending}>Salvar opção</Botao></div>
  </form>;
}

/** Configurações em abas (`?aba=`): Opções, Modelos de mensagem e Dados da empresa. Só o Administrador acessa. */
export function Configuracoes() {
  const qc = useQueryClient();
  const router = useRouter();
  const params = useSearchParams();
  const aba = abaConfiguracoesDaUrl(params.get("aba"));
  const mudarAba = (nova: AbaConfiguracoes) => router.replace(urlDaAbaConfiguracoes(nova), { scroll: false });
  const { data: usuario, isPending } = useUsuarioAtual();
  const admin = usuario?.perfil === "Administrador";
  const q = useQuery({ queryKey: ["configuracoes", "opcoes"], queryFn: configuracoesService.opcoes, enabled: admin && aba === "opcoes" });
  // `?grupo=` abre direto um grupo (ex.: "Gerenciar categorias" no Estoque).
  const grupoUrl = params.get("grupo");
  const [tipo, setTipo] = useState<TipoOpcaoCatalogo>(grupoUrl && grupoUrl in tipos ? grupoUrl as TipoOpcaoCatalogo : "CategoriaProduto");
  const [edicao, setEdicao] = useState<OpcaoCatalogo | "nova" | null>(null);
  if (isPending) return <Carregando />;
  if (!admin) return <Aviso tipo="erro" titulo="Acesso restrito">Somente o Administrador pode acessar as configurações.</Aviso>;
  return <>
    <CabecalhoPagina titulo="Configurações" subtitulo="Gerencie as opções do catálogo e do fluxo comercial, as mensagens de proposta e os dados da empresa."
      acoes={aba === "opcoes" && <Botao icone={<Plus className="h-4 w-4" />} onClick={() => setEdicao("nova")}>Nova opção</Botao>} />
    <Abas<AbaConfiguracoes> idBase="configuracoes" ativa={aba} aoMudar={mudarAba} abas={abasConfiguracoes} />
    <div role="tabpanel" id={idPainel("configuracoes")} aria-labelledby={idAba("configuracoes", aba)} className="mt-5">
    {aba === "opcoes" && <Cartao titulo="Opções gerenciáveis">
      <Campo rotulo="Grupo de opções" htmlFor="grupo-opcoes"><Selecao id="grupo-opcoes" value={tipo} onChange={ev => setTipo(ev.target.value as TipoOpcaoCatalogo)}>{Object.entries(tipos).map(([id, rotulo]) => <option key={id} value={id}>{rotulo}</option>)}</Selecao></Campo>
      {q.isError ? <ErroCarregamento mensagem={erroDaApi(q.error).message} aoTentar={() => q.refetch()} /> : q.isPending ? <Carregando /> : <div className="mt-5 divide-y divide-borda">
        {!q.data.some(x => x.tipo === tipo) && <p className="text-sm text-texto-fraco">Nenhuma opção cadastrada neste grupo.</p>}
        {q.data.filter(x => x.tipo === tipo).map(x => <div key={x.id} className="group flex items-center justify-between gap-3 py-3"><div className="min-w-0"><p className="break-words font-medium">{x.nome}</p><p className="text-xs text-texto-fraco">Ordem {x.ordem} · {x.ativo ? "Ativa" : "Inativa"}</p></div><AcoesLinha acoes={[{ rotulo: `Editar ${x.nome}`, icone: <Pencil className="h-4 w-4" />, aoAcionar: () => setEdicao(x) }]} /></div>)}
      </div>}
    </Cartao>}
    {aba === "modelos" && <ModelosProposta />}
    {aba === "empresa" && <DadosEmpresaFormulario />}
    </div>
    <Modal aberto={!!edicao} aoFechar={() => setEdicao(null)} titulo={edicao === "nova" ? "Nova opção" : "Editar opção"} descricao={tipos[tipo]}>
      {edicao && <FormularioOpcao key={edicao === "nova" ? `nova-${tipo}` : `${edicao.id}-${edicao.versao}`} opcao={edicao === "nova" ? undefined : edicao} tipo={tipo} aoSalvar={async () => { await Promise.all([qc.invalidateQueries({ queryKey: ["configuracoes"] }), qc.invalidateQueries({ queryKey: ["catalogo"] }), qc.invalidateQueries({ queryKey: ["motivos-decisao"] })]); setEdicao(null); }} />}
    </Modal>
  </>;
}

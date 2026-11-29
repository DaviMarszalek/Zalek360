"use client";
import { useMemo, useState } from "react";
import Link from "next/link";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { useRouter, useSearchParams } from "next/navigation";
import { AlertTriangle, ClipboardList, History, PackageCheck, Plus, Search, Truck } from "lucide-react";
import { Abas, AcoesLinha, idAba, idPainel, Botao, CabecalhoPagina, Campo, Cartao, Entrada, ErroCarregamento, EstadoVazio, Modal, Selecao } from "@/components/ui";
import { catalogoService, estoqueService } from "@/services";
import { useUsuarioAtual } from "@/hooks";
import { opcoesDoSelect, valorDoSelect } from "@/features/orcamentos/SelecaoOpcao";
import { useToast } from "@/components/ui/toast";
import { erroCampo, erroDaApi } from "@/lib/api";
import { comReferencia, maiusculas, numeroDocumento } from "@/utils/formatos";
import type { CompraMateriaPrima, ErroApi, MateriaPrima, SituacaoCompraMateriaPrima } from "@/types/api";
import { AbaCompras } from "./AbaCompras";
import { AbaFichas } from "./AbaFichas";
import { AbaMovimentacoes } from "./AbaMovimentacoes";
import { abaEstoqueDaUrl, abasEstoque, urlDaAbaEstoque, type AbaEstoque } from "./abas";
import { dataHoje, numero } from "./apoio";
import { PendenciasMateriais } from "./PendenciasMateriais";
import { TabelaMaterias } from "./TabelaMaterias";

type MaterialForm = { nome: string; referencia: string; quantidadeDisponivel: number; estoqueMinimo: number; categoria: string; categoriaOpcaoId: string };
const materialVazio: MaterialForm = { nome: "", referencia: "", quantidadeDisponivel: 0, estoqueMinimo: 0, categoria: "", categoriaOpcaoId: "" };
type CompraForm = { materiaPrimaId: string; quantidade: number; fornecedor: string; dataPrevista: string };

/**
 * Estoque em abas (`?aba=`). Só a lista de matérias-primas é carregada em todas as abas: ela alimenta a contagem
 * de "Repor estoque", o formulário de compra e o filtro de movimentações. As demais consultas montam com a aba.
 */
export function Estoque() {
  const router = useRouter();
  const params = useSearchParams();
  const aba = abaEstoqueDaUrl(params.get("aba"), params.get("filtro"));
  const mudarAba = (nova: AbaEstoque) => router.replace(urlDaAbaEstoque(nova), { scroll: false });
  const [filtroMaterias, setFiltroMaterias] = useState<"todos" | "abaixo">(params.get("filtro") === "abaixo" ? "abaixo" : "todos");
  const [filtroCategoria, setFiltroCategoria] = useState("");
  const { data: usuario } = useUsuarioAtual();
  // Item 9: categorias de matéria-prima (lista gerenciável; o Administrador cadastra em Configurações).
  const listas = useQuery({ queryKey: ["catalogo", "opcoes-ativas"], queryFn: catalogoService.opcoesAtivas });
  const categoriasAtivas = (listas.data ?? []).filter((o) => o.tipo === "CategoriaMateriaPrima");
  const qc = useQueryClient();
  const toast = useToast();
  const [busca, setBusca] = useState("");
  const [mostrarInativos, setMostrarInativos] = useState(false);
  const [modal, setModal] = useState<"material" | "compra" | null>(null);
  const [materialAtual, setMaterialAtual] = useState<MateriaPrima | null>(null);
  const [historicoMaterial, setHistoricoMaterial] = useState<MateriaPrima | null>(null);
  const [compraCancelar, setCompraCancelar] = useState<CompraMateriaPrima | null>(null);
  const [materialForm, setMaterialForm] = useState<MaterialForm>(materialVazio);
  const [compraForm, setCompraForm] = useState<CompraForm>({ materiaPrimaId: "", quantidade: 1, fornecedor: "", dataPrevista: dataHoje() });
  const [erro, setErro] = useState<ErroApi | null>(null);
  const materias = useQuery({ queryKey: ["estoque", "materias"], queryFn: estoqueService.materias });
  const movimentos = useQuery({ queryKey: ["estoque", "movimentos", historicoMaterial?.id], queryFn: () => estoqueService.movimentos(historicoMaterial!.id), enabled: !!historicoMaterial });
  const atualizar = async () => { await Promise.all([qc.invalidateQueries({ queryKey: ["estoque"] }), qc.invalidateQueries({ queryKey: ["dashboard"] })]); };
  // Referência em branco: na criação a API gera (MP-0001); na edição mantém a atual.
  // Categoria: com opção, a API grava o nome da opção; sem opção, o texto atual (vazio limpa a categoria).
  const dadosMaterial = () => ({ ...materialForm, referencia: materialForm.referencia.trim() || null, categoria: materialForm.categoria, categoriaOpcaoId: materialForm.categoriaOpcaoId || null });
  const salvarMaterial = useMutation({ mutationFn: () => materialAtual ? estoqueService.atualizarMateria(materialAtual.id, dadosMaterial()) : estoqueService.criarMateria(dadosMaterial()), onSuccess: async () => { await atualizar(); setModal(null); setErro(null); } });
  const salvarCompra = useMutation({ mutationFn: () => estoqueService.criarCompra(compraForm), onSuccess: async () => { await atualizar(); setModal(null); setErro(null); } });
  const mudarCompra = useMutation({ mutationFn: ({ id, situacao }: { id: string; situacao: SituacaoCompraMateriaPrima }) => estoqueService.atualizarSituacaoCompra(id, situacao), onSuccess: async (_, variaveis) => {
    await atualizar();
    if (variaveis.situacao === "Cancelada") setCompraCancelar(null);
  }, onError: (e) => toast("erro", erroDaApi(e).message) });
  const mudarAtivo = useMutation({ mutationFn: ({ id, ativo }: { id: string; ativo: boolean }) => estoqueService.definirMateriaAtiva(id, ativo), onSuccess: atualizar, onError: (e) => toast("erro", erroDaApi(e).message) });
  const ativos = useMemo(() => materias.data?.filter((m) => m.ativo) ?? [], [materias.data]);
  const baixos = ativos.filter((m) => m.abaixoDoMinimo);
  const repor = ativos.filter((m) => m.quantidadeSugerida > 0);
  const termo = busca.toLocaleLowerCase("pt-BR");
  const correspondeBusca = (m: MateriaPrima) => `${m.referencia ?? ""} ${m.nome} ${m.unidade}`.toLocaleLowerCase("pt-BR").includes(termo);
  const categoriasUsadas = [...new Set((materias.data ?? []).map((m) => m.categoria).filter((c): c is string => !!c))].sort((a, b) => a.localeCompare(b, "pt-BR"));
  const correspondeCategoria = (m: MateriaPrima) => !filtroCategoria || (filtroCategoria === "-" ? !m.categoria : m.categoria === filtroCategoria);
  const itensMaterias = (materias.data ?? []).filter((m) => (mostrarInativos || m.ativo) && (filtroMaterias === "todos" || m.ativo && m.abaixoDoMinimo) && correspondeCategoria(m) && correspondeBusca(m));
  const itensRepor = repor.filter(correspondeBusca);

  function abrirMaterial(m?: MateriaPrima) { setMaterialAtual(m ?? null); setMaterialForm(m ? { nome: m.nome, referencia: m.referencia ?? "", categoria: m.categoria ?? "", categoriaOpcaoId: m.categoriaOpcaoId ?? "", quantidadeDisponivel: m.quantidadeDisponivel, estoqueMinimo: m.estoqueMinimo } : { ...materialVazio }); setErro(null); setModal("material"); }
  function abrirCompra(m?: MateriaPrima) { setCompraForm({ materiaPrimaId: m?.id ?? ativos[0]?.id ?? "", quantidade: Math.max(1, m?.faltaComprar ?? 1), fornecedor: "", dataPrevista: dataHoje() }); setErro(null); setModal("compra"); }
  async function submeter(e: React.FormEvent) { e.preventDefault(); setErro(null); try {
    if (modal === "material") await salvarMaterial.mutateAsync();
    else if (modal === "compra") await salvarCompra.mutateAsync();
  } catch (err) { setErro(erroDaApi(err)); } }
  const carregando = salvarMaterial.isPending || salvarCompra.isPending;
  const acoesTabela = {
    aoVerHistorico: setHistoricoMaterial, aoEditar: abrirMaterial, aoPlanejarCompra: abrirCompra,
    aoDefinirAtivo: (m: MateriaPrima, ativo: boolean) => mudarAtivo.mutate({ id: m.id, ativo }), alterandoAtivo: mudarAtivo.isPending,
  };
  const buscaMaterias = <div className="relative min-w-[230px] flex-1"><Search className="pointer-events-none absolute left-3 top-2.5 h-4 w-4 text-texto-fraco" /><Entrada className="pl-9" placeholder="Buscar matéria-prima" value={busca} onChange={(e) => setBusca(e.target.value)} aria-label="Buscar matérias-primas" /></div>;
  const estadoMaterias = materias.isError ? <div className="p-4"><ErroCarregamento mensagem={erroDaApi(materias.error).message} aoTentar={() => materias.refetch()} /></div>
    : materias.isLoading ? <div role="status" className="p-8 text-center text-sm text-texto-fraco">Carregando estoque…</div> : null;

  return <>
    <CabecalhoPagina titulo="Estoque de matéria-prima" subtitulo="Acompanhe o saldo, os níveis mínimos e as compras que estão a caminho."
      acoes={<><Botao variante="secundaria" icone={<Truck className="h-4 w-4" />} onClick={() => abrirCompra()}>Planejar compra</Botao><Botao icone={<Plus className="h-4 w-4" />} onClick={() => abrirMaterial()}>Nova matéria-prima</Botao></>} />

    <Abas<AbaEstoque> idBase="estoque" ativa={aba} aoMudar={mudarAba} abas={abasEstoque.map((a) => a.id === "repor" ? { ...a, contagem: materias.data ? repor.length : undefined } : a)} />
    <div role="tabpanel" id={idPainel("estoque")} aria-labelledby={idAba("estoque", aba)} className="mt-5">
      {aba === "materias-primas" && <Cartao titulo="Matérias-primas" semPadding>
        <div className="flex flex-wrap items-center gap-3 border-b border-borda p-4">
          {buscaMaterias}
          <Selecao aria-label="Filtrar estoque" className="w-auto max-w-full" value={filtroMaterias} onChange={(e) => setFiltroMaterias(e.target.value as "todos" | "abaixo")}><option value="todos">Todas as matérias-primas</option><option value="abaixo">Abaixo do mínimo</option></Selecao>
          {categoriasUsadas.length > 0 && <Selecao aria-label="Filtrar por categoria" className="w-auto max-w-full" value={filtroCategoria} onChange={(e) => setFiltroCategoria(e.target.value)}><option value="">Todas as categorias</option>{categoriasUsadas.map((c) => <option key={c} value={c}>{c}</option>)}<option value="-">Sem categoria</option></Selecao>}
          <label className="flex items-center gap-2 text-sm text-texto-suave"><input type="checkbox" checked={mostrarInativos} onChange={(e) => setMostrarInativos(e.target.checked)} />Mostrar inativas</label>
          {materias.data && <p className="flex flex-wrap items-center gap-x-3 gap-y-1 text-xs text-texto-fraco">
            <span><span className="numero font-medium text-texto">{ativos.length}</span> {ativos.length === 1 ? "ativa" : "ativas"}</span>
            <span className={baixos.length ? "inline-flex items-center gap-1 text-amber-700" : ""}>{baixos.length > 0 && <AlertTriangle className="h-3.5 w-3.5" aria-hidden />}<span className="numero font-medium">{baixos.length}</span> abaixo do mínimo</span>
          </p>}
        </div>
        {estadoMaterias ?? (itensMaterias.length === 0
          ? <EstadoVazio icone={<ClipboardList className="h-5 w-5" />} titulo={filtroMaterias !== "todos" ? "Nenhuma matéria-prima neste filtro" : busca ? "Nenhum item encontrado" : "Nenhuma matéria-prima cadastrada"} descricao="Cadastre os materiais utilizados nas encomendas para acompanhar o que há disponível e o que precisa ser reposto." acao={<Botao icone={<Plus className="h-4 w-4" />} onClick={() => abrirMaterial()}>Cadastrar matéria-prima</Botao>} />
          : <TabelaMaterias itens={itensMaterias} {...acoesTabela} />)}
      </Cartao>}

      {aba === "repor" && <>
        <PendenciasMateriais />
        <Cartao titulo="Repor estoque" semPadding>
          <div className="flex flex-wrap items-center gap-3 border-b border-borda p-4">{buscaMaterias}</div>
          <p className="border-b border-borda px-4 py-3 text-xs text-texto-suave">Sugestão: mínimo − saldo livre + pendências, limitada a zero. “Falta comprar” desconta as compras previstas a receber. Pedidos sem ficha técnica precisam de definição dos materiais na lista de pendências.</p>
          {estadoMaterias ?? (itensRepor.length === 0
            ? <EstadoVazio icone={<PackageCheck className="h-5 w-5" />} titulo={busca ? "Nenhum item encontrado" : "Nenhuma matéria-prima para repor"} descricao="As matérias-primas aparecem aqui quando o saldo livre não cobre o mínimo e as pendências dos pedidos." />
            : <TabelaMaterias itens={itensRepor} reposicao {...acoesTabela} />)}
        </Cartao>
      </>}

      {aba === "produtos" && <AbaFichas />}
      {aba === "compras" && <AbaCompras aoPlanejar={() => abrirCompra()} mudando={mudarCompra.isPending}
        aoMudarSituacao={(c, situacao) => mudarCompra.mutate({ id: c.id, situacao })} aoCancelar={setCompraCancelar} />}
      {aba === "movimentacoes" && <AbaMovimentacoes materias={materias.data ?? []} />}
    </div>

    <Modal aberto={modal === "material" || modal === "compra"} aoFechar={() => { if (!carregando) setModal(null); }} titulo={modal === "compra" ? "Planejar compra de matéria-prima" : materialAtual ? "Editar matéria-prima" : "Nova matéria-prima"}
      descricao={modal === "compra" ? "Registre uma compra prevista ou já solicitada ao fornecedor." : "Cadastre o material, a unidade de controle e o nível mínimo desejado."}
      rodape={<><Botao variante="secundaria" disabled={carregando} onClick={() => setModal(null)}>Cancelar</Botao><Botao type="submit" form="form-estoque" carregando={carregando}>{modal === "compra" ? "Salvar compra" : "Salvar matéria-prima"}</Botao></>}>
      <form id="form-estoque" onSubmit={submeter} className="space-y-4">
        {erro && <p role="alert" className="rounded-md bg-red-50 p-3 text-sm text-red-700">{erro.message}</p>}
        {modal === "material" ? <>
          <div className="grid gap-4 sm:grid-cols-3">
            <Campo rotulo="Nome do material" obrigatorio erro={erroCampo(erro, "nome")} className="sm:col-span-2"><Entrada maxLength={120} required disabled={carregando} value={materialForm.nome} onChange={(e) => setMaterialForm({ ...materialForm, nome: e.target.value })} placeholder="Ex.: Camiseta branca, tinta azul-marinho" /></Campo>
            <Campo rotulo="Referência" erro={erroCampo(erro, "referencia")} ajuda={materialAtual ? "Em branco, mantém a atual." : "Opcional. Em branco, o sistema gera."}>
              <Entrada maxLength={20} disabled={carregando} autoCapitalize="characters" autoComplete="off" spellCheck={false} invalido={!!erroCampo(erro, "referencia")}
                placeholder={materialAtual?.referencia ?? "Gerada automaticamente"} value={materialForm.referencia} onChange={(e) => setMaterialForm({ ...materialForm, referencia: maiusculas(e.target.value) })} />
            </Campo>
          </div>
          <Campo rotulo="Categoria" htmlFor="materia-categoria" erro={erroCampo(erro, "categoriaOpcaoId") ?? erroCampo(erro, "categoria")}
            ajuda={usuario?.perfil === "Administrador" ? <Link href="/configuracoes?grupo=CategoriaMateriaPrima" className="text-primaria hover:underline">Gerenciar categorias</Link> : "As categorias são cadastradas pelo Administrador em Configurações."}>
            <Selecao id="materia-categoria" disabled={carregando} value={valorDoSelect({ opcaoId: materialForm.categoriaOpcaoId, texto: materialForm.categoria })}
              onChange={(e) => { const escolhida = categoriasAtivas.find((o) => o.id === e.target.value); if (!e.target.value) setMaterialForm({ ...materialForm, categoria: "", categoriaOpcaoId: "" }); else if (escolhida) setMaterialForm({ ...materialForm, categoria: escolhida.nome, categoriaOpcaoId: escolhida.id }); }}>
              <option value="">Sem categoria</option>
              {opcoesDoSelect(categoriasAtivas, { opcaoId: materialForm.categoriaOpcaoId, texto: materialForm.categoria }, !!listas.data).map((o) => <option key={o.valor} value={o.valor}>{o.rotulo}</option>)}
            </Selecao>
          </Campo>
          <div className="grid gap-4 sm:grid-cols-3">
            <Campo rotulo="Unidade"><p className="flex h-9 items-center rounded-md border border-borda bg-slate-50 px-3 text-sm text-texto">un</p></Campo>
            <Campo rotulo="Saldo físico"><Entrada type="number" min="0" step="1" disabled={carregando} value={materialForm.quantidadeDisponivel} onChange={(e) => setMaterialForm({ ...materialForm, quantidadeDisponivel: Number(e.target.value) })} /></Campo>
            <Campo rotulo="Estoque mínimo"><Entrada type="number" min="0" step="1" disabled={carregando} value={materialForm.estoqueMinimo} onChange={(e) => setMaterialForm({ ...materialForm, estoqueMinimo: Number(e.target.value) })} /></Campo>
          </div>
          <p className="text-xs text-texto-fraco">O saldo físico pode ser ajustado após conferência do estoque, respeitando as reservas existentes.</p>
        </> : <>
          <Campo rotulo="Matéria-prima" obrigatorio><Selecao required disabled={carregando} value={compraForm.materiaPrimaId} onChange={(e) => setCompraForm({ ...compraForm, materiaPrimaId: e.target.value })}><option value="">Selecione um material</option>{ativos.map((m) => <option key={m.id} value={m.id}>{comReferencia(m.referencia, m.nome)} ({m.unidade})</option>)}</Selecao></Campo>
          <div className="grid gap-4 sm:grid-cols-2"><Campo rotulo="Quantidade" obrigatorio><Entrada type="number" min="1" step="1" required disabled={carregando} value={compraForm.quantidade} onChange={(e) => setCompraForm({ ...compraForm, quantidade: Number(e.target.value) })} /></Campo><Campo rotulo="Data prevista" obrigatorio><Entrada type="date" required disabled={carregando} value={compraForm.dataPrevista} onChange={(e) => setCompraForm({ ...compraForm, dataPrevista: e.target.value })} /></Campo></div>
          <Campo rotulo="Fornecedor"><Entrada maxLength={120} disabled={carregando} value={compraForm.fornecedor} onChange={(e) => setCompraForm({ ...compraForm, fornecedor: e.target.value })} placeholder="Opcional" /></Campo>
          <p className="text-xs text-texto-fraco">Após salvar, a compra aparece como planejada. Atualize para “Pedido realizado” ou “Recebida” na aba Compras e entradas.</p>
        </>}
      </form>
    </Modal>
    <Modal aberto={!!historicoMaterial} aoFechar={() => setHistoricoMaterial(null)} titulo={`Movimentações · ${historicoMaterial?.nome ?? ""}`} descricao="Entradas, saídas para pedidos e ajustes manuais de saldo." largura="max-w-2xl">
      {movimentos.isError ? <ErroCarregamento mensagem={erroDaApi(movimentos.error).message} aoTentar={() => movimentos.refetch()} />
        : movimentos.isLoading ? <p role="status" className="text-sm text-texto-fraco">Carregando histórico…</p>
          : movimentos.data?.length ? <div className="overflow-x-auto"><table className="tabela w-full min-w-[600px] text-sm"><thead><tr><th>Data</th><th>Movimento</th><th>Quantidade</th><th>Origem</th><th className="w-16 text-right">Ações</th></tr></thead><tbody>{movimentos.data.map((x) => <tr key={x.id} className="group"><td className="numero text-texto-suave">{new Date(x.criadoEm).toLocaleString("pt-BR")}</td><td>{x.tipoDescricao}{x.observacao && <p className="text-xs text-texto-fraco">{x.observacao}</p>}</td><td className={`numero font-medium ${x.variacao < 0 ? "text-red-700" : "text-emerald-700"}`}>{x.variacao > 0 ? "+" : ""}{numero(x.variacao)} {historicoMaterial?.unidade}</td><td>{x.pedidoId ? <Link href={`/pedidos/${x.pedidoId}`} className="text-primaria hover:underline">Pedido #{x.pedidoNumero}</Link> : "—"}</td><td><AcoesLinha acoes={x.pedidoId ? [{
            rotulo: `Ver pedido ${x.pedidoNumero ? numeroDocumento(x.pedidoNumero) : ""}`,
            icone: <History className="h-4 w-4" />,
            aoAcionar: () => router.push(`/pedidos/${x.pedidoId}`),
          }] : []} /></td></tr>)}</tbody></table></div>
            : <p className="text-sm text-texto-fraco">Ainda não há movimentações para este material.</p>}
    </Modal>
    <Modal aberto={!!compraCancelar} aoFechar={() => setCompraCancelar(null)} titulo="Cancelar compra"
      descricao={compraCancelar ? `Confirma o cancelamento da compra de ${compraCancelar.materiaPrimaNome}?` : undefined}
      rodape={<><Botao variante="secundaria" disabled={mudarCompra.isPending} onClick={() => setCompraCancelar(null)}>Voltar</Botao>
        <Botao variante="perigo" carregando={mudarCompra.isPending} onClick={() => compraCancelar && mudarCompra.mutate({ id: compraCancelar.id, situacao: "Cancelada" })}>Confirmar cancelamento</Botao></>}>
      <p className="text-sm text-texto-suave">O cancelamento não altera o saldo físico da matéria-prima.</p>
    </Modal>
  </>;
}

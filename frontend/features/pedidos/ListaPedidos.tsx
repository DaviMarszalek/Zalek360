"use client";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useState } from "react";
import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { Eye, Info, Package, Search } from "lucide-react";
import { AcoesLinha, Abas, BadgePedido, Botao, CabecalhoPagina, Cartao, Entrada, ErroCarregamento, Esqueleto, EstadoVazio, Etiqueta, Paginacao, Selecao } from "@/components/ui";
import { intervaloDoPeriodo, opcoesPeriodo, Periodo } from "@/features/comum";
import { pedidosService } from "@/services";
import { FiltroCliente } from "./FiltroCliente";
import { AlertasDoPedido } from "./AlertasPedido";
import { filtrosPedidosDaUrl } from "./filtrosUrl";
import { useDebounce, useResponsaveis } from "@/hooks";
import { erroDaApi } from "@/lib/api";
import { cn } from "@/lib/utils";
import { rotuloSituacaoPedido, situacoesPedido } from "@/lib/status";
import { data, dataIsoDeInstante, diasEntre, hojeIso, moeda, numeroDocumento } from "@/utils/formatos";
import type { SituacaoPedido } from "@/types/api";

/**
 * Prazo com destaque quando o pedido ainda não foi entregue e está atrasado ou vence em até 2 dias.
 * Atrasado: só a cor; o sinal textual é o selo "Prazo vencido" da coluna Status (vem da API), para não repetir.
 */
function Prazo({ prazo, situacao, seloVencido }: { prazo: string; situacao: SituacaoPedido; seloVencido: boolean }) {
  const emAndamento = situacao !== "Entregue" && situacao !== "Cancelado";
  const dias = diasEntre(hojeIso(), prazo);
  const atrasado = seloVencido || emAndamento && dias < 0;
  const proximo = !atrasado && emAndamento && dias >= 0 && dias <= 2;
  return (
    <span className={cn("numero", atrasado ? "font-medium text-red-700" : proximo ? "font-medium text-amber-700" : "text-texto-suave")}>
      {data(prazo)}{atrasado && !seloVencido && <span className="ml-1 text-xs">(atrasado)</span>}{proximo && <span className="ml-1 text-xs">({dias === 0 ? "hoje" : dias === 1 ? "amanhã" : `${dias} dias`})</span>}
    </span>
  );
}

export function ListaPedidos() {
  const params = useSearchParams();
  const router = useRouter();
  const [inicial] = useState(() => filtrosPedidosDaUrl(params));
  const [status, setStatus] = useState<SituacaoPedido | "">(inicial.status);
  // Protótipo: período padrão "Últimos 30 dias"; ao chegar filtrando por status (ex.: dashboard), mostra todo o período.
  const [periodo, setPeriodo] = useState<Periodo | "personalizado">(inicial.periodo);
  const [clienteId, setClienteId] = useState(inicial.clienteId);
  const [dataReferencia, setDataReferencia] = useState<"Criacao" | "Entrega">(inicial.dataReferencia);
  const [de, setDe] = useState(inicial.de);
  const [ate, setAte] = useState(inicial.ate);
  const periodoInvalido = periodo === "personalizado" && !!de && !!ate && de > ate;
  const intervalo = periodo === "personalizado" ? { de: de || undefined, ate: ate || undefined } : intervaloDoPeriodo(periodo);
  // "Com pendência" (sem ficha técnica, falta de material ou prazo vencido): lido da URL e mantido nela ao alternar.
  const [comPendencia, setComPendenciaEstado] = useState(inicial.comPendencia);
  const [busca, setBusca] = useState("");
  const [responsavelId, setResponsavelId] = useState("");
  const [pagina, setPagina] = useState(1);
  // Sincronia com a URL: navegação externa (menu "Pedidos", links do dashboard/cliente, voltar do navegador) reaplica os
  // filtros da URL e limpa os demais; a URL que a própria tela grava (filtro "Com pendência") não reinicia nada.
  const chaveUrl = params.toString();
  const [urlAplicada, setUrlAplicada] = useState(chaveUrl);
  const [urlPropria, setUrlPropria] = useState<string | null>(null);
  if (chaveUrl !== urlAplicada) {
    setUrlAplicada(chaveUrl);
    if (chaveUrl === urlPropria) setUrlPropria(null);
    else {
      const f = filtrosPedidosDaUrl(params);
      setStatus(f.status); setPeriodo(f.periodo); setClienteId(f.clienteId); setDataReferencia(f.dataReferencia);
      setDe(f.de); setAte(f.ate); setComPendenciaEstado(f.comPendencia); setBusca(""); setResponsavelId(""); setPagina(1);
    }
  }
  const setComPendencia = (valor: boolean) => {
    setComPendenciaEstado(valor);
    const novos = new URLSearchParams(params.toString());
    if (valor) novos.set("comPendencia", "true"); else novos.delete("comPendencia");
    const consulta = novos.toString();
    setUrlPropria(consulta);
    router.replace(`/pedidos${consulta ? `?${consulta}` : ""}`, { scroll: false });
  };
  const termo = useDebounce(busca.trim());
  const responsaveis = useResponsaveis();
  const q = useQuery({
    queryKey: ["pedidos", status, periodo, termo, responsavelId, clienteId, dataReferencia, intervalo.de, intervalo.ate, comPendencia, pagina],
    queryFn: () => pedidosService.listar({ status, busca: termo, responsavelId, clienteId, dataReferencia, pagina, comPendencia: comPendencia || undefined, ...intervalo }),
    placeholderData: keepPreviousData,
    enabled: !periodoInvalido,
  });
  const cont = q.data?.contagemPorSituacao;
  const filtrando = !!(termo || responsavelId || clienteId || periodo !== "30" || status || dataReferencia !== "Criacao" || comPendencia);
  const reiniciar = () => setPagina(1);
  const limpar = () => { setBusca(""); setResponsavelId(""); setPeriodo("todos"); setStatus(""); setClienteId(""); setDataReferencia("Criacao"); setDe(""); setAte(""); if (comPendencia) setComPendencia(false); reiniciar(); };

  return (
    <>
      <CabecalhoPagina titulo="Pedidos" subtitulo="Acompanhe os pedidos originados de orçamentos aprovados." />
      <div className="mb-4 flex flex-wrap items-center gap-3 rounded-lg border border-primaria-borda bg-primaria-clara px-4 py-3 text-sm text-primaria">
        <Info className="h-4 w-4 shrink-0" />
        <p className="min-w-[240px] flex-1"><b>Pedidos são gerados automaticamente a partir de orçamentos aprovados.</b>{" "}
          Não há criação manual. Para gerar um pedido, abra o orçamento e registre a decisão do cliente como Aprovado.</p>
        <Link href="/orcamentos"><Botao tamanho="sm" variante="secundaria">Ir para orçamentos</Botao></Link>
      </div>
      <Cartao semPadding>
        <div className="px-4 pt-2">
          <Abas<SituacaoPedido | ""> ativa={status} aoMudar={(s) => { setStatus(s); reiniciar(); }}
            abas={[{ id: "", rotulo: "Todos", contagem: cont?.Todos }, ...situacoesPedido.map((s) => ({ id: s, rotulo: rotuloSituacaoPedido[s], contagem: cont?.[s] }))]} />
        </div>
        <div className="flex flex-wrap gap-3 border-b border-borda p-4">
          <div className="relative min-w-[240px] flex-1">
            <Search className="pointer-events-none absolute left-3 top-2.5 h-4 w-4 text-texto-fraco" />
            <Entrada className="pl-9" placeholder="Número do pedido ou orçamento, cliente ou CPF/CNPJ" value={busca}
              onChange={(e) => { setBusca(e.target.value); reiniciar(); }} aria-label="Pesquisar pedidos" />
          </div>
          <Selecao className="w-auto min-w-[170px]" value={responsavelId} onChange={(e) => { setResponsavelId(e.target.value); reiniciar(); }} aria-label="Responsável">
            <option value="">Todos os responsáveis</option>{responsaveis.data?.map((u) => <option key={u.id} value={u.id}>{u.nome}</option>)}
          </Selecao>
          <FiltroCliente clienteId={clienteId} aoMudar={id => { setClienteId(id); reiniciar(); }} />
          <Selecao aria-label="Data de referência" className="w-auto max-w-full" value={dataReferencia} onChange={e => { setDataReferencia(e.target.value as "Criacao" | "Entrega"); reiniciar(); }}><option value="Criacao">Data do pedido</option><option value="Entrega">Data da entrega</option></Selecao>
          <Selecao aria-label="Período" className="w-auto max-w-full" value={periodo} onChange={e => { setPeriodo(e.target.value as Periodo | "personalizado"); reiniciar(); }}>{opcoesPeriodo.map(p => <option key={p.id} value={p.id}>{p.rotulo}</option>)}<option value="personalizado">Personalizado</option></Selecao>
          {periodo === "personalizado" && <><label className="flex items-center gap-2 text-sm">De<Entrada type="date" aria-label="Data inicial" value={de} onChange={e => { setDe(e.target.value); reiniciar(); }} /></label><label className="flex items-center gap-2 text-sm">Até<Entrada type="date" aria-label="Data final" value={ate} onChange={e => { setAte(e.target.value); reiniciar(); }} /></label></>}
          <label className="flex min-h-9 items-center gap-2 text-sm text-texto-suave"><input type="checkbox" checked={comPendencia} onChange={e => { setComPendencia(e.target.checked); reiniciar(); }} />Com pendência</label>
          {filtrando && <Botao variante="fantasma" onClick={limpar}>Limpar filtros</Botao>}
        </div>
        {comPendencia && <p className="px-4 py-2 text-xs text-texto-fraco">Com pendência: pedidos em andamento sem ficha técnica, com falta de material ou com prazo vencido.</p>}
        {dataReferencia === "Entrega" && <p className="px-4 py-2 text-xs text-texto-fraco">Período pela data da entrega: inclui somente pedidos entregues, no fuso da empresa.</p>}
        {responsaveis.isError && <div className="p-4"><ErroCarregamento mensagem="Não foi possível carregar os responsáveis." aoTentar={() => responsaveis.refetch()} /></div>}
        {periodoInvalido ? <p role="alert" className="p-4 text-sm text-red-700">A data final deve ser igual ou posterior à inicial.</p> : q.isError ? <div className="p-4"><ErroCarregamento mensagem={erroDaApi(q.error).message} aoTentar={() => q.refetch()} /></div>
          : !q.data ? <div className="space-y-2 p-4">{Array.from({ length: 6 }).map((_, i) => <Esqueleto key={i} className="h-11" />)}</div>
            : q.data.itens.length === 0 ? <EstadoVazio icone={<Package className="h-5 w-5" />} titulo="Nenhum pedido encontrado"
                descricao={filtrando ? "Ajuste os filtros ou amplie o período." : "Os pedidos aparecem aqui assim que um orçamento é aprovado pelo cliente."}
                acao={filtrando ? <Botao variante="secundaria" onClick={limpar}>Limpar filtros</Botao>
                  : <Link href="/orcamentos?status=AguardandoRetorno"><Botao variante="secundaria">Ver orçamentos aguardando retorno</Botao></Link>} />
              : <>
                <div className="overflow-x-auto"><table className="tabela w-full min-w-[860px] table-fixed text-sm">
                  <thead><tr><th className="w-[13%]">Pedido</th><th className="w-[23%]">Cliente</th><th className="w-[18%]">Data e prazo</th><th className="w-[15%] text-center">Valor</th><th className="w-[23%]">Status</th><th className="w-20 text-right">Ações</th></tr></thead>
                  <tbody>{q.data.itens.map((p) => (
                    <tr key={p.id} tabIndex={0} className="group cursor-pointer hover:bg-slate-50/60" onClick={() => router.push(`/pedidos/${p.id}`)}
                      onKeyDown={(evento) => {
                        if (evento.target !== evento.currentTarget) return;
                        if (evento.key === "Enter" || evento.key === " ") { evento.preventDefault(); router.push(`/pedidos/${p.id}`); }
                      }}>
                      <td><div className="flex items-center gap-2"><Link href={`/pedidos/${p.id}`} className="numero font-medium text-primaria hover:underline" onClick={(e) => e.stopPropagation()}>{numeroDocumento(p.numero)}</Link>
                        {dataIsoDeInstante(p.criadoEm) === hojeIso() && <Etiqueta className="border-emerald-200 bg-emerald-50 text-emerald-700">Novo</Etiqueta>}</div>
                        <div className="mt-0.5 text-xs text-texto-fraco">Orçamento <Link href={`/orcamentos/${p.orcamentoId}`} className="numero hover:text-primaria hover:underline" onClick={(e) => e.stopPropagation()}>{numeroDocumento(p.orcamentoNumero)}</Link></div></td>
                      <td className="max-w-[280px] truncate">{p.cliente}<div className="mt-0.5 truncate text-xs text-texto-fraco">Responsável: {p.responsavel}</div></td>
                      <td className="whitespace-nowrap"><div className="numero text-texto-suave">Criado {data(p.data)}</div><div className="mt-0.5 text-xs text-texto-fraco">Prazo <Prazo prazo={p.prazoEntrega} situacao={p.situacao} seloVencido={!!p.alertas?.prazoVencido} /></div></td>
                      <td className="min-w-0 overflow-hidden text-center"><span className="numero inline-block max-w-full truncate align-middle font-medium" title={moeda(p.valorTotal)}>{moeda(p.valorTotal)}</span></td>
                      <td className="overflow-hidden"><BadgePedido situacao={p.situacao} /><AlertasDoPedido alertas={p.alertas} className="mt-1" /></td>
                      <td><AcoesLinha acoes={[{
                        rotulo: `Ver pedido ${numeroDocumento(p.numero)}`,
                        icone: <Eye className="h-4 w-4" />,
                        aoAcionar: () => router.push(`/pedidos/${p.id}`),
                      }]} /></td>
                    </tr>))}</tbody></table></div>
                <Paginacao pagina={q.data.pagina} totalPaginas={q.data.totalPaginas} total={q.data.total} exibindo={q.data.itens.length} nome={["pedido", "pedidos"]} aoMudar={setPagina} />
              </>}
      </Cartao>
    </>
  );
}

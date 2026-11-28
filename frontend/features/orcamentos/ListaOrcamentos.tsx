"use client";
import Link from "next/link";
import { useRouter, useSearchParams } from "next/navigation";
import { useState } from "react";
import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { Eye, FileText, Pencil, Plus, Search } from "lucide-react";
import { AcoesLinha, Abas, BadgeOrcamento, Botao, CabecalhoPagina, Cartao, Entrada, ErroCarregamento, Esqueleto, EstadoVazio, Paginacao, Selecao } from "@/components/ui";
import { FiltroPeriodo, intervaloDoPeriodo, Periodo, periodoDaUrl } from "@/features/comum";
import { orcamentosService } from "@/services";
import { useDebounce, useResponsaveis, useUsuarioAtual } from "@/hooks";
import { erroDaApi } from "@/lib/api";
import { rotuloSituacaoOrcamento, situacoesOrcamento } from "@/lib/status";
import { data, moeda, numeroDocumento } from "@/utils/formatos";
import type { SituacaoOrcamento } from "@/types/api";

export function ListaOrcamentos() {
  const params = useSearchParams();
  const router = useRouter();
  const [status, setStatus] = useState<SituacaoOrcamento | "">((params.get("status") as SituacaoOrcamento) ?? "");
  const [periodo, setPeriodo] = useState<Periodo>(periodoDaUrl(params.get("periodo")) ?? (params.get("status") ? "todos" : "30"));
  const [busca, setBusca] = useState("");
  const [responsavelId, setResponsavelId] = useState("");
  const [pagina, setPagina] = useState(1);
  const termo = useDebounce(busca.trim());
  const responsaveis = useResponsaveis();
  const { data: usuario } = useUsuarioAtual();
  const podeEditar = usuario?.perfil === "Administrador" || usuario?.perfil === "Gestor";
  const q = useQuery({
    queryKey: ["orcamentos", status, periodo, termo, responsavelId, pagina],
    queryFn: () => orcamentosService.listar({ status, busca: termo, responsavelId, pagina, ...intervaloDoPeriodo(periodo) }),
    placeholderData: keepPreviousData,
  });
  const cont = q.data?.contagemPorSituacao;
  const filtrando = !!(termo || responsavelId || periodo !== "30" || status);
  const reiniciar = () => setPagina(1);

  return (
    <>
      <CabecalhoPagina titulo="Orçamentos" subtitulo="Propostas comerciais — do rascunho à decisão do cliente."
        acoes={podeEditar && <Link href="/orcamentos/novo"><Botao icone={<Plus className="h-4 w-4" />}>Novo orçamento</Botao></Link>} />
      <Cartao semPadding>
        <div className="px-4 pt-2">
          <Abas<SituacaoOrcamento | ""> ativa={status} aoMudar={(s) => { setStatus(s); reiniciar(); }}
            abas={[{ id: "", rotulo: "Todos", contagem: cont?.Todos }, ...situacoesOrcamento.map((s) => ({ id: s, rotulo: rotuloSituacaoOrcamento[s], contagem: cont?.[s] }))]} />
        </div>
        <div className="flex flex-wrap gap-3 border-b border-borda p-4">
          <div className="relative min-w-[240px] flex-1">
            <Search className="pointer-events-none absolute left-3 top-2.5 h-4 w-4 text-texto-fraco" />
            <Entrada className="pl-9" placeholder="Número, cliente, produto, status, data ou valor" value={busca} onChange={(e) => { setBusca(e.target.value); reiniciar(); }} aria-label="Pesquisar orçamentos" />
          </div>
          <Selecao className="w-auto min-w-[170px]" value={responsavelId} onChange={(e) => { setResponsavelId(e.target.value); reiniciar(); }} aria-label="Responsável">
            <option value="">Todos os responsáveis</option>{responsaveis.data?.map((u) => <option key={u.id} value={u.id}>{u.nome}</option>)}
          </Selecao>
          <FiltroPeriodo valor={periodo} aoMudar={(p) => { setPeriodo(p); reiniciar(); }} />
          {filtrando && <Botao variante="fantasma" onClick={() => { setBusca(""); setResponsavelId(""); setPeriodo("todos"); setStatus(""); reiniciar(); }}>Limpar filtros</Botao>}
        </div>
        {responsaveis.isError && <div className="p-4"><ErroCarregamento mensagem="Não foi possível carregar os responsáveis." aoTentar={() => responsaveis.refetch()} /></div>}
        {q.isError ? <div className="p-4"><ErroCarregamento mensagem={erroDaApi(q.error).message} aoTentar={() => q.refetch()} /></div>
          : !q.data ? <div className="space-y-2 p-4">{Array.from({ length: 6 }).map((_, i) => <Esqueleto key={i} className="h-11" />)}</div>
            : q.data.itens.length === 0 ? <EstadoVazio icone={<FileText className="h-5 w-5" />} titulo="Nenhum orçamento encontrado"
              descricao={filtrando ? "Ajuste os filtros ou amplie o período." : podeEditar ? "Crie o primeiro orçamento para um cliente cadastrado." : "Os orçamentos cadastrados serão exibidos aqui."}
              acao={filtrando ? <Botao variante="secundaria" onClick={() => { setBusca(""); setResponsavelId(""); setPeriodo("todos"); setStatus(""); }}>Limpar filtros</Botao>
                : podeEditar && <Link href="/orcamentos/novo"><Botao icone={<Plus className="h-4 w-4" />}>Novo orçamento</Botao></Link>} />
              : <>
                <div className="overflow-x-auto"><table className="tabela w-full min-w-[860px] table-fixed text-sm">
                  <thead><tr><th className="w-[14%]">Orçamento</th><th className="w-[23%]">Cliente</th><th className="w-[20%]">Datas</th><th className="w-[20%] text-center">Valor</th><th className="w-[15%]">Status</th><th className="w-20 text-right">Ações</th></tr></thead>
                  <tbody>{q.data.itens.map((o) => (
                    <tr key={o.id} tabIndex={0} className="group cursor-pointer hover:bg-slate-50/60" onClick={() => router.push(`/orcamentos/${o.id}`)}
                      onKeyDown={(evento) => {
                        if (evento.target !== evento.currentTarget) return;
                        if (evento.key === "Enter" || evento.key === " ") { evento.preventDefault(); router.push(`/orcamentos/${o.id}`); }
                      }}>
                      <td><Link href={`/orcamentos/${o.id}`} className="numero font-medium text-primaria hover:underline" onClick={(e) => e.stopPropagation()}>{numeroDocumento(o.numero)}</Link><div className="mt-0.5 text-xs text-texto-fraco">{o.quantidadeItens} {o.quantidadeItens === 1 ? "item" : "itens"}</div></td>
                      <td className="max-w-[280px] truncate">{o.cliente}<div className="mt-0.5 truncate text-xs text-texto-fraco">Responsável: {o.responsavel}</div></td>
                      <td className="whitespace-nowrap"><div className="numero text-texto-suave">Criado {data(o.data)}</div><div className="mt-0.5 numero text-xs text-texto-fraco">Vence {data(o.validade)}</div></td>
                      <td className="min-w-0 overflow-hidden text-center"><span className="numero inline-block max-w-full truncate align-middle font-medium" title={moeda(o.valorTotal)}>{moeda(o.valorTotal)}</span></td>
                      <td className="overflow-hidden"><BadgeOrcamento situacao={o.situacao} /></td>
                      <td><AcoesLinha acoes={[
                        { rotulo: `Ver orçamento ${numeroDocumento(o.numero)}`, icone: <Eye className="h-4 w-4" />, aoAcionar: () => router.push(`/orcamentos/${o.id}`) },
                        ...(podeEditar && ["EmElaboracao", "AguardandoRetorno"].includes(o.situacao) ? [{
                          rotulo: `Editar orçamento ${numeroDocumento(o.numero)}`,
                          icone: <Pencil className="h-4 w-4" />,
                          aoAcionar: () => router.push(`/orcamentos/${o.id}/editar`),
                        }] : []),
                      ]} /></td>
                    </tr>))}</tbody></table></div>
                <Paginacao pagina={q.data.pagina} totalPaginas={q.data.totalPaginas} total={q.data.total} exibindo={q.data.itens.length} nome={["orçamento", "orçamentos"]} aoMudar={setPagina} />
              </>}
      </Cartao>
    </>
  );
}

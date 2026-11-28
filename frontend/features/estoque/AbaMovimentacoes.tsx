"use client";
import { useState } from "react";
import Link from "next/link";
import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { History } from "lucide-react";
import { Cartao, ErroCarregamento, Esqueleto, EstadoVazio, Paginacao, Selecao } from "@/components/ui";
import { estoqueService } from "@/services";
import { erroDaApi } from "@/lib/api";
import { comReferencia, numeroDocumento } from "@/utils/formatos";
import type { MateriaPrima } from "@/types/api";
import { numero } from "./apoio";

/** Aba "Movimentações": entradas, reservas, consumos e ajustes de todas as matérias-primas, mais recentes primeiro. */
export function AbaMovimentacoes({ materias }: { materias: MateriaPrima[] }) {
  const [materiaPrimaId, setMateriaPrimaId] = useState("");
  const [pagina, setPagina] = useState(1);
  const q = useQuery({
    queryKey: ["estoque", "movimentos-gerais", materiaPrimaId, pagina],
    queryFn: () => estoqueService.listarMovimentos({ pagina, materiaPrimaId: materiaPrimaId || undefined }),
    placeholderData: keepPreviousData,
  });
  const unidades = new Map(materias.map((m) => [m.id, m.unidade]));

  return (
    <Cartao titulo="Movimentações de estoque" semPadding>
      <div className="flex flex-wrap items-center gap-3 border-b border-borda p-4">
        <Selecao aria-label="Filtrar movimentações por matéria-prima" className="w-auto min-w-[220px] max-w-full" value={materiaPrimaId} onChange={(e) => { setMateriaPrimaId(e.target.value); setPagina(1); }}>
          <option value="">Todas as matérias-primas</option>{materias.map((m) => <option key={m.id} value={m.id}>{comReferencia(m.referencia, m.nome)}{m.ativo ? "" : " (inativa)"}</option>)}
        </Selecao>
        <p className="text-xs text-texto-fraco">Entradas de compra, reservas e consumos de pedidos e ajustes manuais de saldo.</p>
      </div>
      {q.isError ? <div className="p-4"><ErroCarregamento mensagem={erroDaApi(q.error).message} aoTentar={() => q.refetch()} /></div>
        : !q.data ? <div role="status" aria-label="Carregando movimentações" className="space-y-2 p-4">{Array.from({ length: 6 }).map((_, i) => <Esqueleto key={i} className="h-10" />)}</div>
          : q.data.itens.length === 0 ? <EstadoVazio icone={<History className="h-5 w-5" />} titulo="Nenhuma movimentação encontrada" descricao={materiaPrimaId ? "Esta matéria-prima ainda não teve entradas, saídas ou ajustes." : "As movimentações aparecem aqui quando houver cadastro, compra recebida, reserva ou ajuste de saldo."} />
            : <>
              <div className="overflow-x-auto"><table className="tabela w-full min-w-[820px] text-sm"><thead><tr><th>Data</th><th>Matéria-prima</th><th>Movimento</th><th className="text-right">Quantidade</th><th className="text-right">Saldo físico após</th><th>Origem</th></tr></thead><tbody>
                {q.data.itens.map((x) => <tr key={x.id}>
                  <td className="numero whitespace-nowrap text-texto-suave">{new Date(x.criadoEm).toLocaleString("pt-BR")}</td>
                  <td className="font-medium text-texto">{x.materiaPrimaNome}</td>
                  <td>{x.tipoDescricao}{x.observacao && <p className="text-xs text-texto-fraco">{x.observacao}</p>}</td>
                  <td className={`numero whitespace-nowrap text-right font-medium ${x.variacao < 0 ? "text-red-700" : "text-emerald-700"}`}>{x.variacao > 0 ? "+" : ""}{numero(x.variacao)} {unidades.get(x.materiaPrimaId) ?? ""}</td>
                  <td className="numero whitespace-nowrap text-right text-texto-suave">{x.saldoFisicoApos === null ? "—" : `${numero(x.saldoFisicoApos)} ${unidades.get(x.materiaPrimaId) ?? ""}`}</td>
                  <td>{x.pedidoId ? <Link href={`/pedidos/${x.pedidoId}`} className="text-primaria hover:underline">Pedido {x.pedidoNumero != null ? numeroDocumento(x.pedidoNumero) : ""}</Link> : "—"}</td>
                </tr>)}
              </tbody></table></div>
              <Paginacao pagina={q.data.pagina} totalPaginas={q.data.totalPaginas} total={q.data.total} exibindo={q.data.itens.length} nome={["movimentação", "movimentações"]} aoMudar={setPagina} />
            </>}
    </Cartao>
  );
}

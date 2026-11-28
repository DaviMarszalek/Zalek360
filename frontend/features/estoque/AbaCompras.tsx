"use client";
import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { CalendarDays, CheckCircle2, PackageCheck, Plus, Truck, XCircle } from "lucide-react";
import { AcoesLinha, Botao, Cartao, ErroCarregamento, EstadoVazio, Selecao } from "@/components/ui";
import { estoqueService } from "@/services";
import { erroDaApi } from "@/lib/api";
import type { CompraMateriaPrima, SituacaoCompraMateriaPrima } from "@/types/api";
import { dataPt, numero } from "./apoio";

type FiltroCompras = "abertas" | "recebidas" | "canceladas" | "todas";
const estiloSituacao: Record<SituacaoCompraMateriaPrima, string> = {
  Planejada: "bg-slate-100 text-slate-700", Pedido: "bg-blue-50 text-blue-700",
  Recebida: "bg-emerald-50 text-emerald-700", Cancelada: "bg-white text-red-700 border border-red-200",
};

/** Aba "Compras e entradas": compras previstas/pedidas (padrão) e o histórico de recebidas e canceladas. */
export function AbaCompras({ aoPlanejar, aoMudarSituacao, aoCancelar, mudando }: {
  aoPlanejar: () => void; mudando: boolean;
  aoMudarSituacao: (c: CompraMateriaPrima, situacao: SituacaoCompraMateriaPrima) => void; aoCancelar: (c: CompraMateriaPrima) => void;
}) {
  const compras = useQuery({ queryKey: ["estoque", "compras"], queryFn: estoqueService.compras });
  const [filtro, setFiltro] = useState<FiltroCompras>("abertas");
  const lista = (compras.data ?? []).filter((c) => filtro === "todas" || (filtro === "abertas" ? c.aberta : filtro === "recebidas" ? c.situacao === "Recebida" : c.situacao === "Cancelada"));
  const abertas = (compras.data ?? []).filter((c) => c.aberta).length;

  return (
    <Cartao titulo="Compras previstas e entradas" semPadding acao={<Botao variante="secundaria" tamanho="sm" icone={<Plus className="h-3.5 w-3.5" />} onClick={aoPlanejar}>Adicionar compra</Botao>}>
      <div className="flex flex-wrap items-center gap-3 border-b border-borda p-4">
        <Selecao aria-label="Filtrar compras" className="w-auto max-w-full" value={filtro} onChange={(e) => setFiltro(e.target.value as FiltroCompras)}>
          <option value="abertas">A caminho (planejadas e pedidas)</option><option value="recebidas">Recebidas (entradas)</option><option value="canceladas">Canceladas</option><option value="todas">Todas</option>
        </Selecao>
        <p className="text-xs text-texto-fraco">Os itens entram no saldo disponível quando forem marcados como recebidos.{compras.data && <> <span className="numero">{abertas}</span> {abertas === 1 ? "compra a caminho" : "compras a caminho"}.</>}</p>
      </div>
      {compras.isError ? <div className="p-4"><ErroCarregamento mensagem={erroDaApi(compras.error).message} aoTentar={() => compras.refetch()} /></div>
        : compras.isLoading ? <div role="status" className="p-6 text-center text-sm text-texto-fraco">Carregando compras…</div>
          : lista.length === 0 ? <EstadoVazio icone={<Truck className="h-5 w-5" />} titulo={filtro === "abertas" ? "Nenhuma compra a caminho" : "Nenhuma compra neste filtro"} descricao="Planeje uma reposição para acompanhar quantidades e previsão de chegada." acao={<Botao variante="secundaria" onClick={aoPlanejar}>Planejar compra</Botao>} />
            : <div className="overflow-x-auto"><table className="tabela w-full min-w-[760px] text-sm"><thead><tr><th>Matéria-prima</th><th className="text-right">Quantidade</th><th>Fornecedor</th><th>Previsão</th><th>Situação</th><th className="text-right">Ações</th></tr></thead><tbody>
              {lista.map((c) => <tr key={c.id} className="group"><td className="font-medium">{c.materiaPrimaNome}</td><td className="numero text-right whitespace-nowrap">{numero(c.quantidade)} {c.unidade}</td><td className="text-texto-suave">{c.fornecedor || "—"}</td><td className="numero text-texto-suave"><span className="inline-flex items-center gap-1"><CalendarDays className="h-3.5 w-3.5" />{dataPt(c.dataPrevista)}</span></td><td><span className={`whitespace-nowrap rounded-full px-2 py-1 text-xs ${estiloSituacao[c.situacao]}`}>{c.situacaoDescricao}</span></td><td><AcoesLinha acoes={c.situacoesPermitidas.map((opcao) => ({
                rotulo: opcao.valor === "Cancelada" ? `Cancelar compra de ${c.materiaPrimaNome}` : opcao.valor === "Recebida" ? `Marcar compra de ${c.materiaPrimaNome} como recebida` : `Marcar compra de ${c.materiaPrimaNome} como pedido`,
                icone: opcao.valor === "Cancelada" ? <XCircle className="h-4 w-4" /> : opcao.valor === "Recebida" ? <PackageCheck className="h-4 w-4" /> : <CheckCircle2 className="h-4 w-4" />,
                aoAcionar: () => opcao.valor === "Cancelada" ? aoCancelar(c) : aoMudarSituacao(c, opcao.valor),
                desabilitada: mudando,
                perigo: opcao.valor === "Cancelada",
              }))} /></td></tr>)}
            </tbody></table></div>}
    </Cartao>
  );
}

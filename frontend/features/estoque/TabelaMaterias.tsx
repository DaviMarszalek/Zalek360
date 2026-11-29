"use client";
import { Archive, History, PackagePlus, Pencil, RotateCcw } from "lucide-react";
import { AcoesLinha } from "@/components/ui";
import type { MateriaPrima } from "@/types/api";
import { numero } from "./apoio";

/** Tabela de matérias-primas usada nas abas "Matérias-primas" e "Repor estoque" (mesmas colunas e ações; a referência vem primeiro). */
export function TabelaMaterias({ itens, reposicao, aoVerHistorico, aoEditar, aoPlanejarCompra, aoDefinirAtivo, alterandoAtivo }: {
  itens: MateriaPrima[]; reposicao?: boolean; alterandoAtivo?: boolean;
  aoVerHistorico: (m: MateriaPrima) => void; aoEditar: (m: MateriaPrima) => void; aoPlanejarCompra: (m: MateriaPrima) => void;
  aoDefinirAtivo: (m: MateriaPrima, ativo: boolean) => void;
}) {
  return (
    <div className="overflow-x-auto"><table className="tabela w-full min-w-[1280px] text-sm"><thead><tr><th>Referência</th><th>Matéria-prima</th><th>Categoria</th><th className="text-right">Saldo físico</th><th className="text-right">Reservado</th><th className="text-right">Livre p/ pedidos</th><th className="text-right">Estoque mínimo</th><th className="text-right">Reposição sugerida</th><th className="text-right">A receber</th><th className="text-right">Falta comprar</th><th>Status</th><th className="w-36 text-right">Ações</th></tr></thead><tbody>
      {itens.map((m) => {
        const livre = m.saldoDisponivel;
        const falta = m.faltaComprar;
        const baixo = m.noMinimo;
        return <tr key={m.id} className={`group ${!m.ativo ? "opacity-60" : ""}`}>
          <td className="numero whitespace-nowrap text-texto-suave">{m.referencia || "—"}</td>
          <td><span className="font-medium text-texto">{m.nome}</span><span className="ml-2 text-xs text-texto-fraco">({m.unidade})</span></td>
          <td className="text-texto-suave">{m.categoria || "—"}</td>
          <td className="numero text-right font-medium whitespace-nowrap">{numero(m.quantidadeDisponivel)} <span className="text-xs font-normal text-texto-fraco">{m.unidade}</span></td>
          <td className="numero text-right text-texto-suave whitespace-nowrap">{numero(m.quantidadeReservada)} {m.unidade}{m.quantidadePendente > 0 && <p className="text-xs text-amber-700">Pendente: {numero(m.quantidadePendente)} {m.unidade}</p>}</td>
          <td className={`numero text-right font-medium whitespace-nowrap ${livre < 0 ? "text-red-700" : "text-texto"}`}>{numero(livre)} {m.unidade}</td>
          <td className="numero text-right text-texto-suave whitespace-nowrap">{numero(m.estoqueMinimo)} {m.unidade}</td>
          <td className="numero text-right whitespace-nowrap">{numero(m.quantidadeSugerida)} {m.unidade}</td>
          <td className="numero text-right text-texto-suave whitespace-nowrap">{numero(m.quantidadeAReceber)} {m.unidade}</td>
          <td className={`numero text-right font-medium whitespace-nowrap ${falta > 0 ? "text-red-700" : "text-texto-suave"}`}>{numero(falta)} {m.unidade}</td>
          <td><span className={`rounded-full px-2 py-1 text-xs ${!m.ativo ? "bg-slate-100 text-slate-600" : baixo ? "bg-amber-50 text-amber-800" : "bg-emerald-50 text-emerald-700"}`}>{!m.ativo ? "Inativa" : baixo && m.quantidadeAReceber > 0 ? "Reposição a caminho" : baixo ? "Atenção" : "Adequado"}</span></td>
          <td><AcoesLinha acoes={[
            { rotulo: `Ver movimentações de ${m.nome}`, icone: <History className="h-4 w-4" />, aoAcionar: () => aoVerHistorico(m) },
            { rotulo: `Editar matéria-prima ${m.nome}`, icone: <Pencil className="h-4 w-4" />, aoAcionar: () => aoEditar(m) },
            ...(m.ativo ? [
              { rotulo: `Planejar compra de ${m.nome}`, icone: <PackagePlus className="h-4 w-4" />, aoAcionar: () => aoPlanejarCompra(m), desabilitada: !!reposicao && m.faltaComprar <= 0 },
              { rotulo: `Desativar ${m.nome}`, icone: <Archive className="h-4 w-4" />, aoAcionar: () => aoDefinirAtivo(m, false), desabilitada: alterandoAtivo },
            ] : [
              { rotulo: `Reativar ${m.nome}`, icone: <RotateCcw className="h-4 w-4" />, aoAcionar: () => aoDefinirAtivo(m, true), desabilitada: alterandoAtivo },
            ]),
          ]} /></td>
        </tr>;
      })}
    </tbody></table></div>
  );
}

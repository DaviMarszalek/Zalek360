"use client";
import { AlertTriangle, CalendarX2, FileWarning } from "lucide-react";
import { Dica } from "@/components/ui/Dica";
import { cn } from "@/lib/utils";
import type { AlertasPedido } from "@/types/api";

export type TipoAlertaPedido = "semFichaTecnica" | "faltaMaterial" | "prazoVencido";
export interface AlertaPedidoExibido { tipo: TipoAlertaPedido; rotulo: string; detalhes: string[] }

/** Converte os alertas calculados pela API nos selos exibidos na linha, na ordem fixa da tela. */
export function alertasExibidos(alertas: AlertasPedido | null | undefined): AlertaPedidoExibido[] {
  if (!alertas) return [];
  const lista: AlertaPedidoExibido[] = [];
  if (alertas.semFichaTecnica) lista.push({ tipo: "semFichaTecnica", rotulo: "Sem ficha técnica", detalhes: [] });
  if (alertas.faltaMaterial) lista.push({ tipo: "faltaMaterial", rotulo: "Falta material", detalhes: alertas.materiaisEmFalta ?? [] });
  if (alertas.prazoVencido) lista.push({ tipo: "prazoVencido", rotulo: "Prazo vencido", detalhes: [] });
  return lista;
}

const estilo: Record<TipoAlertaPedido, string> = {
  semFichaTecnica: "border-amber-200 bg-amber-50 text-amber-800",
  faltaMaterial: "border-orange-200 bg-orange-50 text-orange-800",
  prazoVencido: "border-red-200 bg-red-50 text-red-700",
};
const icone: Record<TipoAlertaPedido, React.ReactNode> = {
  semFichaTecnica: <FileWarning className="h-3 w-3" aria-hidden />,
  faltaMaterial: <AlertTriangle className="h-3 w-3" aria-hidden />,
  prazoVencido: <CalendarX2 className="h-3 w-3" aria-hidden />,
};

function Selo({ alerta }: { alerta: AlertaPedidoExibido }) {
  return (
    <span className={cn("inline-flex items-center gap-1 whitespace-nowrap rounded border px-1.5 py-0.5 text-[11px] font-medium", estilo[alerta.tipo])}>
      {icone[alerta.tipo]}{alerta.rotulo}
    </span>
  );
}

/** Selos "Sem ficha técnica", "Falta material" (com dica listando os materiais) e "Prazo vencido". */
export function AlertasDoPedido({ alertas, className }: { alertas: AlertasPedido | null | undefined; className?: string }) {
  const lista = alertasExibidos(alertas);
  if (lista.length === 0) return null;
  return (
    <ul aria-label="Pendências do pedido" className={cn("flex flex-wrap gap-1", className)}>
      {lista.map((alerta) => (
        <li key={alerta.tipo} className="flex">
          {alerta.detalhes.length > 0
            ? <Dica conteudo={<><span className="font-medium">Materiais em falta:</span><ul className="mt-0.5 list-disc pl-4">{alerta.detalhes.map((d) => <li key={d}>{d}</li>)}</ul></>}>
                <Selo alerta={alerta} />
              </Dica>
            : <Selo alerta={alerta} />}
        </li>
      ))}
    </ul>
  );
}

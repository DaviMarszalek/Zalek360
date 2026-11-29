import { periodoDaUrl, type Periodo } from "@/features/comum";
import { situacoesPedido } from "@/lib/status";
import type { SituacaoPedido } from "@/types/api";

export interface FiltrosPedidosUrl {
  status: SituacaoPedido | "";
  periodo: Periodo | "personalizado";
  clienteId: string;
  dataReferencia: "Criacao" | "Entrega";
  de: string;
  ate: string;
  comPendencia: boolean;
}

type LeitorParametros = { get(nome: string): string | null };

/**
 * Filtros da lista de pedidos que vêm da URL (links do dashboard, do cliente e do menu).
 * Período padrão "Últimos 30 dias"; chegando com status ou "com pendência", mostra todo o período.
 */
export function filtrosPedidosDaUrl(params: LeitorParametros): FiltrosPedidosUrl {
  const statusUrl = params.get("status");
  const status = situacoesPedido.includes(statusUrl as SituacaoPedido) ? (statusUrl as SituacaoPedido) : "";
  const comPendencia = params.get("comPendencia") === "true";
  return {
    status,
    periodo: periodoDaUrl(params.get("periodo"), true) ?? (status || comPendencia ? "todos" : "30"),
    clienteId: params.get("clienteId") ?? "",
    dataReferencia: params.get("dataReferencia") === "Entrega" ? "Entrega" : "Criacao",
    de: params.get("de") ?? "",
    ate: params.get("ate") ?? "",
    comPendencia,
  };
}

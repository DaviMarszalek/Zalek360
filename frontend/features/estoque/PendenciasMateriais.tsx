"use client";
import Link from "next/link";
import { useQuery } from "@tanstack/react-query";
import { Cartao, ErroCarregamento } from "@/components/ui";
import { estoqueService } from "@/services";
import { erroDaApi } from "@/lib/api";
import { numeroDocumento } from "@/utils/formatos";
import { dataPt } from "./apoio";

/** Pedidos abertos com materiais pendentes (aba "Repor estoque"). A consulta só roda com a aba aberta. */
export function PendenciasMateriais() {
  const pendencias = useQuery({ queryKey: ["estoque", "pendencias"], queryFn: estoqueService.pendencias });
  return (
    <Cartao titulo="Pendências de materiais" className="mb-5">
      {pendencias.isError ? <ErroCarregamento mensagem={erroDaApi(pendencias.error).message} aoTentar={() => pendencias.refetch()} />
        : pendencias.isLoading ? <p role="status" className="text-sm text-texto-fraco">Carregando pendências…</p>
          : !pendencias.data?.length ? <p className="text-sm text-texto-fraco">Nenhuma pendência de materiais.</p>
            : <div className="space-y-2">{pendencias.data.map((p) => <div key={p.pedidoId} className="flex flex-wrap items-center justify-between gap-2 text-sm"><Link href={`/pedidos/${p.pedidoId}`} className="font-medium text-primaria hover:underline">Pedido {numeroDocumento(p.pedidoNumero)}</Link><span className="text-amber-800">{p.descricao}</span><span className="numero text-texto-fraco">{dataPt(p.prazoEntrega)}</span></div>)}</div>}
    </Cartao>
  );
}

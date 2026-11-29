import { Suspense } from "react";
import type { Metadata } from "next";
import { Carregando } from "@/components/ui";
import { Estoque } from "@/features/estoque/Estoque";

export const metadata: Metadata = { title: "Estoque" };

// Estoque lê `?aba=`/`?filtro=` com useSearchParams: o limite de Suspense evita renderizar a página inteira no cliente.
export default function PaginaEstoque() {
  return <Suspense fallback={<Carregando />}><Estoque /></Suspense>;
}

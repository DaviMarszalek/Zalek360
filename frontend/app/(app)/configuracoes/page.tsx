import { Suspense } from "react";
import type { Metadata } from "next";
import { Carregando } from "@/components/ui";
import { Configuracoes } from "@/features/configuracoes/Configuracoes";

export const metadata: Metadata = { title: "Configurações" };

// Configurações lê `?aba=`/`?grupo=` com useSearchParams: o limite de Suspense evita renderizar a página inteira no cliente.
export default function PaginaConfiguracoes() {
  return <Suspense fallback={<Carregando />}><Configuracoes /></Suspense>;
}

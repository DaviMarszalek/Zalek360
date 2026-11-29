"use client";
import Link from "next/link";
import { useQuery } from "@tanstack/react-query";
import { Aviso } from "@/components/ui";
import { useUsuarioAtual } from "@/hooks";
import { anexosService, empresaService } from "@/services";
import { documento, telefone } from "@/utils/formatos";

/**
 * Cabeçalho discreto com os dados públicos da empresa (os mesmos do PDF: nome, CNPJ e contato).
 * Para o Administrador, sem dados salvos em Configurações, mostra o aviso para configurar. Falha na consulta
 * não bloqueia o orçamento: o cabeçalho simplesmente não aparece.
 */
export function EmpresaDoOrcamento() {
  const { data: usuario } = useUsuarioAtual();
  const q = useQuery({ queryKey: ["empresa"], queryFn: empresaService.obter, staleTime: 5 * 60_000 });
  const e = q.data;
  if (!e) return null;
  const contatos = [e.telefone && `Tel. ${telefone(e.telefone)}`, e.whatsApp && `WhatsApp ${telefone(e.whatsApp)}`, e.email, e.site].filter(Boolean) as string[];
  const temDados = !!(e.nomeFantasia || e.razaoSocial || e.cnpj || contatos.length);
  return <div className="space-y-3">
    {usuario?.perfil === "Administrador" && !e.configurado && <Aviso tipo="alerta" titulo="Configure os dados da empresa">
      O PDF e as propostas usam os dados da empresa. <Link href="/configuracoes?aba=empresa" className="font-medium underline">Abrir Configurações › Dados da empresa</Link>
    </Aviso>}
    {temDados && <section aria-label="Dados da empresa" className="flex min-w-0 items-center gap-3 rounded-lg border border-borda bg-white px-4 py-2.5 text-[13px] text-texto-fraco">
      {e.logoAnexoId && <img src={anexosService.url(e.logoAnexoId, true)} alt="" className="h-8 w-16 shrink-0 object-contain" />}
      <div className="min-w-0">
        <p className="break-words font-medium text-texto">{e.nomeFantasia || e.razaoSocial}{e.cnpj && <span className="numero ml-2 font-normal text-texto-fraco">CNPJ {documento(e.cnpj)}</span>}</p>
        {contatos.length > 0 && <p className="break-words">{contatos.join(" · ")}</p>}
      </div>
    </section>}
  </div>;
}

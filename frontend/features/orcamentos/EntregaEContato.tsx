"use client";
import { useQuery } from "@tanstack/react-query";
import { MapPin, UserRound } from "lucide-react";
import { Campo, Selecao } from "@/components/ui";
import { clientesService } from "@/services";
import { rotuloTipoEndereco, resumoEndereco } from "@/features/clientes/regrasListas";
import { mascaraCep, telefone } from "@/utils/formatos";
import type { ContatoCliente, EnderecoCliente } from "@/types/api";

/** Item 1 — endereço de entrega e contato do orçamento. Vazio ("") = principal do cliente (enviado como null). */

const nomeEndereco = (e: EnderecoCliente) => e.apelido || rotuloTipoEndereco[e.tipo];
export const rotuloEndereco = (e: EnderecoCliente) => `${nomeEndereco(e)} — ${resumoEndereco(e)}`;
const meioContato = (c: ContatoCliente) => c.email || telefone(c.whatsApp) || telefone(c.telefone) || "";
export const rotuloContato = (c: ContatoCliente) => [c.nome || "Sem nome", c.cargo, meioContato(c)].filter(Boolean).join(" · ");

export function SeletoresEntregaContato({ clienteId, enderecoId, contatoId, aoMudarEndereco, aoMudarContato, erroEndereco, erroContato }: {
  clienteId: string; enderecoId: string; contatoId: string;
  aoMudarEndereco: (id: string) => void; aoMudarContato: (id: string) => void;
  erroEndereco?: string; erroContato?: string;
}) {
  const q = useQuery({ queryKey: ["cliente", clienteId], queryFn: () => clientesService.obter(clienteId) });
  if (q.isPending) return <p role="status" className="mt-3 text-xs text-texto-fraco">Carregando endereços e contatos do cliente…</p>;
  // Sem os dados do cliente o orçamento usa o principal (null), como antes.
  if (q.isError || !q.data) return <p className="mt-3 text-xs text-texto-fraco">Entrega e contato: serão usados os principais do cliente.</p>;
  const enderecos = [...(q.data.enderecos ?? [])].sort((a, b) => a.ordem - b.ordem);
  const contatos = [...(q.data.contatos ?? [])].sort((a, b) => a.ordem - b.ordem);
  const ePrincipal = enderecos.find((e) => e.principal);
  const cPrincipal = contatos.find((c) => c.principal);
  return (
    <div className="mt-4 grid grid-cols-1 gap-4 md:grid-cols-2">
      <Campo rotulo="Endereço de entrega" htmlFor="enderecoEntrega" erro={erroEndereco} className="min-w-0">
        <Selecao id="enderecoEntrega" className="w-full min-w-0 max-w-full truncate" value={enderecoId} onChange={(ev) => aoMudarEndereco(ev.target.value)} invalido={!!erroEndereco}>
          <option value="">{ePrincipal ? `Principal${ePrincipal.apelido ? ` (${ePrincipal.apelido})` : ""} — ${resumoEndereco(ePrincipal)}` : "Endereço principal (nenhum cadastrado)"}</option>
          {enderecos.filter((e) => !e.principal || e.id === enderecoId).map((e) => <option key={e.id} value={e.id}>{rotuloEndereco(e)}</option>)}
        </Selecao>
      </Campo>
      <Campo rotulo="Contato" htmlFor="contatoCliente" erro={erroContato} className="min-w-0">
        <Selecao id="contatoCliente" className="w-full min-w-0 max-w-full truncate" value={contatoId} onChange={(ev) => aoMudarContato(ev.target.value)} invalido={!!erroContato}>
          <option value="">{cPrincipal ? `Principal — ${rotuloContato(cPrincipal)}` : "Contato principal"}</option>
          {contatos.filter((c) => !c.principal || c.id === contatoId).map((c) => <option key={c.id} value={c.id}>{rotuloContato(c)}</option>)}
        </Selecao>
      </Campo>
    </div>
  );
}

/** Detalhe do orçamento: endereço de entrega e contato já resolvidos pelo backend (selecionado ou principal). */
export function ResumoEntregaContato({ endereco, contato }: { endereco?: EnderecoCliente | null; contato?: ContatoCliente | null }) {
  if (!endereco && !contato) return null;
  return (
    <dl className="mt-3 space-y-2 border-t border-borda pt-3 text-[13px]">
      {contato && <div>
        <dt className="flex items-center gap-1.5 text-xs text-texto-fraco"><UserRound className="h-3.5 w-3.5" aria-hidden />Contato do orçamento{contato.principal && " (principal)"}</dt>
        <dd className="mt-0.5 break-words text-texto">{contato.nome || "Sem nome"}{contato.cargo && ` · ${contato.cargo}`}
          {[contato.email, telefone(contato.whatsApp), telefone(contato.telefone)].filter(Boolean).map((m) => <span key={m} className="block text-texto-suave">{m}</span>)}</dd>
      </div>}
      {endereco && <div>
        <dt className="flex items-center gap-1.5 text-xs text-texto-fraco"><MapPin className="h-3.5 w-3.5" aria-hidden />Endereço de entrega{endereco.principal && " (principal)"}</dt>
        <dd className="mt-0.5 break-words text-texto">{nomeEndereco(endereco)}
          <span className="block text-texto-suave">{resumoEndereco(endereco)}{endereco.cep && ` · CEP ${mascaraCep(endereco.cep)}`}</span></dd>
      </div>}
    </dl>
  );
}

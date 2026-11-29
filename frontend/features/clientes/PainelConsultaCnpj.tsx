"use client";
import { useEffect, useId, useMemo, useRef, useState } from "react";
import { AlertTriangle, Building2 } from "lucide-react";
import { Botao } from "@/components/ui";
import { cn } from "@/lib/utils";
import { aplicarConsulta, iePadrao, linhasConsulta, ordenarInscricoes, rotuloAbaCliente, type CampoConsulta } from "./consultaCnpj";
import type { ClienteRequisicao, ConsultaCnpj } from "@/types/api";

export const AVISO_DADOS_PUBLICOS = "Dados públicos da Receita/provedores podem estar desatualizados; confira antes de salvar.";

/**
 * Painel "Dados encontrados" (item 2). Aplicar preenche só os campos vazios; campo preenchido com valor diferente
 * só é substituído se o usuário marcar "Substituir" naquele campo.
 */
export function PainelConsultaCnpj({ consulta, formulario, pedidoFoco, aoAplicar, aoDescartar }: {
  consulta: ConsultaCnpj;
  formulario: ClienteRequisicao;
  /** Muda quando o usuário pede a busca pelo botão: o foco vai para o título do painel. */
  pedidoFoco: number;
  aoAplicar: (resultado: ReturnType<typeof aplicarConsulta>) => void;
  aoDescartar: () => void;
}) {
  const idTitulo = useId();
  const titulo = useRef<HTMLHeadingElement>(null);
  const inscricoes = useMemo(() => ordenarInscricoes(consulta.inscricoesEstaduais), [consulta.inscricoesEstaduais]);
  const [ie, setIe] = useState<string | null>(() => iePadrao(consulta.inscricoesEstaduais, consulta.endereco?.uf || formulario.uf));
  const [confirmados, setConfirmados] = useState<Set<CampoConsulta>>(() => new Set());
  const linhas = linhasConsulta(formulario, consulta, ie);

  useEffect(() => { if (pedidoFoco > 0) titulo.current?.focus(); }, [pedidoFoco]);

  const alternar = (campo: CampoConsulta, marcado: boolean) => setConfirmados((atual) => {
    const novo = new Set(atual);
    if (marcado) novo.add(campo); else novo.delete(campo);
    return novo;
  });

  return (
    <section aria-labelledby={idTitulo} className="rounded-lg border border-primaria/30 bg-white p-4 text-sm shadow-sm">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <h2 id={idTitulo} ref={titulo} tabIndex={-1} className="flex items-center gap-2 text-base font-semibold text-texto outline-none focus-visible:ring-2 focus-visible:ring-primaria">
          <Building2 className="h-4 w-4 text-primaria" aria-hidden />Dados encontrados
        </h2>
        {consulta.fonte && <p className="text-xs text-texto-fraco">Fonte: {consulta.fonte}</p>}
      </div>
      <p className="mt-2 flex items-start gap-2 rounded-md border border-amber-200 bg-amber-50 px-3 py-2 text-[13px] text-amber-900">
        <AlertTriangle className="mt-0.5 h-3.5 w-3.5 shrink-0" aria-hidden />{AVISO_DADOS_PUBLICOS}
      </p>
      {consulta.mensagem && <p className="mt-2 text-[13px] text-texto-suave">{consulta.mensagem}</p>}

      {inscricoes.length > 0 ? (
        <fieldset className="mt-3">
          <legend className="rotulo">Inscrição estadual {inscricoes.length > 1 && <span className="font-normal text-texto-fraco">({inscricoes.length} encontradas)</span>}</legend>
          <div className="space-y-1.5">
            {inscricoes.map((i) => (
              <label key={`${i.numero}-${i.uf}`} className="flex min-w-0 items-center gap-2">
                <input type="radio" name={`${idTitulo}-ie`} checked={ie === i.numero} onChange={() => setIe(i.numero)} />
                <span className="numero break-all">{i.numero}</span>
                <span className="text-texto-fraco">· {i.uf || "UF não informada"} · {i.ativa ? "Ativa" : "Inativa"}</span>
              </label>
            ))}
            <label className="flex items-center gap-2 text-texto-suave">
              <input type="radio" name={`${idTitulo}-ie`} checked={ie === null} onChange={() => setIe(null)} />Não preencher a inscrição estadual
            </label>
          </div>
        </fieldset>
      ) : <p className="mt-3 text-[13px] text-texto-suave">Nenhuma inscrição estadual encontrada.</p>}

      <ul className="mt-3 divide-y divide-borda rounded-md border border-borda" aria-label="Campos encontrados">
        {linhas.map((l) => {
          const idDiferenca = `${idTitulo}-${l.campo}`;
          return (
            <li key={l.campo} className="grid gap-1 px-3 py-2 sm:grid-cols-[10rem_minmax(0,1fr)]">
              <p className="font-medium">{l.rotulo} <span className="text-xs font-normal text-texto-fraco">· {rotuloAbaCliente[l.aba]}</span></p>
              <div className="min-w-0 break-words">
                {l.situacao === "diferente" ? (
                  <>
                    <p id={idDiferenca} className="text-[13px]">
                      <span className="block text-texto-fraco">Atual: <span className="text-texto">{l.atual}</span></span>
                      <span className="block text-texto-fraco">Encontrado: <span className="text-texto">{l.novo}</span></span>
                    </p>
                    <label className="mt-1 inline-flex items-center gap-2 text-[13px] text-amber-900">
                      <input type="checkbox" checked={confirmados.has(l.campo)} aria-describedby={idDiferenca} onChange={(ev) => alternar(l.campo, ev.target.checked)} />
                      Substituir {l.rotulo === "UF" || l.rotulo === "CEP" ? l.rotulo : l.rotulo.toLowerCase()}
                    </label>
                  </>
                ) : (
                  <p className="text-[13px]">
                    <span className="text-texto">{l.novo}</span>
                    <span className={cn("ml-2 text-xs", l.situacao === "vazio" ? "text-emerald-700" : "text-texto-fraco")}>
                      {l.situacao === "vazio" ? "Será preenchido" : "Igual ao cadastro"}
                    </span>
                  </p>
                )}
              </div>
            </li>
          );
        })}
      </ul>
      <p className="mt-2 text-xs text-texto-fraco">Aplicar preenche só os campos vazios. Campos já preenchidos só mudam se você marcar &quot;Substituir&quot;.</p>
      <div className="mt-3 flex flex-wrap justify-end gap-2">
        <Botao variante="secundaria" tamanho="sm" onClick={aoDescartar}>Descartar</Botao>
        <Botao tamanho="sm" onClick={() => aoAplicar(aplicarConsulta(formulario, linhas, confirmados))}>Aplicar</Botao>
      </div>
    </section>
  );
}

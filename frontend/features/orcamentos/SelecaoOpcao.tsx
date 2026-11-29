"use client";
import { useState } from "react";
import { useMutation, useQueryClient } from "@tanstack/react-query";
import { Plus } from "lucide-react";
import { Aviso, Botao, Campo, Entrada, Modal, Selecao } from "@/components/ui";
import { catalogoService } from "@/services";
import { erroCampo, erroDaApi } from "@/lib/api";
import type { OpcaoCatalogo, TipoOpcaoOrcamento } from "@/types/api";

/** Valor de um campo ligado a uma lista gerenciável: a opção escolhida (id) e o texto gravado no item. */
export interface ValorOpcao { opcaoId: string; texto: string }

/**
 * Opções do select, na ordem da lista ativa. Mantém o valor que o item já tem e não está na lista:
 * a opção associada que foi inativada (valor = id, "(inativa)") ou o texto antigo sem opção (valor = o próprio texto, "(atual)").
 * Enquanto a lista ativa não carregou (`carregada = false`), a opção associada aparece só com o texto, sem "(inativa)".
 */
export function opcoesDoSelect(ativas: OpcaoCatalogo[], valor: ValorOpcao, carregada = true): { valor: string; rotulo: string }[] {
  const lista = ativas.map((o) => ({ valor: o.id, rotulo: o.nome }));
  if (valor.opcaoId && !ativas.some((o) => o.id === valor.opcaoId)) return [{ valor: valor.opcaoId, rotulo: carregada ? `${valor.texto} (inativa)` : valor.texto }, ...lista];
  if (!valor.opcaoId && valor.texto.trim()) return [{ valor: valor.texto, rotulo: `${valor.texto} (atual)` }, ...lista];
  return lista;
}

/** Valor do `<select>` para o estado do item (ver `opcoesDoSelect`). */
export const valorDoSelect = (valor: ValorOpcao) => valor.opcaoId || valor.texto;

/**
 * Select de cor da peça, cores da arte ou local de aplicação, com o botão "Cadastrar nova opção" ao lado
 * (um diálogo pequeno grava pelo POST /api/catalogo/opcoes e já seleciona a opção).
 */
export function SelecaoOpcao({ id, tipo, rotulo, ativas, carregada = true, valor, aoMudar, obrigatorio, erro, limite }: {
  id: string; tipo: TipoOpcaoOrcamento; rotulo: string; ativas: OpcaoCatalogo[]; carregada?: boolean; valor: ValorOpcao;
  aoMudar: (valor: ValorOpcao) => void; obrigatorio?: boolean; erro?: string; limite: number;
}) {
  const [cadastrando, setCadastrando] = useState(false);
  const opcoes = opcoesDoSelect(ativas, valor, carregada);
  function mudar(escolhido: string) {
    if (!escolhido) return aoMudar({ opcaoId: "", texto: "" });
    const ativa = ativas.find((o) => o.id === escolhido);
    if (ativa) return aoMudar({ opcaoId: ativa.id, texto: ativa.nome });
    // Valor que o item já tinha (opção inativa ou texto antigo): fica como está.
  }
  return <>
    <Campo rotulo={rotulo} htmlFor={id} obrigatorio={obrigatorio} erro={erro}>
      <div className="flex min-w-0 gap-2">
        <Selecao id={id} className="min-w-0 flex-1" value={valorDoSelect(valor)} invalido={!!erro} aria-describedby={erro ? `${id}-mensagem` : undefined} onChange={(ev) => mudar(ev.target.value)}>
          <option value="">{obrigatorio ? "Selecione" : "Não informado"}</option>
          {opcoes.map((o) => <option key={o.valor} value={o.valor}>{o.rotulo}</option>)}
        </Selecao>
        <Botao variante="secundaria" className="w-9 shrink-0 px-0" aria-label={`Cadastrar nova opção: ${rotulo}`} title="Cadastrar nova opção" onClick={() => setCadastrando(true)}><Plus className="h-4 w-4" /></Botao>
      </div>
    </Campo>
    <Modal aberto={cadastrando} aoFechar={() => setCadastrando(false)} titulo="Cadastrar nova opção" descricao={rotulo}>
      {cadastrando && <NovaOpcao tipo={tipo} limite={limite} aoCadastrar={(o) => { aoMudar({ opcaoId: o.id, texto: o.nome }); setCadastrando(false); }} />}
    </Modal>
  </>;
}

function NovaOpcao({ tipo, limite, aoCadastrar }: { tipo: TipoOpcaoOrcamento; limite: number; aoCadastrar: (o: OpcaoCatalogo) => void }) {
  const qc = useQueryClient();
  const [nome, setNome] = useState("");
  const salvar = useMutation({
    mutationFn: () => catalogoService.cadastrarOpcao({ tipo, nome }),
    onSuccess: (o) => {
      // A opção (nova ou a existente de mesmo nome) entra na lista já carregada e fica selecionada no item.
      qc.setQueryData<OpcaoCatalogo[]>(["catalogo", "opcoes-ativas"], (lista) => lista && !lista.some((x) => x.id === o.id) ? [...lista, o] : lista);
      void qc.invalidateQueries({ queryKey: ["catalogo", "opcoes-ativas"] });
      aoCadastrar(o);
    },
  });
  const erro = salvar.isError ? erroDaApi(salvar.error) : null;
  return <form className="space-y-4" onSubmit={(ev) => { ev.preventDefault(); ev.stopPropagation(); salvar.mutate(); }}>
    {erro && <Aviso tipo="erro">{erro.message}</Aviso>}
    <Campo rotulo="Nome da nova opção" htmlFor={`nova-opcao-${tipo}`} obrigatorio erro={erroCampo(erro, "nome")} ajuda="Fica disponível para os próximos orçamentos.">
      <Entrada id={`nova-opcao-${tipo}`} value={nome} maxLength={limite} required autoFocus onChange={(ev) => setNome(ev.target.value)} />
    </Campo>
    <div className="flex justify-end"><Botao type="submit" carregando={salvar.isPending} disabled={!nome.trim()}>Salvar opção</Botao></div>
  </form>;
}

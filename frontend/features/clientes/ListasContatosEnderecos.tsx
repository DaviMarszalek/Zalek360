"use client";
import { useEffect, useRef } from "react";
import { AlertTriangle, CheckCircle2, Loader2, Plus, Star, Trash2 } from "lucide-react";
import { Aviso, Botao, Campo, Entrada, Selecao } from "@/components/ui";
import { mascaraCep, mascaraTelefone } from "@/utils/formatos";
import { UFS } from "./consultaCnpj";
import { tiposEndereco, type ContatoForm, type EnderecoForm } from "./regrasListas";

/** O 1º item mantém os ids históricos (#email, #cep...) usados pelos testes Selenium/E2E; os demais ganham sufixo. */
export const idCampo = (base: string, indice: number) => (indice === 0 ? base : `${base}-${indice + 1}`);

type Erro = (campo: string) => string | undefined;

/** Foca o primeiro campo do item recém-adicionado. */
function useFocoNoNovo(quantidade: number, idPrimeiroCampo: (indice: number) => string) {
  const anterior = useRef(quantidade);
  useEffect(() => {
    if (quantidade > anterior.current) document.getElementById(idPrimeiroCampo(quantidade - 1))?.focus();
    anterior.current = quantidade;
  }, [quantidade, idPrimeiroCampo]);
}

function RodapeItem({ rotulo, indice, principal, unico, nomeGrupo, aoMarcar, aoRemover }: {
  rotulo: string; indice: number; principal: boolean; unico: boolean; nomeGrupo: string; aoMarcar: () => void; aoRemover: () => void;
}) {
  return (
    <div className="mt-3 flex flex-wrap items-center justify-between gap-2 border-t border-borda pt-3">
      <label className="inline-flex items-center gap-2 text-[13px] font-medium">
        <input type="radio" name={nomeGrupo} checked={principal} onChange={aoMarcar} aria-label={`${rotulo} ${indice + 1} principal`} />
        Principal
      </label>
      <Botao variante="fantasma" tamanho="sm" icone={<Trash2 className="h-3.5 w-3.5" aria-hidden />} onClick={aoRemover}
        aria-label={`${unico ? "Limpar" : "Remover"} ${rotulo.toLowerCase()} ${indice + 1}`}
        title={unico ? "Único item: os campos são limpos" : principal ? "O próximo item vira o principal" : undefined}>
        {unico ? "Limpar" : "Remover"}
      </Botao>
    </div>
  );
}

function Legenda({ rotulo, indice, principal }: { rotulo: string; indice: number; principal: boolean }) {
  return (
    <legend className="flex items-center gap-1.5 px-1 text-sm font-semibold">
      {rotulo} {indice + 1}
      {principal && <span className="inline-flex items-center gap-1 rounded-full bg-primaria-clara px-2 py-0.5 text-[11px] font-medium text-primaria">
        <Star className="h-3 w-3" aria-hidden />Principal</span>}
    </legend>
  );
}

export function ListaContatos({ contatos, pj, erro, aoAlterar, aoAdicionar, aoRemover, aoMarcarPrincipal }: {
  contatos: ContatoForm[]; pj: boolean; erro: Erro;
  aoAlterar: (indice: number, campo: keyof ContatoForm, valor: string) => void;
  aoAdicionar: () => void; aoRemover: (chave: string) => void; aoMarcarPrincipal: (chave: string) => void;
}) {
  useFocoNoNovo(contatos.length, (i) => idCampo("contato", i));
  return (
    <div className="space-y-4">
      {(erro("contatos") || erro("contato")) && <Aviso tipo="erro">{erro("contatos") ?? erro("contato")}</Aviso>}
      {contatos.map((c, i) => {
        const e = (campo: string) => erro(`contatos[${i}].${campo}`);
        return (
          <fieldset key={c.chave} className="min-w-0 rounded-lg border border-borda p-4">
            <Legenda rotulo="Contato" indice={i} principal={c.principal} />
            {erro(`contatos[${i}]`) && <Aviso tipo="erro" className="mb-3">{erro(`contatos[${i}]`)}</Aviso>}
            <div className="grid gap-4 md:grid-cols-2">
              <Campo rotulo="Nome do contato" htmlFor={idCampo("contato", i)} erro={e("nome")}>
                <Entrada id={idCampo("contato", i)} value={c.nome} onChange={(ev) => aoAlterar(i, "nome", ev.target.value)} maxLength={100} invalido={!!e("nome")} />
              </Campo>
              {pj ? <Campo rotulo="Cargo do contato" htmlFor={idCampo("cargo", i)} erro={e("cargo")}>
                <Entrada id={idCampo("cargo", i)} placeholder="Ex.: Compras" value={c.cargo} onChange={(ev) => aoAlterar(i, "cargo", ev.target.value)} maxLength={60} invalido={!!e("cargo")} />
              </Campo> : <div className="hidden md:block" />}
              <Campo rotulo="WhatsApp" htmlFor={idCampo("whatsapp", i)} erro={e("whatsApp")}>
                <Entrada id={idCampo("whatsapp", i)} className="numero" inputMode="tel" placeholder="(00) 00000-0000" value={c.whatsApp}
                  onChange={(ev) => aoAlterar(i, "whatsApp", mascaraTelefone(ev.target.value))} invalido={!!e("whatsApp")} />
              </Campo>
              <Campo rotulo="Telefone" htmlFor={idCampo("telefone", i)} erro={e("telefone")}>
                <Entrada id={idCampo("telefone", i)} className="numero" inputMode="tel" placeholder="(00) 0000-0000" value={c.telefone}
                  onChange={(ev) => aoAlterar(i, "telefone", mascaraTelefone(ev.target.value))} invalido={!!e("telefone")} />
              </Campo>
              <Campo rotulo="E-mail" htmlFor={idCampo("email", i)} erro={e("email")} className="md:col-span-2">
                <Entrada id={idCampo("email", i)} type="email" value={c.email} onChange={(ev) => aoAlterar(i, "email", ev.target.value)} maxLength={150} invalido={!!e("email")} />
              </Campo>
            </div>
            <RodapeItem rotulo="Contato" indice={i} principal={c.principal} unico={contatos.length === 1} nomeGrupo="contato-principal"
              aoMarcar={() => aoMarcarPrincipal(c.chave)} aoRemover={() => aoRemover(c.chave)} />
          </fieldset>
        );
      })}
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="text-xs text-texto-fraco">Informe pelo menos um meio de contato (WhatsApp, telefone ou e-mail) em algum contato.</p>
        <Botao variante="secundaria" tamanho="sm" icone={<Plus className="h-4 w-4" aria-hidden />} onClick={aoAdicionar}>Adicionar contato</Botao>
      </div>
    </div>
  );
}

export interface SituacaoCep { chave: string; buscando: boolean; falhou: boolean; naoEncontrado: boolean; preenchido: boolean }

export function ListaEnderecos({ enderecos, erro, cep, aoAlterar, aoDigitarCep, aoAdicionar, aoRemover, aoMarcarPrincipal }: {
  enderecos: EnderecoForm[]; erro: Erro; cep: SituacaoCep | null;
  aoAlterar: (indice: number, campo: keyof EnderecoForm, valor: string) => void; aoDigitarCep: (indice: number, valor: string) => void;
  aoAdicionar: () => void; aoRemover: (chave: string) => void; aoMarcarPrincipal: (chave: string) => void;
}) {
  useFocoNoNovo(enderecos.length, (i) => idCampo("tipoEndereco", i));
  return (
    <div className="space-y-4">
      {erro("enderecos") && <Aviso tipo="erro">{erro("enderecos")}</Aviso>}
      {enderecos.map((en, i) => {
        const e = (campo: string) => erro(`enderecos[${i}].${campo}`);
        const situacao = cep?.chave === en.chave ? cep : null;
        return (
          <fieldset key={en.chave} className="min-w-0 rounded-lg border border-borda p-4">
            <Legenda rotulo="Endereço" indice={i} principal={en.principal} />
            {erro(`enderecos[${i}]`) && <Aviso tipo="erro" className="mb-3">{erro(`enderecos[${i}]`)}</Aviso>}
            <div className="grid gap-4 md:grid-cols-6">
              <Campo rotulo="Tipo" htmlFor={idCampo("tipoEndereco", i)} erro={e("tipo")} className="md:col-span-2">
                <Selecao id={idCampo("tipoEndereco", i)} value={en.tipo} onChange={(ev) => aoAlterar(i, "tipo", ev.target.value)}>
                  {tiposEndereco.map((t) => <option key={t.valor} value={t.valor}>{t.rotulo}</option>)}
                </Selecao>
              </Campo>
              <Campo rotulo="Apelido (opcional)" htmlFor={idCampo("apelido", i)} erro={e("apelido")} className="md:col-span-4">
                <Entrada id={idCampo("apelido", i)} placeholder="Ex.: Depósito, Filial Centro" value={en.apelido} onChange={(ev) => aoAlterar(i, "apelido", ev.target.value)} maxLength={60} invalido={!!e("apelido")} />
              </Campo>
              <Campo rotulo="CEP" htmlFor={idCampo("cep", i)} erro={e("cep")} className="md:col-span-2"
                ajuda={e("cep") || !situacao ? undefined
                  : situacao.buscando ? <span className="inline-flex items-center gap-1"><Loader2 className="h-3 w-3 animate-spin" />Buscando endereço...</span>
                  : situacao.falhou ? <span className="inline-flex items-center gap-1 text-amber-700"><AlertTriangle className="h-3.5 w-3.5" />Não foi possível consultar o CEP agora. Preencha o endereço manualmente.</span>
                  : situacao.naoEncontrado ? <span className="inline-flex items-center gap-1 text-amber-700"><AlertTriangle className="h-3.5 w-3.5" />CEP não encontrado. Preencha o endereço manualmente.</span>
                  : situacao.preenchido ? <span className="inline-flex items-center gap-1 text-emerald-700"><CheckCircle2 className="h-3.5 w-3.5" />Endereço preenchido automaticamente.</span>
                  : undefined}>
                <Entrada id={idCampo("cep", i)} className="numero" inputMode="numeric" placeholder="00000-000" value={en.cep}
                  onChange={(ev) => aoDigitarCep(i, mascaraCep(ev.target.value))} invalido={!!e("cep")} />
              </Campo>
              <Campo rotulo="Logradouro" htmlFor={idCampo("logradouro", i)} erro={e("logradouro")} className="md:col-span-4">
                <Entrada id={idCampo("logradouro", i)} value={en.logradouro} onChange={(ev) => aoAlterar(i, "logradouro", ev.target.value)} maxLength={150} invalido={!!e("logradouro")} />
              </Campo>
              <Campo rotulo="Número" htmlFor={idCampo("numero", i)} erro={e("numero")} className="md:col-span-1">
                <Entrada id={idCampo("numero", i)} value={en.numero} onChange={(ev) => aoAlterar(i, "numero", ev.target.value)} maxLength={20} invalido={!!e("numero")} />
              </Campo>
              <Campo rotulo="Complemento" htmlFor={idCampo("complemento", i)} erro={e("complemento")} className="md:col-span-2">
                <Entrada id={idCampo("complemento", i)} value={en.complemento} onChange={(ev) => aoAlterar(i, "complemento", ev.target.value)} maxLength={100} invalido={!!e("complemento")} />
              </Campo>
              <Campo rotulo="Bairro" htmlFor={idCampo("bairro", i)} erro={e("bairro")} className="md:col-span-3">
                <Entrada id={idCampo("bairro", i)} value={en.bairro} onChange={(ev) => aoAlterar(i, "bairro", ev.target.value)} maxLength={100} invalido={!!e("bairro")} />
              </Campo>
              <Campo rotulo="Cidade" htmlFor={idCampo("cidade", i)} erro={e("cidade")} className="md:col-span-4">
                <Entrada id={idCampo("cidade", i)} value={en.cidade} onChange={(ev) => aoAlterar(i, "cidade", ev.target.value)} maxLength={100} invalido={!!e("cidade")} />
              </Campo>
              <Campo rotulo="UF" htmlFor={idCampo("uf", i)} erro={e("uf")} className="md:col-span-2">
                <Selecao id={idCampo("uf", i)} value={en.uf} onChange={(ev) => aoAlterar(i, "uf", ev.target.value)} invalido={!!e("uf")}>
                  <option value="">Selecione</option>{UFS.map((u) => <option key={u}>{u}</option>)}
                </Selecao>
              </Campo>
            </div>
            <RodapeItem rotulo="Endereço" indice={i} principal={en.principal} unico={enderecos.length === 1} nomeGrupo="endereco-principal"
              aoMarcar={() => aoMarcarPrincipal(en.chave)} aoRemover={() => aoRemover(en.chave)} />
          </fieldset>
        );
      })}
      <div className="flex justify-end">
        <Botao variante="secundaria" tamanho="sm" icone={<Plus className="h-4 w-4" aria-hidden />} onClick={aoAdicionar}>Adicionar endereço</Botao>
      </div>
    </div>
  );
}

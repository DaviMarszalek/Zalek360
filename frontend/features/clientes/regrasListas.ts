import { mascaraCep, somenteDigitos, telefone } from "@/utils/formatos";
import type { ClienteDetalhe, ClienteRequisicao, ContatoClienteRequisicao, EnderecoClienteRequisicao, TipoEnderecoCliente } from "@/types/api";

/** Item 1 — listas de contatos e endereços do formulário de cliente (estado local e regras puras). */

export interface ContatoForm { chave: string; id: string | null; nome: string; cargo: string; telefone: string; whatsApp: string; email: string; principal: boolean }
export interface EnderecoForm {
  chave: string; id: string | null; tipo: TipoEnderecoCliente; apelido: string; cep: string; logradouro: string; numero: string;
  complemento: string; bairro: string; cidade: string; uf: string; principal: boolean;
}

/** O tipo "Principal" (valor gravado) aparece como "Sede/Comercial" para não confundir com o endereço principal (rádio). */
export const tiposEndereco: { valor: TipoEnderecoCliente; rotulo: string }[] = [
  { valor: "Principal", rotulo: "Sede/Comercial" }, { valor: "Entrega", rotulo: "Entrega" }, { valor: "Cobranca", rotulo: "Cobrança" }, { valor: "Outro", rotulo: "Outro" },
];
export const rotuloTipoEndereco = Object.fromEntries(tiposEndereco.map((t) => [t.valor, t.rotulo])) as Record<TipoEnderecoCliente, string>;

let sequencia = 0;
const novaChave = () => `item-${++sequencia}`;

export const contatoVazio = (principal: boolean): ContatoForm =>
  ({ chave: novaChave(), id: null, nome: "", cargo: "", telefone: "", whatsApp: "", email: "", principal });
export const enderecoVazio = (principal: boolean): EnderecoForm => ({
  chave: novaChave(), id: null, tipo: principal ? "Principal" : "Entrega", apelido: "", cep: "", logradouro: "", numero: "",
  complemento: "", bairro: "", cidade: "", uf: "", principal,
});

const algum = (...valores: string[]) => valores.some((v) => v.trim() !== "");
/** Contato sem nenhum dado: não é enviado (no backend, item vazio é erro). */
export const contatoEstaVazio = (c: ContatoForm) => !algum(c.nome, c.cargo, c.telefone, c.whatsApp, c.email);
/** Endereço totalmente em branco (inclusive apelido): não é enviado. Só com apelido, o backend aponta o item. */
export const enderecoEstaVazio = (e: EnderecoForm) => !algum(e.apelido, e.cep, e.logradouro, e.numero, e.complemento, e.bairro, e.cidade, e.uf);

/** Garante exatamente um principal (o marcado; se nenhum, o primeiro). */
export function comUmPrincipal<T extends { principal: boolean }>(lista: T[]): T[] {
  const indice = Math.max(0, lista.findIndex((x) => x.principal));
  return lista.map((x, i) => (x.principal === (i === indice) ? x : { ...x, principal: i === indice }));
}

export function contatosIniciais(c?: ClienteDetalhe): ContatoForm[] {
  const lista: ContatoForm[] = c?.contatos?.length
    ? [...c.contatos].sort((a, b) => a.ordem - b.ordem).map((x) => ({
        chave: novaChave(), id: x.id, nome: x.nome ?? "", cargo: x.cargo ?? "", telefone: telefone(x.telefone), whatsApp: telefone(x.whatsApp),
        email: x.email ?? "", principal: x.principal,
      }))
    : c && algum(c.contatoNome ?? "", c.contatoCargo ?? "", c.telefone ?? "", c.whatsApp ?? "", c.email ?? "")
      ? [{ ...contatoVazio(true), nome: c.contatoNome ?? "", cargo: c.contatoCargo ?? "", telefone: telefone(c.telefone), whatsApp: telefone(c.whatsApp), email: c.email ?? "" }]
      : [contatoVazio(true)];
  return comUmPrincipal(lista);
}

export function enderecosIniciais(c?: ClienteDetalhe): EnderecoForm[] {
  const e = c?.endereco;
  const lista: EnderecoForm[] = c?.enderecos?.length
    ? [...c.enderecos].sort((a, b) => a.ordem - b.ordem).map((x) => ({
        chave: novaChave(), id: x.id, tipo: x.tipo, apelido: x.apelido ?? "", cep: mascaraCep(x.cep ?? ""), logradouro: x.logradouro ?? "",
        numero: x.numero ?? "", complemento: x.complemento ?? "", bairro: x.bairro ?? "", cidade: x.cidade ?? "", uf: x.uf ?? "", principal: x.principal,
      }))
    : e && algum(e.cep ?? "", e.logradouro ?? "", e.numero ?? "", e.complemento ?? "", e.bairro ?? "", e.cidade ?? "", e.uf ?? "")
      ? [{ ...enderecoVazio(true), cep: mascaraCep(e.cep ?? ""), logradouro: e.logradouro ?? "", numero: e.numero ?? "", complemento: e.complemento ?? "",
          bairro: e.bairro ?? "", cidade: e.cidade ?? "", uf: e.uf ?? "" }]
      : [enderecoVazio(true)];
  return comUmPrincipal(lista);
}

/**
 * Remove o item. Removendo o principal, o próximo (ou o anterior, se era o último) vira principal.
 * Com um único item, "remover" limpa o item: a lista nunca fica sem um principal na tela.
 */
export function removerItem<T extends { chave: string; principal: boolean }>(lista: T[], chave: string, vazio: (principal: boolean) => T): T[] {
  if (lista.length <= 1) return [vazio(true)];
  const indice = lista.findIndex((x) => x.chave === chave);
  if (indice < 0) return lista;
  const restante = lista.filter((x) => x.chave !== chave);
  if (!lista[indice].principal) return restante;
  const promovido = Math.min(indice, restante.length - 1);
  return restante.map((x, i) => ({ ...x, principal: i === promovido }));
}

export const marcarPrincipal = <T extends { chave: string; principal: boolean }>(lista: T[], chave: string): T[] =>
  lista.map((x) => ({ ...x, principal: x.chave === chave }));

/** Itens a enviar (sem os vazios) e, para cada item enviado, o índice dele na tela (para religar os erros). */
export function paraEnvio(contatos: ContatoForm[], enderecos: EnderecoForm[], pj: boolean) {
  const c = contatos.map((x, i) => ({ x, i })).filter(({ x }) => !contatoEstaVazio(x));
  const e = enderecos.map((x, i) => ({ x, i })).filter(({ x }) => !enderecoEstaVazio(x));
  const contatosEnvio: ContatoClienteRequisicao[] = comUmPrincipal(c.map(({ x }) => x)).map((x) => ({
    id: x.id, nome: x.nome.trim(), cargo: pj ? x.cargo.trim() : "", telefone: somenteDigitos(x.telefone), whatsApp: somenteDigitos(x.whatsApp),
    email: x.email.trim(), principal: x.principal,
  }));
  const enderecosEnvio: EnderecoClienteRequisicao[] = comUmPrincipal(e.map(({ x }) => x)).map((x) => ({
    id: x.id, tipo: x.tipo, apelido: x.apelido.trim(), cep: somenteDigitos(x.cep), logradouro: x.logradouro, numero: x.numero,
    complemento: x.complemento, bairro: x.bairro, cidade: x.cidade, uf: x.uf, principal: x.principal,
  }));
  return { contatos: contatosEnvio, enderecos: enderecosEnvio, indicesContatos: c.map(({ i }) => i), indicesEnderecos: e.map(({ i }) => i) };
}

/** Converte "contatos[k].campo" (índice enviado) em "contatos[i].campo" (índice na tela). */
export function religarErros(erros: Record<string, string[]>, indicesContatos: number[], indicesEnderecos: number[]): Record<string, string[]> {
  return Object.fromEntries(Object.entries(erros).map(([chave, msgs]) => {
    const m = /^(contatos|enderecos)\[(\d+)\](.*)$/.exec(chave);
    if (!m) return [chave, msgs];
    const indice = (m[1] === "contatos" ? indicesContatos : indicesEnderecos)[Number(m[2])];
    return [indice === undefined ? chave : `${m[1]}[${indice}]${m[3]}`, msgs];
  }));
}

/** Visão "plana" (campos do principal) para a consulta de CNPJ, que trabalha com um contato e um endereço. */
export function visaoPlana(f: ClienteRequisicao, contatos: ContatoForm[], enderecos: EnderecoForm[]): ClienteRequisicao {
  const c = contatos.find((x) => x.principal) ?? contatos[0];
  const e = enderecos.find((x) => x.principal) ?? enderecos[0];
  return {
    ...f, contatoNome: c?.nome ?? "", contatoCargo: c?.cargo ?? "", telefone: c?.telefone ?? "", whatsApp: c?.whatsApp ?? "", email: c?.email ?? "",
    cep: e?.cep ?? "", logradouro: e?.logradouro ?? "", numero: e?.numero ?? "", complemento: e?.complemento ?? "", bairro: e?.bairro ?? "",
    cidade: e?.cidade ?? "", uf: e?.uf ?? "",
  };
}

/** Grava de volta no contato e no endereço principais o que a consulta de CNPJ aplicou na visão plana. */
export function deVisaoPlana(plano: ClienteRequisicao, contatos: ContatoForm[], enderecos: EnderecoForm[]) {
  return {
    contatos: contatos.map((c) => (c.principal ? { ...c, telefone: plano.telefone, email: plano.email } : c)),
    enderecos: enderecos.map((e) => (e.principal ? {
      ...e, cep: plano.cep, logradouro: plano.logradouro, numero: plano.numero, complemento: plano.complemento, bairro: plano.bairro, cidade: plano.cidade, uf: plano.uf,
    } : e)),
  };
}

/** Resumo de uma linha para selects e listas: "Rua X, 10 – Centro – Joinville/SC". */
export function resumoEndereco(e: { logradouro: string | null; numero: string | null; bairro: string | null; cidade: string | null; uf: string | null; cep?: string | null }): string {
  const rua = [e.logradouro, e.numero].filter(Boolean).join(", ");
  const cidade = e.cidade ? `${e.cidade}${e.uf ? `/${e.uf}` : ""}` : e.uf ?? "";
  return [rua, e.bairro, cidade].filter(Boolean).join(" – ") || (e.cep ? `CEP ${mascaraCep(e.cep)}` : "Sem endereço");
}

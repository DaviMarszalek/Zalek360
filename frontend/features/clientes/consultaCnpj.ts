import { mascaraCep, mascaraTelefone, somenteDigitos } from "@/utils/formatos";
import type { ClienteRequisicao, ConsultaCnpj, InscricaoEstadual } from "@/types/api";

/** Regras puras da consulta de CNPJ no formulário de cliente (item 2): validação local, IE padrão e aplicação segura. */

export const UFS = ["AC","AL","AP","AM","BA","CE","DF","ES","GO","MA","MT","MS","MG","PA","PB","PR","PE","PI","RJ","RN","RS","RO","RR","SC","SP","SE","TO"];

export type AbaCliente = "identificacao" | "contato" | "endereco" | "observacoes";
export const rotuloAbaCliente: Record<AbaCliente, string> = { identificacao: "Identificação", contato: "Contato", endereco: "Endereço", observacoes: "Observações" };

export type CampoConsulta = "nomeRazaoSocial" | "nomeFantasia" | "inscricaoEstadual" | "telefone" | "email" |
  "cep" | "logradouro" | "numero" | "complemento" | "bairro" | "cidade" | "uf";

/** Rótulo, aba e tamanho máximo aceito pelo cadastro (valor maior não é aplicado). */
export const camposConsulta: { campo: CampoConsulta; rotulo: string; aba: AbaCliente; maximo: number }[] = [
  { campo: "nomeRazaoSocial", rotulo: "Razão social", aba: "identificacao", maximo: 150 },
  { campo: "nomeFantasia", rotulo: "Nome fantasia", aba: "identificacao", maximo: 100 },
  { campo: "inscricaoEstadual", rotulo: "Inscrição estadual", aba: "identificacao", maximo: 20 },
  { campo: "telefone", rotulo: "Telefone", aba: "contato", maximo: 15 },
  { campo: "email", rotulo: "E-mail", aba: "contato", maximo: 150 },
  { campo: "cep", rotulo: "CEP", aba: "endereco", maximo: 9 },
  { campo: "logradouro", rotulo: "Logradouro", aba: "endereco", maximo: 150 },
  { campo: "numero", rotulo: "Número", aba: "endereco", maximo: 20 },
  { campo: "complemento", rotulo: "Complemento", aba: "endereco", maximo: 100 },
  { campo: "bairro", rotulo: "Bairro", aba: "endereco", maximo: 100 },
  { campo: "cidade", rotulo: "Cidade", aba: "endereco", maximo: 100 },
  { campo: "uf", rotulo: "UF", aba: "endereco", maximo: 2 },
];

/** CNPJ com 14 dígitos e dígitos verificadores corretos (mesma regra do backend). */
export function cnpjValido(valor: string | null | undefined): boolean {
  const d = somenteDigitos(valor);
  if (d.length !== 14 || /^(\d)\1+$/.test(d)) return false;
  const dv = (base: string) => {
    const pesos = base.length === 12 ? [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2] : [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
    const resto = [...base].reduce((t, c, i) => t + Number(c) * pesos[i], 0) % 11;
    return resto < 2 ? 0 : 11 - resto;
  };
  return dv(d.slice(0, 12)) === Number(d[12]) && dv(d.slice(0, 13)) === Number(d[13]);
}

/** Ativas primeiro, mantendo a ordem recebida. */
export const ordenarInscricoes = (ies: InscricaoEstadual[]) => [...ies].sort((a, b) => Number(b.ativa) - Number(a.ativa));

/**
 * IE pré-selecionada: a ativa da UF do endereço; senão, a primeira ativa. Inativa nunca é pré-selecionada
 * (sem nenhuma ativa, nada é escolhido e o usuário decide).
 */
export function iePadrao(ies: InscricaoEstadual[], uf: string | null | undefined): string | null {
  const ativas = ordenarInscricoes(ies).filter((i) => i.ativa);
  const alvo = (uf ?? "").trim().toUpperCase();
  return (ativas.find((i) => alvo && i.uf.toUpperCase() === alvo) ?? ativas[0])?.numero ?? null;
}

const normalizar = (v: string) => v.normalize("NFD").replace(/[̀-ͯ]/g, "").replace(/\s+/g, " ").trim().toLowerCase();
const comparavel = (campo: CampoConsulta, v: string) => (campo === "telefone" || campo === "cep" ? somenteDigitos(v) : normalizar(v));

/** Valor já no formato do formulário; null quando ausente ou impossível de salvar (o campo fica de fora). */
function valorParaFormulario(campo: CampoConsulta, consulta: ConsultaCnpj, ie: string | null): string | null {
  const e = consulta.endereco;
  const bruto: Record<CampoConsulta, string | null | undefined> = {
    nomeRazaoSocial: consulta.razaoSocial, nomeFantasia: consulta.nomeFantasia, inscricaoEstadual: ie,
    telefone: consulta.telefone, email: consulta.email, cep: e?.cep, logradouro: e?.logradouro, numero: e?.numero,
    complemento: e?.complemento, bairro: e?.bairro, cidade: e?.cidade, uf: e?.uf,
  };
  const valor = bruto[campo]?.trim();
  if (!valor) return null;
  if (campo === "telefone") { const d = somenteDigitos(valor); return d.length === 10 || d.length === 11 ? mascaraTelefone(d) : null; }
  if (campo === "cep") { const d = somenteDigitos(valor); return d.length === 8 ? mascaraCep(d) : null; }
  if (campo === "uf") { const uf = valor.toUpperCase(); return UFS.includes(uf) ? uf : null; }
  const maximo = camposConsulta.find((c) => c.campo === campo)!.maximo;
  return valor.length <= maximo ? valor : null;
}

export type SituacaoLinha = "vazio" | "igual" | "diferente";
export interface LinhaConsulta { campo: CampoConsulta; rotulo: string; aba: AbaCliente; atual: string; novo: string; situacao: SituacaoLinha }

/** Compara o que veio da consulta com o formulário. Campos sem valor encontrado não aparecem. */
export function linhasConsulta(f: ClienteRequisicao, consulta: ConsultaCnpj, ie: string | null): LinhaConsulta[] {
  return camposConsulta.flatMap(({ campo, rotulo, aba }) => {
    const novo = valorParaFormulario(campo, consulta, ie);
    if (novo === null) return [];
    const atual = (f[campo] ?? "").toString();
    const situacao: SituacaoLinha = !atual.trim() ? "vazio" : comparavel(campo, atual) === comparavel(campo, novo) ? "igual" : "diferente";
    return [{ campo, rotulo, aba, atual, novo, situacao }];
  });
}

/** Aplica só os campos vazios e os diferentes que o usuário confirmou. Nunca sobrescreve sem confirmação. */
export function aplicarConsulta(f: ClienteRequisicao, linhas: LinhaConsulta[], confirmados: ReadonlySet<CampoConsulta>) {
  const aplicadas = linhas.filter((l) => l.situacao === "vazio" || (l.situacao === "diferente" && confirmados.has(l.campo)));
  const novo = { ...f };
  for (const l of aplicadas) novo[l.campo] = l.novo;
  const porAba = aplicadas.reduce<Partial<Record<AbaCliente, number>>>((t, l) => ({ ...t, [l.aba]: (t[l.aba] ?? 0) + 1 }), {});
  return { formulario: novo, campos: aplicadas.map((l) => l.campo), porAba };
}

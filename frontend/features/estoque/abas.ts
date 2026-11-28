export type AbaEstoque = "materias-primas" | "produtos" | "compras" | "movimentacoes" | "repor";

export const abasEstoque: { id: AbaEstoque; rotulo: string }[] = [
  { id: "materias-primas", rotulo: "Matérias-primas" },
  { id: "produtos", rotulo: "Produtos e fichas técnicas" },
  { id: "compras", rotulo: "Compras e entradas" },
  { id: "movimentacoes", rotulo: "Movimentações" },
  { id: "repor", rotulo: "Repor estoque" },
];

export const abaPadraoEstoque: AbaEstoque = "materias-primas";

/**
 * Aba ativa a partir da URL. Valor desconhecido cai no padrão. Links antigos (`?filtro=reposicao`, usado pelo
 * dashboard e por favoritos) continuam abrindo a lista de reposição.
 */
export function abaEstoqueDaUrl(aba: string | null | undefined, filtro?: string | null): AbaEstoque {
  const valida = abasEstoque.find((a) => a.id === aba);
  if (valida) return valida.id;
  if (!aba && filtro === "reposicao") return "repor";
  return abaPadraoEstoque;
}

/** Endereço da tela para a aba; a padrão fica sem parâmetro. */
export function urlDaAbaEstoque(aba: AbaEstoque): string {
  return aba === abaPadraoEstoque ? "/estoque" : `/estoque?aba=${aba}`;
}

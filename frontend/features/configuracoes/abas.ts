export type AbaConfiguracoes = "opcoes" | "modelos" | "empresa";

export const abasConfiguracoes: { id: AbaConfiguracoes; rotulo: string }[] = [
  { id: "opcoes", rotulo: "Opções" },
  { id: "modelos", rotulo: "Modelos de mensagem" },
  { id: "empresa", rotulo: "Dados da empresa" },
];

export const abaPadraoConfiguracoes: AbaConfiguracoes = "opcoes";

/** Aba ativa a partir de `?aba=`; valor desconhecido cai em Opções. */
export function abaConfiguracoesDaUrl(aba: string | null | undefined): AbaConfiguracoes {
  return abasConfiguracoes.find((a) => a.id === aba)?.id ?? abaPadraoConfiguracoes;
}

/** Endereço da tela para a aba; a padrão fica sem parâmetro. */
export function urlDaAbaConfiguracoes(aba: AbaConfiguracoes): string {
  return aba === abaPadraoConfiguracoes ? "/configuracoes" : `/configuracoes?aba=${aba}`;
}

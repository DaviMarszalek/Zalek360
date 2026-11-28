import { data } from "@/utils/formatos";

/** Mesmo limite da API (`Pedido.TamanhoMaximoNumeroNotaFiscal`). */
export const TAMANHO_MAXIMO_NUMERO_NF = 20;

export interface CamposNotaFiscal { numero: string; dataEmissao: string }

/**
 * Validação local dos campos opcionais da etapa "Nota fiscal emitida", espelhando a API:
 * número com até 20 caracteres e data de emissão (AAAA-MM-DD) não posterior a hoje no fuso da empresa.
 */
export function errosNotaFiscal({ numero, dataEmissao }: CamposNotaFiscal, hoje: string): { numero?: string; dataEmissao?: string } {
  const erros: { numero?: string; dataEmissao?: string } = {};
  if (numero.trim().length > TAMANHO_MAXIMO_NUMERO_NF) erros.numero = `Use no máximo ${TAMANHO_MAXIMO_NUMERO_NF} caracteres.`;
  if (dataEmissao && dataEmissao > hoje) erros.dataEmissao = "Informe uma data até hoje.";
  return erros;
}

/** Corpo enviado à API: campos vazios viram `null` (a NF pode ser registrada sem número e sem data). */
export function requisicaoNotaFiscal({ numero, dataEmissao }: CamposNotaFiscal) {
  return { numeroNotaFiscal: numero.trim() || null, dataEmissaoNotaFiscal: dataEmissao || null };
}

/** "NF 123 emitida em 27/11/2026", "NF 123 emitida", "Nota fiscal emitida em 27/11/2026" ou "Nota fiscal emitida" (igual ao histórico). */
export function descricaoNotaFiscal(numero?: string | null, dataEmissao?: string | null): string {
  return (numero ? `NF ${numero} emitida` : "Nota fiscal emitida") + (dataEmissao ? ` em ${data(dataEmissao)}` : "");
}

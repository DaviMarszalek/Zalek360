import { describe, expect, it } from "vitest";
import { abaConfiguracoesDaUrl, urlDaAbaConfiguracoes } from "./abas";

describe("abas de Configurações", () => {
  it.each([[null, "opcoes"], ["", "opcoes"], ["opcoes", "opcoes"], ["modelos", "modelos"], ["empresa", "empresa"], ["nao-existe", "opcoes"]] as const)(
    "?aba=%s abre %s", (aba, esperada) => expect(abaConfiguracoesDaUrl(aba)).toBe(esperada));

  it("a aba padrão fica sem parâmetro na URL", () => {
    expect(urlDaAbaConfiguracoes("opcoes")).toBe("/configuracoes");
    expect(urlDaAbaConfiguracoes("empresa")).toBe("/configuracoes?aba=empresa");
  });
});

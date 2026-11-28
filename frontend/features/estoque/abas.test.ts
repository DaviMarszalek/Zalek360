import { describe, expect, it } from "vitest";
import { abaEstoqueDaUrl, abasEstoque, urlDaAbaEstoque } from "./abas";

describe("abas do estoque", () => {
  it("usa Matérias-primas como padrão e para valores desconhecidos", () => {
    expect(abaEstoqueDaUrl(null)).toBe("materias-primas");
    expect(abaEstoqueDaUrl("")).toBe("materias-primas");
    expect(abaEstoqueDaUrl("inexistente")).toBe("materias-primas");
    expect(abaEstoqueDaUrl("REPOR")).toBe("materias-primas");
  });

  it("aceita todas as abas conhecidas, na ordem da tela", () => {
    expect(abasEstoque.map((a) => a.id)).toEqual(["materias-primas", "produtos", "compras", "movimentacoes", "repor"]);
    for (const { id } of abasEstoque) expect(abaEstoqueDaUrl(id)).toBe(id);
  });

  it("mantém o link antigo ?filtro=reposicao abrindo Repor estoque, sem passar por cima de ?aba", () => {
    expect(abaEstoqueDaUrl(null, "reposicao")).toBe("repor");
    expect(abaEstoqueDaUrl(null, "abaixo")).toBe("materias-primas");
    expect(abaEstoqueDaUrl("compras", "reposicao")).toBe("compras");
  });

  it("monta a URL sem parâmetro para a aba padrão", () => {
    expect(urlDaAbaEstoque("materias-primas")).toBe("/estoque");
    expect(urlDaAbaEstoque("movimentacoes")).toBe("/estoque?aba=movimentacoes");
  });
});

import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { Estoque } from "./Estoque";
import type { MateriaPrima } from "@/types/api";

const mocks = vi.hoisted(() => ({ params: new URLSearchParams(), replace: vi.fn() }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push: vi.fn(), replace: mocks.replace }),
  useSearchParams: () => mocks.params,
}));

const material = (id: string, nome: string, extra: Partial<MateriaPrima> = {}): MateriaPrima => ({
  id, nome, unidade: "un", quantidadeDisponivel: 3, estoqueMinimo: 5, quantidadeAReceber: 0, quantidadeReservada: 0, ativo: true,
  saldoDisponivel: 3, quantidadePendente: 0, noMinimo: true, faltaComprar: 2, abaixoDoMinimo: true, quantidadeSugerida: 2, ...extra,
});

const servico = vi.hoisted(() => ({
  materias: vi.fn(), pendencias: vi.fn(), compras: vi.fn(), fichas: vi.fn(), listarMovimentos: vi.fn(), movimentos: vi.fn(),
}));
vi.mock("@/services", () => ({ estoqueService: servico }));

function renderizar() {
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(<QueryClientProvider client={qc}><Estoque /></QueryClientProvider>);
}

beforeEach(() => {
  servico.materias.mockResolvedValue([material("m1", "Tecido"), material("m2", "Linha", { quantidadeSugerida: 0, faltaComprar: 0, abaixoDoMinimo: false, noMinimo: false })]);
  servico.pendencias.mockResolvedValue([]);
  servico.compras.mockResolvedValue([]);
  servico.fichas.mockResolvedValue([]);
  servico.listarMovimentos.mockResolvedValue({ itens: [], total: 0, pagina: 1, tamanhoPagina: 20, totalPaginas: 1 });
});
afterEach(() => { cleanup(); vi.clearAllMocks(); mocks.params = new URLSearchParams(); });

describe("Estoque em abas", () => {
  it("abre Matérias-primas por padrão, mostra a contagem de reposição e só consulta a lista de materiais", async () => {
    renderizar();
    expect(await screen.findByText("Tecido")).toBeTruthy();
    const abas = screen.getAllByRole("tab").map((a) => a.textContent);
    expect(abas).toEqual(["Matérias-primas", "Produtos e fichas técnicas", "Compras e entradas", "Movimentações", "Repor estoque1"]);
    expect(screen.getByRole("tab", { name: "Matérias-primas" }).getAttribute("aria-selected")).toBe("true");
    expect(screen.getByRole("tabpanel", { name: "Matérias-primas" })).toBeTruthy();
    expect(servico.pendencias).not.toHaveBeenCalled();
    expect(servico.compras).not.toHaveBeenCalled();
    expect(servico.fichas).not.toHaveBeenCalled();
    expect(servico.listarMovimentos).not.toHaveBeenCalled();
  });

  it("muda a aba pela URL, também com o teclado", async () => {
    renderizar();
    await screen.findByText("Tecido");
    fireEvent.click(screen.getByRole("tab", { name: /^Movimentações/ }));
    expect(mocks.replace).toHaveBeenLastCalledWith("/estoque?aba=movimentacoes", { scroll: false });
    fireEvent.keyDown(screen.getByRole("tab", { name: "Matérias-primas" }), { key: "End" });
    expect(mocks.replace).toHaveBeenLastCalledWith("/estoque?aba=repor", { scroll: false });
  });

  it("na aba Repor estoque carrega as pendências e lista só o que precisa de reposição", async () => {
    mocks.params = new URLSearchParams("aba=repor");
    renderizar();
    expect(await screen.findByText("Nenhuma pendência de materiais.")).toBeTruthy();
    expect(await screen.findByText("Tecido")).toBeTruthy();
    expect(screen.queryByText("Linha")).toBeNull();
    expect(servico.compras).not.toHaveBeenCalled();
  });

  it("link antigo ?filtro=reposicao abre Repor estoque e aba desconhecida cai no padrão", async () => {
    mocks.params = new URLSearchParams("filtro=reposicao");
    renderizar();
    expect(screen.getByRole("tab", { name: /^Repor estoque/ }).getAttribute("aria-selected")).toBe("true");
    cleanup();
    mocks.params = new URLSearchParams("aba=qualquer");
    renderizar();
    expect(screen.getByRole("tab", { name: "Matérias-primas" }).getAttribute("aria-selected")).toBe("true");
  });

  it("mostra erro com nova tentativa na aba de compras", async () => {
    mocks.params = new URLSearchParams("aba=compras");
    servico.compras.mockRejectedValueOnce(new Error("falhou"));
    renderizar();
    expect(await screen.findByText("Não foi possível carregar os dados.")).toBeTruthy();
    servico.compras.mockResolvedValueOnce([]);
    fireEvent.click(screen.getByRole("button", { name: "Tentar novamente" }));
    expect(await screen.findByText("Nenhuma compra a caminho")).toBeTruthy();
    expect(servico.pendencias).not.toHaveBeenCalled();
  });
});

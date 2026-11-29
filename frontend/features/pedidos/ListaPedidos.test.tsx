import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { ListaPedidos } from "./ListaPedidos";

const mocks = vi.hoisted(() => ({ params: new URLSearchParams(), replace: vi.fn(), listar: vi.fn() }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push: vi.fn(), replace: mocks.replace }),
  useSearchParams: () => mocks.params,
}));
vi.mock("@/hooks", () => ({ useDebounce: (v: unknown) => v, useResponsaveis: () => ({ data: [], isError: false }) }));
vi.mock("@/services", () => ({ pedidosService: { listar: mocks.listar }, clientesService: { obter: vi.fn(), listar: vi.fn() } }));

const vazio = { itens: [], total: 0, pagina: 1, tamanhoPagina: 20, totalPaginas: 1, contagemPorSituacao: { Todos: 0 } };
const qc = () => new QueryClient({ defaultOptions: { queries: { retry: false } } });

beforeEach(() => { mocks.listar.mockResolvedValue(vazio); });
afterEach(() => { cleanup(); vi.clearAllMocks(); mocks.params = new URLSearchParams(); });

describe("ListaPedidos — filtros sincronizados com a URL", () => {
  it("abre filtrada pelo link do dashboard e limpa ao navegar para /pedidos (menu)", async () => {
    mocks.params = new URLSearchParams("comPendencia=true&periodo=todos");
    const cliente = qc();
    const { rerender } = render(<QueryClientProvider client={cliente}><ListaPedidos /></QueryClientProvider>);
    const filtro = screen.getByRole("checkbox", { name: "Com pendência" }) as HTMLInputElement;
    expect(filtro.checked).toBe(true);
    await waitFor(() => expect(mocks.listar).toHaveBeenLastCalledWith(expect.objectContaining({ comPendencia: true })));

    mocks.params = new URLSearchParams();
    rerender(<QueryClientProvider client={cliente}><ListaPedidos /></QueryClientProvider>);
    expect((screen.getByRole("checkbox", { name: "Com pendência" }) as HTMLInputElement).checked).toBe(false);
    await waitFor(() => expect(mocks.listar).toHaveBeenLastCalledWith(expect.objectContaining({ comPendencia: undefined })));
  });

  it("marcar o filtro grava a URL sem apagar a pesquisa digitada", async () => {
    const cliente = qc();
    const { rerender } = render(<QueryClientProvider client={cliente}><ListaPedidos /></QueryClientProvider>);
    fireEvent.change(screen.getByRole("textbox", { name: "Pesquisar pedidos" }), { target: { value: "Maria" } });
    fireEvent.click(screen.getByRole("checkbox", { name: "Com pendência" }));
    expect(mocks.replace).toHaveBeenLastCalledWith("/pedidos?comPendencia=true", { scroll: false });

    mocks.params = new URLSearchParams("comPendencia=true");   // a URL que a própria tela gravou
    rerender(<QueryClientProvider client={cliente}><ListaPedidos /></QueryClientProvider>);
    expect((screen.getByRole("textbox", { name: "Pesquisar pedidos" }) as HTMLInputElement).value).toBe("Maria");
    expect((screen.getByRole("checkbox", { name: "Com pendência" }) as HTMLInputElement).checked).toBe(true);
  });

  it("mostra a aba Nota fiscal emitida entre Pronto e Entregue", () => {
    render(<QueryClientProvider client={qc()}><ListaPedidos /></QueryClientProvider>);
    const abas = screen.getAllByRole("tab").map((a) => (a.textContent ?? "").replace(/\d+$/, ""));
    expect(abas).toEqual(["Todos", "Aberto", "Em produção", "Pronto", "Nota fiscal emitida", "Entregue", "Cancelado"]);
  });
});

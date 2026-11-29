import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it, vi } from "vitest";
import { EmpresaDoOrcamento } from "./EmpresaDoOrcamento";
import type { EmpresaPublica } from "@/types/api";

const mocks = vi.hoisted(() => ({ perfil: "Administrador", obter: vi.fn() }));
vi.mock("@/hooks", () => ({ useUsuarioAtual: () => ({ data: { id: "u1", nome: "Usuário", perfil: mocks.perfil } }) }));
vi.mock("@/services", () => ({ empresaService: { obter: mocks.obter }, anexosService: { url: (id: string) => `/api/anexos/${id}/download?inline=true` } }));

const empresa = (extra: Partial<EmpresaPublica> = {}): EmpresaPublica => ({
  nomeFantasia: "Zalek Personalizados", razaoSocial: null, cnpj: "38221907000153", inscricaoEstadual: null, endereco: null,
  telefone: "4733334444", whatsApp: "47999887766", email: "contato@example.test", site: null, logoAnexoId: null, configurado: false, ...extra,
});

function renderizar() {
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(<QueryClientProvider client={qc}><EmpresaDoOrcamento /></QueryClientProvider>);
}

afterEach(() => { cleanup(); vi.clearAllMocks(); });

describe("Empresa no detalhe do orçamento", () => {
  it("mostra nome, CNPJ e contato como no PDF", async () => {
    mocks.perfil = "Gestor"; mocks.obter.mockResolvedValue(empresa({ configurado: true }));
    renderizar();
    const secao = await screen.findByRole("region", { name: "Dados da empresa" });
    expect(secao.textContent).toContain("Zalek Personalizados");
    expect(secao.textContent).toContain("CNPJ 38.221.907/0001-53");
    expect(secao.textContent).toContain("Tel. (47) 3333-4444 · WhatsApp (47) 99988-7766 · contato@example.test");
  });

  it("Administrador vê o aviso para configurar, com link para Configurações › Dados da empresa", async () => {
    mocks.perfil = "Administrador"; mocks.obter.mockResolvedValue(empresa());
    renderizar();
    expect(await screen.findByText("Configure os dados da empresa")).toBeTruthy();
    expect(screen.getByRole("link", { name: /Dados da empresa/ }).getAttribute("href")).toBe("/configuracoes?aba=empresa");
  });

  it("Gestor não vê o aviso, mesmo sem dados configurados", async () => {
    mocks.perfil = "Gestor"; mocks.obter.mockResolvedValue(empresa());
    renderizar();
    expect(await screen.findByRole("region", { name: "Dados da empresa" })).toBeTruthy();
    expect(screen.queryByText("Configure os dados da empresa")).toBeNull();
  });

  it("Administrador não vê o aviso quando os dados já estão configurados", async () => {
    mocks.perfil = "Administrador"; mocks.obter.mockResolvedValue(empresa({ configurado: true }));
    renderizar();
    expect(await screen.findByRole("region", { name: "Dados da empresa" })).toBeTruthy();
    expect(screen.queryByText("Configure os dados da empresa")).toBeNull();
  });
});

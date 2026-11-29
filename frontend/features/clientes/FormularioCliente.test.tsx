import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { FormularioCliente } from "./FormularioCliente";
import type { ConsultaCnpj, VerificacaoDocumento } from "@/types/api";

const mocks = vi.hoisted(() => ({
  verificarDocumento: vi.fn(),
  consultarCnpj: vi.fn(),
  consultarCep: vi.fn(),
}));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ push: vi.fn(), back: vi.fn() }),
  useSearchParams: () => new URLSearchParams(),
}));
vi.mock("@/hooks", () => ({ useUsuarioAtual: () => ({ data: { id: "u1", perfil: "Gestor", nome: "Gestão" } }) }));
vi.mock("@/services", () => ({
  clientesService: { verificarDocumento: mocks.verificarDocumento, consultarCnpj: mocks.consultarCnpj, criar: vi.fn(), atualizar: vi.fn() },
  cepService: { consultar: mocks.consultarCep },
}));

const CNPJ = "19131243000197";
const disponivel: VerificacaoDocumento = { valido: true, disponivel: true, mensagem: "CNPJ disponível.", clienteExistente: null };
const encontrado: ConsultaCnpj = {
  encontrado: true, fonte: "BrasilAPI + CNPJá", razaoSocial: "OPEN KNOWLEDGE BRASIL", nomeFantasia: "REDE PELO CONHECIMENTO LIVRE",
  telefone: "1123851939", email: "contato@example.org",
  endereco: { cep: "01311902", logradouro: "AVENIDA PAULISTA", numero: "37", complemento: null, bairro: "BELA VISTA", cidade: "SAO PAULO", uf: "SP" },
  inscricoesEstaduais: [{ numero: "111", uf: "RJ", ativa: true }, { numero: "222", uf: "SP", ativa: false }, { numero: "333", uf: "SP", ativa: true }],
  mensagem: null,
};

function montar() {
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(<QueryClientProvider client={qc}><FormularioCliente /></QueryClientProvider>);
  return userEvent.setup();
}
const campoCnpj = () => screen.getByRole("textbox", { name: /^CNPJ/ });
const campoRazao = () => screen.getByRole("textbox", { name: /^Razão social/ });
async function digitarCnpjESair(user: ReturnType<typeof userEvent.setup>, cnpj = CNPJ) {
  await user.type(campoCnpj(), cnpj);
  await user.tab();
}
const painel = () => screen.findByRole("region", { name: "Dados encontrados" }, { timeout: 10_000 });

beforeEach(() => {
  mocks.verificarDocumento.mockResolvedValue(disponivel);
  mocks.consultarCnpj.mockResolvedValue(encontrado);
  mocks.consultarCep.mockResolvedValue(null);
});
afterEach(() => { cleanup(); vi.clearAllMocks(); });

describe("FormularioCliente — consulta de CNPJ", { timeout: 30_000 }, () => {
  it("ao sair do campo consulta uma vez, mostra fonte e aviso e aplica só os campos vazios sem trocar de aba", async () => {
    const user = montar();
    await user.type(campoRazao(), "Razão digitada");
    await digitarCnpjESair(user);
    const regiao = await painel();

    expect(within(regiao).getByText("Fonte: BrasilAPI + CNPJá")).toBeTruthy();
    expect(within(regiao).getByText("Dados públicos da Receita/provedores podem estar desatualizados; confira antes de salvar.")).toBeTruthy();
    expect(mocks.consultarCnpj).toHaveBeenCalledTimes(1);
    expect(mocks.consultarCnpj).toHaveBeenCalledWith(CNPJ);
    expect(within(regiao).getByText(/Atual:/).textContent).toContain("Razão digitada");

    await user.click(within(regiao).getByRole("button", { name: "Aplicar" }));

    expect(screen.queryByRole("region", { name: "Dados encontrados" })).toBeNull();
    expect((campoRazao() as HTMLInputElement).value).toBe("Razão digitada");
    expect((screen.getByRole("textbox", { name: "Nome fantasia" }) as HTMLInputElement).value).toBe("REDE PELO CONHECIMENTO LIVRE");
    expect((screen.getByRole("textbox", { name: "Inscrição estadual" }) as HTMLInputElement).value).toBe("333");
    expect(screen.getByRole("tab", { name: /Identificação/ }).getAttribute("aria-selected")).toBe("true");
    expect(screen.getByRole("tab", { name: /Endereço/ }).textContent).toContain("+6");
    expect(screen.getByTestId("status-consulta-cnpj").textContent).toContain("Endereço (6)");
    expect(document.activeElement).toBe(screen.getByTestId("status-consulta-cnpj"));

    await user.click(screen.getByRole("tab", { name: /Endereço/ }));
    expect((screen.getByRole("textbox", { name: "CEP" }) as HTMLInputElement).value).toBe("01311-902");
    expect((screen.getByRole("combobox", { name: /^UF/ }) as HTMLSelectElement).value).toBe("SP");
    expect(mocks.consultarCep).not.toHaveBeenCalled(); // CEP aplicado não dispara o ViaCEP
  });

  it("campo preenchido só é substituído com confirmação explícita", async () => {
    const user = montar();
    await user.type(campoRazao(), "Razão digitada");
    await digitarCnpjESair(user);
    const regiao = await painel();

    const substituir = within(regiao).getByRole("checkbox", { name: "Substituir razão social" }) as HTMLInputElement;
    expect(substituir.checked).toBe(false);
    await user.click(substituir);
    await user.click(within(regiao).getByRole("button", { name: "Aplicar" }));

    expect((campoRazao() as HTMLInputElement).value).toBe("OPEN KNOWLEDGE BRASIL");
  });

  it("várias IEs: ativas primeiro e pré-seleção da ativa da UF do endereço", async () => {
    const user = montar();
    await digitarCnpjESair(user);
    const regiao = await painel();

    const opcoes = within(regiao).getAllByRole("radio") as HTMLInputElement[];
    expect(opcoes.map((o) => o.closest("label")!.textContent)).toEqual([
      expect.stringContaining("111"), expect.stringContaining("333"), expect.stringContaining("222"), "Não preencher a inscrição estadual",
    ]);
    expect(opcoes[1].checked).toBe(true);
    await user.click(opcoes[0]);
    await user.click(within(regiao).getByRole("button", { name: "Aplicar" }));
    expect((screen.getByRole("textbox", { name: "Inscrição estadual" }) as HTMLInputElement).value).toBe("111");
  });

  it("não encontrado: mensagem discreta da API, sem painel e sem bloquear o cadastro", async () => {
    mocks.consultarCnpj.mockResolvedValue({ ...encontrado, encontrado: false, fonte: null, razaoSocial: null, inscricoesEstaduais: [],
      mensagem: "CNPJ não encontrado nas bases públicas. Preencha os dados manualmente." });
    const user = montar();
    await digitarCnpjESair(user);

    await waitFor(() => expect(screen.getByTestId("status-consulta-cnpj").textContent).toBe("CNPJ não encontrado nas bases públicas. Preencha os dados manualmente."));
    expect(screen.queryByRole("region", { name: "Dados encontrados" })).toBeNull();
    expect(screen.queryByRole("alert")).toBeNull();

    // Sair do campo de novo não repete; o botão tenta outra vez.
    await user.click(campoCnpj()); await user.tab();
    expect(mocks.consultarCnpj).toHaveBeenCalledTimes(1);
    await user.click(screen.getByRole("button", { name: "Buscar dados do CNPJ" }));
    await waitFor(() => expect(mocks.consultarCnpj).toHaveBeenCalledTimes(2));
  });

  it("CNPJ inválido não chama a consulta e o botão fica desabilitado", async () => {
    const user = montar();
    await digitarCnpjESair(user, "19131243000198");

    await waitFor(() => expect(mocks.verificarDocumento).toHaveBeenCalled());
    expect(mocks.consultarCnpj).not.toHaveBeenCalled();
    expect((screen.getByRole("button", { name: "Buscar dados do CNPJ" }) as HTMLButtonElement).disabled).toBe(true);
  });

  it("CNPJ já cadastrado: aviso de duplicidade e nenhuma consulta", async () => {
    mocks.verificarDocumento.mockResolvedValue({ valido: true, disponivel: false, mensagem: "Já cadastrado.",
      clienteExistente: { id: "c1", nome: "Cliente existente", tipoPessoa: "PessoaJuridica", documento: CNPJ, cidade: null, ultimoOrcamentoNumero: null } });
    const user = montar();
    await digitarCnpjESair(user);

    expect(await screen.findByText("Este CNPJ já está cadastrado")).toBeTruthy();
    expect(mocks.consultarCnpj).not.toHaveBeenCalled();
    expect(screen.queryByRole("region", { name: "Dados encontrados" })).toBeNull();
  });

  it("sair do campo e clicar no botão fazem uma única consulta e o foco vai para o painel", async () => {
    const user = montar();
    await user.type(campoCnpj(), CNPJ);
    await user.click(screen.getByRole("button", { name: "Buscar dados do CNPJ" }));
    const regiao = await painel();

    expect(mocks.consultarCnpj).toHaveBeenCalledTimes(1);
    expect(mocks.verificarDocumento).toHaveBeenCalledTimes(1);
    await waitFor(() => expect(document.activeElement).toBe(within(regiao).getByRole("heading", { name: "Dados encontrados" })));
  });

  it("resposta de um CNPJ que já foi trocado é descartada", async () => {
    let responder!: (c: ConsultaCnpj) => void;
    mocks.consultarCnpj.mockReturnValueOnce(new Promise<ConsultaCnpj>((r) => { responder = r; }));
    const user = montar();
    await digitarCnpjESair(user);
    await waitFor(() => expect(mocks.consultarCnpj).toHaveBeenCalledTimes(1));

    await user.clear(campoCnpj());
    await user.type(campoCnpj(), "38221907000153");
    responder(encontrado);

    await waitFor(() => expect(screen.getByTestId("status-consulta-cnpj").textContent).toBe(""));
    expect(screen.queryByRole("region", { name: "Dados encontrados" })).toBeNull();
  });
});

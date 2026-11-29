import { useState } from "react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, describe, expect, it, vi } from "vitest";
import { opcoesDoSelect, SelecaoOpcao, type ValorOpcao } from "./SelecaoOpcao";
import type { OpcaoCatalogo } from "@/types/api";

const servico = vi.hoisted(() => ({ cadastrarOpcao: vi.fn() }));
vi.mock("@/services", () => ({ catalogoService: servico }));

const opcao = (id: string, nome: string): OpcaoCatalogo => ({ id, tipo: "CorPeca", nome, ativo: true, ordem: 0, versao: 1 });
const ativas = [opcao("o1", "Azul"), opcao("o2", "Preta")];

function Teste({ inicial, aoMudar }: { inicial: ValorOpcao; aoMudar?: (v: ValorOpcao) => void }) {
  const [valor, setValor] = useState(inicial);
  return <SelecaoOpcao id="cor" tipo="CorPeca" rotulo="Cor da peça" obrigatorio limite={50} ativas={ativas} valor={valor}
    aoMudar={(v) => { setValor(v); aoMudar?.(v); }} />;
}

function renderizar(inicial: ValorOpcao, aoMudar?: (v: ValorOpcao) => void) {
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(<QueryClientProvider client={qc}><Teste inicial={inicial} aoMudar={aoMudar} /></QueryClientProvider>);
}

afterEach(() => { cleanup(); vi.clearAllMocks(); });

describe("SelecaoOpcao (listas gerenciáveis no item do orçamento)", () => {
  it("mantém o texto antigo sem opção como opção atual e troca para uma opção ativa", async () => {
    const user = userEvent.setup();
    const aoMudar = vi.fn();
    renderizar({ opcaoId: "", texto: "Verde musgo" }, aoMudar);
    const select = screen.getByRole("combobox", { name: /Cor da peça/ }) as HTMLSelectElement;
    expect(select.selectedOptions[0].textContent).toBe("Verde musgo (atual)");
    expect(within(select).getAllByRole("option").map((o) => o.textContent)).toEqual(["Selecione", "Verde musgo (atual)", "Azul", "Preta"]);
    await user.selectOptions(select, "o2");
    expect(aoMudar).toHaveBeenLastCalledWith({ opcaoId: "o2", texto: "Preta" });
    // O texto antigo deixa de aparecer depois de trocar.
    expect(within(select).queryByRole("option", { name: "Verde musgo (atual)" })).toBeNull();
  });

  it("opção associada e depois inativada continua selecionada como (inativa)", () => {
    renderizar({ opcaoId: "antiga", texto: "njbjlbl" });
    const select = screen.getByRole("combobox", { name: /Cor da peça/ }) as HTMLSelectElement;
    expect(select.value).toBe("antiga");
    expect(select.selectedOptions[0].textContent).toBe("njbjlbl (inativa)");
  });

  it("cadastra nova opção no diálogo e já a seleciona", async () => {
    const user = userEvent.setup();
    servico.cadastrarOpcao.mockResolvedValue(opcao("o3", "Verde limão"));
    const aoMudar = vi.fn();
    renderizar({ opcaoId: "", texto: "" }, aoMudar);
    await user.click(screen.getByRole("button", { name: "Cadastrar nova opção: Cor da peça" }));
    const dialogo = await screen.findByRole("dialog", { name: "Cadastrar nova opção" });
    const nome = within(dialogo).getByLabelText(/Nome da nova opção/);
    expect(nome.getAttribute("maxlength")).toBe("50");
    await user.type(nome, "Verde limão");
    await user.click(within(dialogo).getByRole("button", { name: "Salvar opção" }));
    await waitFor(() => expect(aoMudar).toHaveBeenLastCalledWith({ opcaoId: "o3", texto: "Verde limão" }));
    expect(servico.cadastrarOpcao).toHaveBeenCalledWith({ tipo: "CorPeca", nome: "Verde limão" });
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect((screen.getByRole("combobox", { name: /Cor da peça/ }) as HTMLSelectElement).value).toBe("o3");
  });

  it("opção inativa com o mesmo nome: mostra a orientação da API no diálogo", async () => {
    const user = userEvent.setup();
    servico.cadastrarOpcao.mockRejectedValue(Object.assign(new Error("409"), { isAxiosError: true, response: { status: 409, data: {
      status: 409, code: "REGISTRO_DUPLICADO", message: "Essa opção já existe, mas está inativa. Peça ao Administrador para reativá-la em Configurações.", errors: {} } } }));
    renderizar({ opcaoId: "", texto: "" });
    await user.click(screen.getByRole("button", { name: "Cadastrar nova opção: Cor da peça" }));
    const dialogo = await screen.findByRole("dialog", { name: "Cadastrar nova opção" });
    await user.type(within(dialogo).getByLabelText(/Nome da nova opção/), "Neon");
    await user.click(within(dialogo).getByRole("button", { name: "Salvar opção" }));
    expect(await within(dialogo).findByText(/está inativa/)).toBeTruthy();
  });

  it("antes de a lista carregar, a opção associada aparece sem \"(inativa)\"", () => {
    expect(opcoesDoSelect([], { opcaoId: "o1", texto: "Azul" }, false)).toEqual([{ valor: "o1", rotulo: "Azul" }]);
  });

  it("opcoesDoSelect não duplica quando o item já usa uma opção ativa", () => {
    expect(opcoesDoSelect(ativas, { opcaoId: "o1", texto: "Azul" }).map((o) => o.rotulo)).toEqual(["Azul", "Preta"]);
  });
});

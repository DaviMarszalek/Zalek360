import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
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
  criarMateria: vi.fn(), atualizarMateria: vi.fn(),
}));
const apoio = vi.hoisted(() => ({ perfil: "Gestor" }));
vi.mock("@/services", () => ({
  estoqueService: servico,
  authService: { me: vi.fn(async () => ({ id: "u1", nome: "Usuário", perfil: apoio.perfil })) },
  catalogoService: { opcoesAtivas: vi.fn(async () => [
    { id: "c1", tipo: "CategoriaMateriaPrima", nome: "Tecidos", ativo: true, ordem: 0, versao: 1 },
    { id: "c2", tipo: "CategoriaMateriaPrima", nome: "Tintas", ativo: true, ordem: 1, versao: 1 },
    { id: "x1", tipo: "CorPeca", nome: "Azul", ativo: true, ordem: 0, versao: 1 },
  ]) },
}));

function renderizar() {
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(<QueryClientProvider client={qc}><Estoque /></QueryClientProvider>);
}

beforeEach(() => {
  servico.materias.mockResolvedValue([material("m1", "Tecido", { referencia: "MP-0001" }), material("m2", "Linha", { quantidadeSugerida: 0, faltaComprar: 0, abaixoDoMinimo: false, noMinimo: false })]);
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
    // Abas acessíveis: a aba controla o painel e o painel é rotulado pela aba ativa.
    const painel = screen.getByRole("tabpanel");
    const ativa = screen.getByRole("tab", { name: "Matérias-primas" });
    expect(ativa.getAttribute("aria-controls")).toBe(painel.id);
    expect(painel.getAttribute("aria-labelledby")).toBe(ativa.id);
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

  it("mostra a referência na tabela e no formulário, em maiúsculas, com o erro da API no campo", async () => {
    const user = userEvent.setup();
    const duplicada = Object.assign(new Error("409"), { isAxiosError: true, response: { status: 409, data: {
      status: 409, code: "REFERENCIA_DUPLICADA", message: "Já existe uma matéria-prima com essa referência.",
      errors: { referencia: ["Escolha uma referência que ainda não esteja cadastrada."] } } } });
    servico.criarMateria.mockRejectedValueOnce(duplicada);
    renderizar();
    expect(await screen.findByRole("columnheader", { name: "Referência" })).toBeTruthy();
    expect(screen.getByRole("cell", { name: "MP-0001" })).toBeTruthy();

    await user.click(screen.getByRole("button", { name: "Nova matéria-prima" }));
    const dialogo = await screen.findByRole("dialog", { name: "Nova matéria-prima" });
    const referencia = within(dialogo).getByLabelText("Referência");
    expect(referencia.getAttribute("placeholder")).toBe("Gerada automaticamente");
    await user.type(within(dialogo).getByLabelText(/Nome do material/), "Botão");
    await user.type(referencia, "mp-0001");
    expect((referencia as HTMLInputElement).value).toBe("MP-0001");
    await user.click(within(dialogo).getByRole("button", { name: "Salvar matéria-prima" }));
    await waitFor(() => expect(servico.criarMateria).toHaveBeenCalledWith(expect.objectContaining({ nome: "Botão", referencia: "MP-0001" })));
    expect(await within(dialogo).findByText("Escolha uma referência que ainda não esteja cadastrada.")).toBeTruthy();
    expect(referencia.getAttribute("aria-invalid")).toBe("true");
  });

  it("na edição mostra a referência atual e envia nula quando o campo fica em branco (mantém a atual)", async () => {
    const user = userEvent.setup();
    servico.atualizarMateria.mockResolvedValueOnce(material("m1", "Tecido", { referencia: "MP-0001" }));
    renderizar();
    await user.click(await screen.findByRole("button", { name: "Editar matéria-prima Tecido" }));
    const dialogo = await screen.findByRole("dialog", { name: "Editar matéria-prima" });
    const referencia = within(dialogo).getByLabelText("Referência") as HTMLInputElement;
    expect(referencia.value).toBe("MP-0001");
    await user.clear(referencia);
    await user.click(within(dialogo).getByRole("button", { name: "Salvar matéria-prima" }));
    await waitFor(() => expect(servico.atualizarMateria).toHaveBeenCalledWith("m1", expect.objectContaining({ referencia: null })));
  });

  it("categoria: coluna, filtro e select com as categorias ativas, mantendo a categoria antiga como atual", async () => {
    const user = userEvent.setup();
    servico.materias.mockResolvedValue([material("m1", "Tecido", { categoria: "Tecidos", categoriaOpcaoId: "c1" }), material("m2", "Linha", { categoria: "Aviamentos antigos" })]);
    servico.atualizarMateria.mockResolvedValue(material("m2", "Linha"));
    renderizar();
    expect(await screen.findByRole("columnheader", { name: "Categoria" })).toBeTruthy();
    expect(screen.getByRole("cell", { name: "Tecidos" })).toBeTruthy();
    await user.selectOptions(screen.getByRole("combobox", { name: "Filtrar por categoria" }), "Tecidos");
    expect(screen.queryByText("Linha")).toBeNull();
    await user.selectOptions(screen.getByRole("combobox", { name: "Filtrar por categoria" }), "");

    await user.click(screen.getByRole("button", { name: "Editar matéria-prima Linha" }));
    const dialogo = await screen.findByRole("dialog", { name: "Editar matéria-prima" });
    const categoria = within(dialogo).getByLabelText("Categoria") as HTMLSelectElement;
    await waitFor(() => expect(within(categoria).getAllByRole("option").map((o) => o.textContent)).toEqual(["Sem categoria", "Aviamentos antigos (atual)", "Tecidos", "Tintas"]));
    expect(categoria.selectedOptions[0].textContent).toBe("Aviamentos antigos (atual)");
    // Gestor só escolhe: sem link para gerenciar.
    expect(within(dialogo).queryByRole("link", { name: "Gerenciar categorias" })).toBeNull();
    await user.selectOptions(categoria, "c2");
    await user.click(within(dialogo).getByRole("button", { name: "Salvar matéria-prima" }));
    await waitFor(() => expect(servico.atualizarMateria).toHaveBeenCalledWith("m2", expect.objectContaining({ categoria: "Tintas", categoriaOpcaoId: "c2" })));
  });

  it("Administrador vê o link para gerenciar as categorias em Configurações", async () => {
    apoio.perfil = "Administrador";
    const user = userEvent.setup();
    renderizar();
    await user.click(await screen.findByRole("button", { name: "Nova matéria-prima" }));
    const dialogo = await screen.findByRole("dialog", { name: "Nova matéria-prima" });
    expect((await within(dialogo).findByRole("link", { name: "Gerenciar categorias" })).getAttribute("href")).toBe("/configuracoes?grupo=CategoriaMateriaPrima");
    apoio.perfil = "Gestor";
  });
});

import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { AxiosError, AxiosHeaders } from "axios";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { FormularioCliente } from "./FormularioCliente";
import type { ClienteDetalhe, ClienteRequisicao, ConsultaCnpj } from "@/types/api";

const mocks = vi.hoisted(() => ({
  verificarDocumento: vi.fn(), consultarCnpj: vi.fn(), consultarCep: vi.fn(), criar: vi.fn(), atualizar: vi.fn(), push: vi.fn(),
}));
vi.mock("next/navigation", () => ({ useRouter: () => ({ push: mocks.push, back: vi.fn() }), useSearchParams: () => new URLSearchParams() }));
vi.mock("@/hooks", () => ({ useUsuarioAtual: () => ({ data: { id: "u1", perfil: "Administrador", nome: "Admin" } }) }));
vi.mock("@/services", () => ({
  clientesService: { verificarDocumento: mocks.verificarDocumento, consultarCnpj: mocks.consultarCnpj, criar: mocks.criar, atualizar: mocks.atualizar },
  cepService: { consultar: mocks.consultarCep },
}));

const cliente: ClienteDetalhe = {
  id: "cli1", tipoPessoa: "PessoaJuridica", documento: "38221907000153", nomeRazaoSocial: "Academia Movimento Ltda.", nomeFantasia: "Academia Movimento",
  inscricaoEstadual: null, nomeExibicao: "Academia Movimento", contatoNome: "Ana", contatoCargo: "Compras", telefone: "4730001122", whatsApp: null,
  email: "ana@example.test", endereco: { cep: "89201000", logradouro: "Rua A", numero: "1", complemento: null, bairro: "Centro", cidade: "Joinville", uf: "SC" },
  criadoEm: "2026-11-01T12:00:00Z", totalOrcamentos: 0, totalPedidos: 0, versao: 3,
  contatos: [
    { id: "c1", nome: "Ana", cargo: "Compras", telefone: "4730001122", whatsApp: null, email: "ana@example.test", principal: true, ordem: 0 },
    { id: "c2", nome: "Bia", cargo: "Financeiro", telefone: null, whatsApp: "47999990000", email: null, principal: false, ordem: 1 },
  ],
  enderecos: [
    { id: "e1", tipo: "Principal", apelido: null, cep: "89201000", logradouro: "Rua A", numero: "1", complemento: null, bairro: "Centro", cidade: "Joinville", uf: "SC", principal: true, ordem: 0 },
    { id: "e2", tipo: "Entrega", apelido: "Depósito", cep: "88010000", logradouro: "Rua B", numero: "2", complemento: null, bairro: "Centro", cidade: "Florianópolis", uf: "SC", principal: false, ordem: 1 },
  ],
};

function montar(c?: ClienteDetalhe) {
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(<QueryClientProvider client={qc}><FormularioCliente cliente={c} /></QueryClientProvider>);
  return userEvent.setup();
}
const grupo = (nome: RegExp) => screen.getByRole("group", { name: nome });
const valor = (el: HTMLElement) => (el as HTMLInputElement).value;
const corpoEnviado = (mock: ReturnType<typeof vi.fn>, indice = 1) => mock.mock.calls[0][indice] as ClienteRequisicao;
const erro400 = (errors: Record<string, string[]>) => new AxiosError("400", "ERR_BAD_REQUEST", undefined, undefined,
  { status: 400, statusText: "Bad Request", headers: {}, config: { headers: new AxiosHeaders() }, data: { status: 400, code: "CLIENTE_DADOS_INVALIDOS", message: "Corrija os campos destacados.", errors } });

beforeEach(() => {
  mocks.verificarDocumento.mockResolvedValue({ valido: true, disponivel: true, mensagem: "CNPJ disponível.", clienteExistente: null });
  mocks.consultarCep.mockResolvedValue(null);
  mocks.atualizar.mockResolvedValue({ ...cliente });
  mocks.criar.mockResolvedValue({ ...cliente });
});
afterEach(() => { cleanup(); vi.clearAllMocks(); });

describe("FormularioCliente — contatos e endereços (item 1)", { timeout: 30_000 }, () => {
  it("edição mostra 2 contatos e 2 endereços, troca o principal e envia as listas com ids", async () => {
    const user = montar(cliente);
    await user.click(screen.getByRole("tab", { name: "Contato" }));
    expect(screen.getAllByRole("group", { name: /^Contato \d/ })).toHaveLength(2);
    expect(valor(within(grupo(/^Contato 1/)).getByRole("textbox", { name: "E-mail" }))).toBe("ana@example.test");
    expect(document.getElementById("email")).toBe(within(grupo(/^Contato 1/)).getByRole("textbox", { name: "E-mail" })); // id histórico
    await user.click(within(grupo(/^Contato 2/)).getByRole("radio", { name: "Contato 2 principal" }));
    expect((within(grupo(/^Contato 1/)).getByRole("radio", { name: "Contato 1 principal" }) as HTMLInputElement).checked).toBe(false);

    await user.click(screen.getByRole("tab", { name: "Endereço" }));
    expect(screen.getAllByRole("group", { name: /^Endereço \d/ })).toHaveLength(2);
    expect(valor(within(grupo(/^Endereço 2/)).getByRole("textbox", { name: "Apelido (opcional)" }))).toBe("Depósito");
    await user.click(screen.getByRole("button", { name: "Salvar alterações" }));

    await waitFor(() => expect(mocks.atualizar).toHaveBeenCalledTimes(1));
    const corpo = corpoEnviado(mocks.atualizar);
    expect(corpo.contatos!.map((c) => [c.id, c.principal])).toEqual([["c1", false], ["c2", true]]);
    expect(corpo.enderecos!.map((e) => [e.id, e.principal, e.cep])).toEqual([["e1", true, "89201000"], ["e2", false, "88010000"]]);
    expect(corpo).toMatchObject({ contatoNome: "Bia", whatsApp: "47999990000", cidade: "Joinville" }); // planos espelham os principais
  });

  it("remover o principal promove o próximo; com um único item o botão limpa", async () => {
    const user = montar(cliente);
    await user.click(screen.getByRole("tab", { name: "Endereço" }));
    await user.click(screen.getByRole("button", { name: "Remover endereço 1" }));
    const unico = grupo(/^Endereço 1/);
    expect(screen.getAllByRole("group", { name: /^Endereço \d/ })).toHaveLength(1);
    expect(valor(within(unico).getByRole("textbox", { name: "Cidade" }))).toBe("Florianópolis");
    expect((within(unico).getByRole("radio", { name: "Endereço 1 principal" }) as HTMLInputElement).checked).toBe(true);
    expect(unico.textContent).toContain("Principal");

    await user.click(screen.getByRole("button", { name: "Limpar endereço 1" }));
    expect(valor(within(grupo(/^Endereço 1/)).getByRole("textbox", { name: "Cidade" }))).toBe("");
    await user.click(screen.getByRole("button", { name: "Salvar alterações" }));
    await waitFor(() => expect(mocks.atualizar).toHaveBeenCalledTimes(1));
    expect(corpoEnviado(mocks.atualizar).enderecos).toEqual([]); // item vazio não é enviado
  });

  it("cadastro com 2 contatos e 2 endereços; o novo item recebe o foco", async () => {
    const user = montar();
    await user.click(screen.getByRole("tab", { name: "Contato" }));
    await user.type(screen.getByRole("textbox", { name: "E-mail" }), "um@example.test");
    await user.click(screen.getByRole("button", { name: "Adicionar contato" }));
    const segundo = grupo(/^Contato 2/);
    expect(document.activeElement).toBe(within(segundo).getByRole("textbox", { name: "Nome do contato" }));
    await user.type(within(segundo).getByRole("textbox", { name: "Nome do contato" }), "Segundo");
    await user.type(within(segundo).getByRole("textbox", { name: "WhatsApp" }), "47988887777");

    await user.click(screen.getByRole("tab", { name: "Endereço" }));
    await user.type(screen.getByRole("textbox", { name: "Cidade" }), "Joinville");
    await user.click(screen.getByRole("button", { name: "Adicionar endereço" }));
    await user.type(within(grupo(/^Endereço 2/)).getByRole("textbox", { name: "Cidade" }), "Blumenau");
    await user.click(screen.getByRole("button", { name: "Salvar cliente" }));

    await waitFor(() => expect(mocks.criar).toHaveBeenCalledTimes(1));
    const corpo = corpoEnviado(mocks.criar, 0);
    expect(corpo.contatos!.map((c) => [c.nome, c.whatsApp, c.email, c.principal])).toEqual([["", "", "um@example.test", true], ["Segundo", "47988887777", "", false]]);
    expect(corpo.enderecos!.map((e) => [e.cidade, e.tipo, e.principal])).toEqual([["Joinville", "Principal", true], ["Blumenau", "Entrega", false]]);
  });

  it("erros por item ficam no campo certo e a aba Contato mostra a contagem", async () => {
    const user = montar();
    await user.click(screen.getByRole("tab", { name: "Contato" }));
    await user.click(screen.getByRole("button", { name: "Adicionar contato" }));
    await user.click(screen.getByRole("button", { name: "Adicionar contato" }));
    // Contato 1 vazio (não enviado); contatos 2 e 3 enviados como índices 0 e 1.
    await user.type(within(grupo(/^Contato 2/)).getByRole("textbox", { name: "E-mail" }), "ok@example.test");
    await user.type(within(grupo(/^Contato 3/)).getByRole("textbox", { name: "E-mail" }), "invalido");
    mocks.criar.mockRejectedValueOnce(erro400({ "contatos[1].email": ["E-mail inválido."] }));
    await user.click(screen.getByRole("tab", { name: "Identificação" }));
    await user.click(screen.getByRole("button", { name: "Salvar cliente" }));

    expect(await screen.findByText("Contato: E-mail inválido.", undefined, { timeout: 10_000 })).toBeTruthy();
    const aba = screen.getByRole("tab", { name: /Contato/ });
    expect(aba.getAttribute("aria-selected")).toBe("true");
    expect(aba.textContent).toContain("1");
    const campo = within(grupo(/^Contato 3/)).getByRole("textbox", { name: "E-mail" });
    expect(campo.getAttribute("aria-invalid")).toBe("true");
    expect(within(grupo(/^Contato 2/)).getByRole("textbox", { name: "E-mail" }).getAttribute("aria-invalid")).toBeNull();
  });

  it("rádios com nome único, tipo Principal exibido como Sede/Comercial e erro no apelido", async () => {
    const user = montar(cliente);
    await user.click(screen.getByRole("tab", { name: "Endereço" }));
    expect(screen.getByRole("radio", { name: "Endereço 1 principal" })).toBeTruthy();
    expect(screen.getByRole("radio", { name: "Endereço 2 principal" })).toBeTruthy();
    const tipo = within(grupo(/^Endereço 1/)).getByRole("combobox", { name: "Tipo" }) as HTMLSelectElement;
    expect(tipo.value).toBe("Principal");
    expect(tipo.selectedOptions[0].textContent).toBe("Sede/Comercial");
    expect([...tipo.options].map((o) => o.textContent)).not.toContain("Principal");

    mocks.atualizar.mockRejectedValueOnce(erro400({ "enderecos[1].apelido": ["Use no máximo 60 caracteres."] }));
    await user.click(screen.getByRole("button", { name: "Salvar alterações" }));
    const apelido = within(grupo(/^Endereço 2/)).getByRole("textbox", { name: "Apelido (opcional)" });
    await waitFor(() => expect(apelido.getAttribute("aria-invalid")).toBe("true"));
    expect(within(grupo(/^Endereço 2/)).getByText("Use no máximo 60 caracteres.")).toBeTruthy();
  });

  it("aplicar a consulta de CNPJ preenche o contato e o endereço principais", async () => {
    const consulta: ConsultaCnpj = {
      encontrado: true, fonte: "BrasilAPI", razaoSocial: "EMPRESA EXEMPLO", nomeFantasia: null, telefone: "1123851939", email: null,
      endereco: { cep: "01311902", logradouro: "AVENIDA PAULISTA", numero: "37", complemento: null, bairro: "BELA VISTA", cidade: "SAO PAULO", uf: "SP" },
      inscricoesEstaduais: [], mensagem: null,
    };
    mocks.consultarCnpj.mockResolvedValue(consulta);
    const user = montar();
    await user.click(screen.getByRole("tab", { name: "Contato" }));
    await user.click(screen.getByRole("button", { name: "Adicionar contato" }));
    await user.click(within(grupo(/^Contato 2/)).getByRole("radio", { name: "Contato 2 principal" }));
    await user.click(screen.getByRole("tab", { name: "Identificação" }));
    await user.type(screen.getByRole("textbox", { name: /^CNPJ/ }), "19131243000197");
    await user.click(screen.getByRole("button", { name: "Buscar dados do CNPJ" }));
    const painel = await screen.findByRole("region", { name: "Dados encontrados" }, { timeout: 10_000 });
    await user.click(within(painel).getByRole("button", { name: "Aplicar" }));

    await user.click(screen.getByRole("tab", { name: /Contato/ }));
    expect(valor(within(grupo(/^Contato 2/)).getByRole("textbox", { name: "Telefone" }))).toBe("(11) 2385-1939");
    expect(valor(within(grupo(/^Contato 1/)).getByRole("textbox", { name: "Telefone" }))).toBe("");
    await user.click(screen.getByRole("tab", { name: /Endereço/ }));
    expect(valor(screen.getByRole("textbox", { name: "Cidade" }))).toBe("SAO PAULO");
    expect(mocks.consultarCep).not.toHaveBeenCalled();
  });
});

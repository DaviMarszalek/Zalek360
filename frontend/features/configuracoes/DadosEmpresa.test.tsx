import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { DadosEmpresaFormulario, requisicaoDe, formularioDe, TAMANHO_MAXIMO_LOGO, validarLogo } from "./DadosEmpresa";
import type { DadosEmpresa } from "@/types/api";

const servico = vi.hoisted(() => ({ dadosEmpresa: vi.fn(), salvarDadosEmpresa: vi.fn() }));
const anexos = vi.hoisted(() => ({ enviar: vi.fn(), remover: vi.fn(), url: (id: string) => `/api/anexos/${id}/download?inline=true` }));
vi.mock("@/services", () => ({ configuracoesService: servico, anexosService: anexos }));
vi.mock("@/components/ui/toast", () => ({ useToast: () => vi.fn() }));

const vazio = (extra: Partial<DadosEmpresa> = {}): DadosEmpresa => ({
  nomeFantasia: null, razaoSocial: null, cnpj: null, inscricaoEstadual: null, cep: null, logradouro: null, numero: null, complemento: null,
  bairro: null, cidade: null, uf: null, telefone: null, whatsApp: null, email: null, site: null, logoAnexoId: null, logo: null,
  versao: 0, atualizadoEm: null, atualizadoPor: null, configurado: false,
  efetivo: { nomeFantasia: "Zalek do Servidor", razaoSocial: null, cnpj: "38221907000153", inscricaoEstadual: null, endereco: "Rua do Servidor, 10 - Joinville/SC",
    telefone: "4733334444", whatsApp: null, email: "servidor@example.test", site: null, logoAnexoId: null, configurado: false },
  ...extra,
});

function erroApi(status: number, code: string, message: string, errors: Record<string, string[]> = {}) {
  return Object.assign(new Error(code), { isAxiosError: true, response: { status, data: { status, code, message, errors } } });
}

function renderizar() {
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  return render(<QueryClientProvider client={qc}><DadosEmpresaFormulario /></QueryClientProvider>);
}

beforeEach(() => { servico.dadosEmpresa.mockResolvedValue(vazio()); anexos.remover.mockResolvedValue(undefined); });
afterEach(() => { cleanup(); vi.clearAllMocks(); });

describe("Dados da empresa", () => {
  it("mostra o valor usado hoje (configuração do servidor) só nos campos vazios no banco", async () => {
    servico.dadosEmpresa.mockResolvedValue(vazio({ email: "banco@example.test", versao: 3, atualizadoEm: "2026-11-20T13:00:00Z", atualizadoPor: "Admin", configurado: true, nomeFantasia: null }));
    renderizar();
    const nome = await screen.findByLabelText("Nome fantasia");
    expect(nome.getAttribute("placeholder")).toBe("Zalek do Servidor");
    expect(nome.getAttribute("aria-describedby")).toBeTruthy();
    expect(screen.getByText("Zalek do Servidor")).toBeTruthy();
    expect(screen.getByText("38.221.907/0001-53")).toBeTruthy();
    expect(screen.getByText("(47) 3333-4444")).toBeTruthy();
    expect(screen.getByText("Rua do Servidor, 10 - Joinville/SC")).toBeTruthy();
    // E-mail gravado no banco: mostra o valor, sem dica do servidor.
    expect((screen.getByLabelText("E-mail") as HTMLInputElement).value).toBe("banco@example.test");
    expect(screen.queryByText("servidor@example.test")).toBeNull();
    expect(screen.getByText(/Última atualização em/).textContent).toContain("por Admin");
  });

  it("aplica as máscaras e salva só dígitos, nulos nos vazios e a versão em edição", async () => {
    const user = userEvent.setup();
    servico.salvarDadosEmpresa.mockResolvedValue(vazio({ versao: 1, nomeFantasia: "Zalek", configurado: true }));
    renderizar();
    await user.type(await screen.findByLabelText("Nome fantasia"), " Zalek ");
    await user.type(screen.getByLabelText("CNPJ"), "38221907000153");
    expect((screen.getByLabelText("CNPJ") as HTMLInputElement).value).toBe("38.221.907/0001-53");
    await user.type(screen.getByLabelText("WhatsApp"), "47999887766");
    expect((screen.getByLabelText("WhatsApp") as HTMLInputElement).value).toBe("(47) 99988-7766");
    await user.type(screen.getByLabelText("CEP"), "89201000");
    expect((screen.getByLabelText("CEP") as HTMLInputElement).value).toBe("89201-000");
    await user.selectOptions(screen.getByLabelText("UF"), "SC");
    await user.click(screen.getByRole("button", { name: "Salvar dados da empresa" }));
    await waitFor(() => expect(servico.salvarDadosEmpresa).toHaveBeenCalledTimes(1));
    expect(servico.salvarDadosEmpresa.mock.calls[0][0]).toMatchObject({
      nomeFantasia: "Zalek", cnpj: "38221907000153", whatsApp: "47999887766", cep: "89201000", uf: "SC",
      razaoSocial: null, telefone: null, email: null, logoAnexoId: null, versao: 0,
    });
  });

  it("mostra os erros da API em cada campo", async () => {
    const user = userEvent.setup();
    servico.salvarDadosEmpresa.mockRejectedValue(erroApi(400, "VALIDACAO", "Corrija os campos destacados.", { cnpj: ["CNPJ inválido. Confira os dígitos."], email: ["E-mail inválido."] }));
    renderizar();
    await user.type(await screen.findByLabelText("CNPJ"), "11111111111111");
    await user.click(screen.getByRole("button", { name: "Salvar dados da empresa" }));
    expect(await screen.findByText("CNPJ inválido. Confira os dígitos.")).toBeTruthy();
    expect(screen.getByText("E-mail inválido.")).toBeTruthy();
    expect(screen.getByLabelText("CNPJ").getAttribute("aria-invalid")).toBe("true");
    expect(screen.getByText("Corrija os campos destacados.")).toBeTruthy();
  });

  it("no conflito de versão pede para recarregar e recarrega os dados", async () => {
    const user = userEvent.setup();
    servico.salvarDadosEmpresa.mockRejectedValue(erroApi(409, "CONFLITO_CONCORRENCIA", "O registro foi alterado."));
    renderizar();
    await user.type(await screen.findByLabelText("Nome fantasia"), "Zalek");
    await user.click(screen.getByRole("button", { name: "Salvar dados da empresa" }));
    const aviso = await screen.findByText("Os dados da empresa foram alterados por outra pessoa.");
    expect(screen.getByRole("button", { name: "Salvar dados da empresa" }).hasAttribute("disabled")).toBe(true);
    servico.dadosEmpresa.mockResolvedValue(vazio({ versao: 2, nomeFantasia: "Outra pessoa", configurado: true }));
    await user.click(within(aviso.closest("[role=alert]") as HTMLElement).getByRole("button", { name: "Recarregar" }));
    await waitFor(() => expect((screen.getByLabelText("Nome fantasia") as HTMLInputElement).value).toBe("Outra pessoa"));
    expect(screen.queryByText("Os dados da empresa foram alterados por outra pessoa.")).toBeNull();
  });

  it("envia, mostra a prévia e remove o logo; a remoção salva logoAnexoId nulo", async () => {
    const user = userEvent.setup();
    servico.dadosEmpresa.mockResolvedValue(vazio({ versao: 4, logoAnexoId: "l1", logo: { id: "l1", nome: "logo.png", extensao: ".png", contentType: "image/png", tamanhoBytes: 10, ehImagem: true } }));
    anexos.enviar.mockResolvedValue({ id: "l2", nome: "novo.png", extensao: ".png", contentType: "image/png", tamanhoBytes: 10, ehImagem: true });
    servico.salvarDadosEmpresa.mockResolvedValue(vazio({ versao: 5 }));
    const { container } = renderizar();
    expect((await screen.findByRole("img", { name: "Prévia do logo da empresa" })).getAttribute("src")).toContain("/l1/");
    await user.upload(container.querySelector("#empresa-logo") as HTMLInputElement, new File(["png"], "novo.png", { type: "image/png" }));
    await waitFor(() => expect(screen.getByRole("img", { name: "Prévia do logo da empresa" }).getAttribute("src")).toContain("/l2/"));
    // Remover um upload ainda não salvo descarta o anexo pendente; o logo salvo só é liberado pela API.
    await user.click(screen.getByRole("button", { name: "Remover logo" }));
    expect(anexos.remover).toHaveBeenCalledWith("l2");
    expect(screen.getByText("Sem logo")).toBeTruthy();
    await user.click(screen.getByRole("button", { name: "Salvar dados da empresa" }));
    await waitFor(() => expect(servico.salvarDadosEmpresa).toHaveBeenCalledWith(expect.objectContaining({ logoAnexoId: null, versao: 4 })));
  });

  it("recusa logo de outro formato ou acima de 2 MB antes do envio, com a mensagem no campo", async () => {
    const user = userEvent.setup({ applyAccept: false });
    renderizar();
    const entrada = await screen.findByLabelText("Arquivo do logo") as HTMLInputElement;
    await user.upload(entrada, new File(["gif"], "logo.gif", { type: "image/gif" }));
    expect(await screen.findByText("Envie o logo como imagem PNG ou JPG de até 2 MB.")).toBeTruthy();
    await user.upload(entrada, new File([new Uint8Array(TAMANHO_MAXIMO_LOGO + 1)], "grande.png", { type: "image/png" }));
    expect(screen.getByText("Envie o logo como imagem PNG ou JPG de até 2 MB.")).toBeTruthy();
    expect(anexos.enviar).not.toHaveBeenCalled();
  });
});

describe("validarLogo", () => {
  it.each([
    [{ name: "logo.png", type: "image/png", size: 10 }, true],
    [{ name: "LOGO.JPG", type: "image/jpeg", size: TAMANHO_MAXIMO_LOGO }, true],
    [{ name: "logo.jpeg", type: "", size: 10 }, true],
    [{ name: "logo.png", type: "image/png", size: TAMANHO_MAXIMO_LOGO + 1 }, false],
    [{ name: "logo.svg", type: "image/svg+xml", size: 10 }, false],
    [{ name: "logo.png", type: "application/pdf", size: 10 }, false],
  ])("%o → aceito: %s", (arquivo, aceito) => expect(validarLogo(arquivo) === null).toBe(aceito));
});

describe("requisição dos dados da empresa", () => {
  it("ida e volta: o formulário de um registro salvo gera a mesma requisição", () => {
    const d = vazio({ nomeFantasia: "Zalek", cnpj: "38221907000153", telefone: "4733334444", cep: "89201000", uf: "SC", versao: 7 });
    expect(requisicaoDe(formularioDe(d), "logo", 7)).toMatchObject({ nomeFantasia: "Zalek", cnpj: "38221907000153", telefone: "4733334444", cep: "89201000", uf: "SC", logoAnexoId: "logo", versao: 7, site: null });
  });
});

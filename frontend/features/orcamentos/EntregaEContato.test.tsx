import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { FormularioOrcamento } from "./FormularioOrcamento";
import { ResumoEntregaContato } from "./EntregaEContato";
import type { ClienteDetalhe, OrcamentoDetalhe, OrcamentoRequisicao } from "@/types/api";

const mocks = vi.hoisted(() => ({ obter: vi.fn(), atualizar: vi.fn() }));

vi.mock("next/navigation", () => ({ useRouter: () => ({ push: vi.fn(), back: vi.fn() }), useSearchParams: () => new URLSearchParams() }));
vi.mock("@/hooks", () => ({
  useDebounce: (value: unknown) => value,
  useProdutos: () => ({ data: [{ id: "p1", nome: "Produto A", categoria: "Canecas", descricaoBase: null, precoVenda: 10, custo: 5 }] }),
  useOpcoesOrcamento: () => ({ data: { condicoesPagamento: ["À vista"], tiposPersonalizacao: ["Serigrafia"], tamanhoMaximoBytes: 1024, extensoesPermitidas: [".png"] } }),
  useResponsaveis: () => ({ data: [{ id: "u1", nome: "Responsável" }] }),
  useUsuarioAtual: () => ({ data: { id: "u1", perfil: "Gestor", nome: "Responsável" } }),
}));
vi.mock("@/services", () => ({
  anexosService: { enviar: vi.fn(), remover: vi.fn(), url: vi.fn() },
  clientesService: { obter: mocks.obter },
  catalogoService: { opcoesAtivas: vi.fn(async () => []), cadastrarOpcao: vi.fn() },
  orcamentosService: {
    calcular: vi.fn(async () => ({ itens: [], quantidadeItens: 0, totalUnidades: 0, subtotalProdutos: 0, valorPersonalizacao: 0, desconto: 0, valorTotal: 0, descontoExcedeValor: false })),
    analisar: vi.fn(async () => ({ receita: 0, custoTotal: null, margemValor: null, margemPercentual: null, completa: false, itens: [] })),
    criar: vi.fn(), atualizar: mocks.atualizar,
  },
}));
vi.mock("@/components/ui/toast", () => ({ useToast: () => vi.fn() }));

const cliente = {
  id: "c1", tipoPessoa: "PessoaJuridica", documento: "38221907000153", nomeRazaoSocial: "Cliente", nomeFantasia: null, inscricaoEstadual: null, nomeExibicao: "Cliente",
  contatoNome: "Ana", contatoCargo: null, telefone: null, whatsApp: null, email: "ana@example.test", endereco: { cep: null, logradouro: "Rua A", numero: "1", complemento: null, bairro: null, cidade: "Joinville", uf: "SC" },
  criadoEm: "2026-01-01T00:00:00Z", totalOrcamentos: 1, totalPedidos: 0, versao: 1,
  contatos: [
    { id: "ct1", nome: "Ana", cargo: null, telefone: null, whatsApp: null, email: "ana@example.test", principal: true, ordem: 0 },
    { id: "ct2", nome: "Bia", cargo: "Financeiro", telefone: null, whatsApp: "47999990000", email: null, principal: false, ordem: 1 },
  ],
  enderecos: [
    { id: "en1", tipo: "Principal", apelido: null, cep: null, logradouro: "Rua A", numero: "1", complemento: null, bairro: null, cidade: "Joinville", uf: "SC", principal: true, ordem: 0 },
    { id: "en2", tipo: "Entrega", apelido: "Depósito", cep: "88010000", logradouro: "Rua B", numero: "2", complemento: null, bairro: "Centro", cidade: "Florianópolis", uf: "SC", principal: false, ordem: 1 },
  ],
} as ClienteDetalhe;

const orcamento = {
  id: "o1", numero: 1, situacao: "EmElaboracao",
  cliente: { id: "c1", nome: "Cliente", tipoPessoa: "PessoaJuridica", documento: "38221907000153", contatoNome: null, contatoCargo: null, telefone: null, whatsApp: null, email: null, cidade: null },
  dataOrcamento: "2026-01-01", criadoEm: "2026-01-01T00:00:00Z", validade: "2026-01-15", prazoEstimadoDiasUteis: 15, previsaoEntrega: "2026-01-22",
  condicaoPagamento: "À vista", observacoesComerciais: null, responsavelId: "u1", responsavel: "Responsável", itens: [],
  resumo: { quantidadeItens: 0, totalUnidades: 0, subtotalProdutos: 0, valorPersonalizacao: 0, desconto: 0, valorTotal: 0 },
  decisao: null, pedido: null, aguardandoRetornoDesde: null, dataUltimaEdicao: null, podeSerEditado: true, versao: 1,
  enderecoEntregaId: null, contatoClienteId: null,
} as OrcamentoDetalhe;

function montar(o: OrcamentoDetalhe) {
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(<QueryClientProvider client={qc}><FormularioOrcamento orcamento={o} /></QueryClientProvider>);
  return userEvent.setup();
}
const corpo = () => mocks.atualizar.mock.calls[0][1] as OrcamentoRequisicao;

beforeEach(() => { mocks.obter.mockResolvedValue(cliente); mocks.atualizar.mockResolvedValue({ ...orcamento }); });
afterEach(() => { cleanup(); vi.clearAllMocks(); });

describe("Orçamento — endereço de entrega e contato (item 1)", { timeout: 30_000 }, () => {
  it("padrão é o principal (enviado como null) e as opções trazem o principal e os demais", async () => {
    const user = montar(orcamento);
    const endereco = await screen.findByRole("combobox", { name: "Endereço de entrega" }, { timeout: 10_000 }) as HTMLSelectElement;
    const contato = screen.getByRole("combobox", { name: "Contato" }) as HTMLSelectElement;
    expect(endereco.value).toBe("");
    expect([...endereco.options].map((o) => [o.value, o.textContent])).toEqual([
      ["", "Principal — Rua A, 1 – Joinville/SC"], ["en2", "Depósito — Rua B, 2 – Centro – Florianópolis/SC"]]);
    expect([...contato.options].map((o) => o.value)).toEqual(["", "ct2"]);
    expect(contato.options[1].textContent).toBe("Bia · Financeiro · (47) 99999-0000");

    await user.click(screen.getByRole("button", { name: "Salvar alterações" }));
    await waitFor(() => expect(mocks.atualizar).toHaveBeenCalledTimes(1));
    expect(corpo()).toMatchObject({ enderecoEntregaId: null, contatoClienteId: null });
  });

  it("escolher endereço e contato não principais envia os ids", async () => {
    const user = montar(orcamento);
    await user.selectOptions(await screen.findByRole("combobox", { name: "Endereço de entrega" }, { timeout: 10_000 }), "en2");
    await user.selectOptions(screen.getByRole("combobox", { name: "Contato" }), "ct2");
    await user.click(screen.getByRole("button", { name: "Salvar alterações" }));
    await waitFor(() => expect(mocks.atualizar).toHaveBeenCalledTimes(1));
    expect(corpo()).toMatchObject({ enderecoEntregaId: "en2", contatoClienteId: "ct2" });
  });

  it("edição mantém a escolha salva", async () => {
    montar({ ...orcamento, enderecoEntregaId: "en2", contatoClienteId: "ct2" });
    expect(((await screen.findByRole("combobox", { name: "Endereço de entrega" }, { timeout: 10_000 })) as HTMLSelectElement).value).toBe("en2");
    expect((screen.getByRole("combobox", { name: "Contato" }) as HTMLSelectElement).value).toBe("ct2");
  });

  it("sem os dados do cliente, o formulário segue usando os principais", async () => {
    mocks.obter.mockRejectedValue(new Error("falha"));
    montar(orcamento);
    expect(await screen.findByText("Entrega e contato: serão usados os principais do cliente.", undefined, { timeout: 10_000 })).toBeTruthy();
  });

  it("detalhe mostra o endereço de entrega e o contato resolvidos", () => {
    render(<ResumoEntregaContato endereco={cliente.enderecos![1]} contato={cliente.contatos![1]} />);
    expect(screen.getByText("Endereço de entrega")).toBeTruthy();
    expect(screen.getByText("Depósito")).toBeTruthy();
    expect(screen.getByText(/Rua B, 2 – Centro – Florianópolis\/SC · CEP 88010-000/)).toBeTruthy();
    expect(screen.getByText(/Bia · Financeiro/)).toBeTruthy();
    cleanup();
    render(<ResumoEntregaContato endereco={cliente.enderecos![0]} contato={null} />);
    expect(screen.getByText("Sede/Comercial")).toBeTruthy(); // tipo Principal exibido sem confundir com o endereço principal
  });
});

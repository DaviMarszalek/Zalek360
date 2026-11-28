import { expect, test, type Page } from "@playwright/test";
import { entrar } from "./apoio";

// Aceite do item 7 (docs/11-plano-agentes.md §5, decisões D6 e D18): etapa "Nota fiscal emitida" entre Pronto e Entregue,
// para Gestor e Administrador. Dados únicos por execução; nada depende da 1ª página das listas.

const perfis = [{ admin: false, nome: "Gestor" }, { admin: true, nome: "Administrador" }];
const sufixo = () => `${Date.now().toString(36)}${Math.floor(Math.random() * 1e4).toString(36)}`;
const hojeSaoPaulo = () => new Intl.DateTimeFormat("en-CA", { timeZone: "America/Sao_Paulo", year: "numeric", month: "2-digit", day: "2-digit" }).format(new Date());
const somarDias = (iso: string, dias: number) => { const d = new Date(`${iso}T12:00:00Z`); d.setUTCDate(d.getUTCDate() + dias); return d.toISOString().slice(0, 10); };
const dataBr = (iso: string) => iso.split("-").reverse().join("/");

function cpfAleatorio() {
  let cpf = String(Date.now()).slice(-5) + String(Math.floor(Math.random() * 1e4)).padStart(4, "0");
  for (let peso = 10; peso <= 11; peso++) {
    const resto = [...cpf].reduce((t, d, i) => t + Number(d) * (peso - i), 0) * 10 % 11;
    cpf += resto === 10 ? "0" : String(resto);
  }
  return cpf;
}

async function postar<T = { id: string; versao: number }>(page: Page, url: string, data: unknown, status = 201): Promise<T> {
  const r = await page.request.post(url, { data });
  expect(r.status(), `${url}: ${await r.text()}`).toBe(status);
  return r.json();
}

async function mudarStatus(page: Page, pedidoId: string, novaSituacao: string, extra: Record<string, unknown> = {}) {
  const versao = (await (await page.request.get(`/api/pedidos/${pedidoId}`)).json()).versao;
  return page.request.patch(`/api/pedidos/${pedidoId}/status`, { data: { novaSituacao, versao, ...extra } });
}

/** Pedido com ficha técnica e saldo suficiente (pode entrar em produção), levado até Pronto pela API. */
async function pedidoPronto(page: Page, id: string) {
  const cliente = await postar(page, "/api/clientes", { tipoPessoa: "PessoaFisica", documento: cpfAleatorio(), nomeRazaoSocial: `Cliente NF ${id}`, email: `nf.${id}@example.test` });
  const material = await postar(page, "/api/estoque/materias-primas", { nome: `Material NF ${id}`, unidade: "un", quantidadeDisponivel: 50, estoqueMinimo: 0 });
  const produto = await postar(page, "/api/produtos", { nome: `Produto NF ${id}`, categoria: "Caneca", precoVenda: 40, custo: 12, materiais: [{ materiaPrimaId: material.id, quantidadePorUnidade: 1 }] });
  const opcoes = await (await page.request.get("/api/produtos/opcoes")).json();
  const orcamento = await postar(page, "/api/orcamentos", { clienteId: cliente.id, validade: somarDias(hojeSaoPaulo(), 15), prazoEstimadoDiasUteis: 5, desconto: 0,
    itens: [{ produtoId: produto.id, quantidade: 1, valorUnitario: 40, valorPersonalizacaoUnitario: 0, tipoPersonalizacao: opcoes.tiposPersonalizacao[0], corPeca: "Preta", anexoIds: [] }] });
  const aguardando = await postar<{ versao: number }>(page, `/api/orcamentos/${orcamento.id}/aguardando-retorno`, { meioApresentacao: "Email", versao: orcamento.versao }, 200);
  const decisao = await postar<{ pedidoGerado: { id: string; numero: number } }>(page, `/api/orcamentos/${orcamento.id}/decisao`,
    { resultado: "Aprovado", meioContato: "Email", dataHora: new Date().toISOString(), versao: aguardando.versao }, 200);
  const pedido = decisao.pedidoGerado;
  for (const s of ["EmProducao", "Pronto"]) {
    const r = await mudarStatus(page, pedido.id, s);
    expect(r.status(), `${s}: ${await r.text()}`).toBe(200);
  }
  return pedido;
}

for (const perfil of perfis) {
  test(`${perfil.nome}: item 7 — Pronto exige "Nota fiscal emitida" (número e data) antes de Entregue`, async ({ page }) => {
    test.setTimeout(120_000);
    const erros: string[] = []; page.on("pageerror", e => erros.push(e.message));
    await entrar(page, perfil.admin);
    const id = sufixo();
    const pedido = await pedidoPronto(page, id);
    const hoje = hojeSaoPaulo();
    const numeroNf = String(Date.now()).slice(-8);

    // API: Pronto não vai direto para Entregue; dados de NF fora da transição para NF são recusados (D18).
    const direto = await mudarStatus(page, pedido.id, "Entregue");
    expect(direto.ok(), await direto.text()).toBe(false);
    const nfForaDeHora = await mudarStatus(page, pedido.id, "Cancelado", { observacao: "Teste", numeroNotaFiscal: "1" });
    expect(nfForaDeHora.status()).toBe(400);
    const futura = await mudarStatus(page, pedido.id, "NotaFiscalEmitida", { dataEmissaoNotaFiscal: somarDias(hoje, 1) });
    expect(futura.status()).toBe(400);
    expect((await (await page.request.get(`/api/pedidos/${pedido.id}`)).json()).situacao).toBe("Pronto");

    await page.goto(`/pedidos/${pedido.id}`);
    await expect(page.getByText("Próxima etapa: nota fiscal emitida")).toBeVisible();
    await expect(page.getByRole("list", { name: "Etapas do pedido" })).toContainText("Nota fiscal emitida");
    await page.getByRole("button", { name: "Atualizar status", exact: true }).click();
    const modal = page.getByRole("dialog", { name: /Atualizar status do pedido/ });
    await expect(modal.getByRole("button", { name: "Mover para Nota fiscal emitida", exact: true })).toBeVisible();
    await expect(modal.getByRole("button", { name: "Mover para Entregue" })).toHaveCount(0);
    await expect(modal.getByText("O Zalek360 não emite nota fiscal")).toBeVisible();
    const numero = modal.getByLabel("Número da nota fiscal");
    const dataEmissao = modal.getByLabel("Data de emissão");
    await expect(dataEmissao).toHaveValue(hoje);

    // Data futura é recusada na própria tela.
    await dataEmissao.fill(somarDias(hoje, 1));
    await expect(modal.getByText("Informe uma data até hoje.")).toBeVisible();
    await expect(modal.getByRole("button", { name: "Mover para Nota fiscal emitida", exact: true })).toBeDisabled();
    await dataEmissao.fill(hoje);
    await numero.fill(numeroNf);

    // 360 px: nem a página nem o modal rolam na horizontal.
    await page.setViewportSize({ width: 360, height: 800 });
    await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), { message: "página rola na horizontal em 360 px" }).toBe(true);
    await expect.poll(() => modal.evaluate((el) => el.scrollWidth <= el.clientWidth), { message: "modal rola na horizontal em 360 px" }).toBe(true);
    await page.setViewportSize({ width: 1280, height: 900 });

    const emitindo = page.waitForResponse(r => r.url().endsWith(`/api/pedidos/${pedido.id}/status`) && r.request().method() === "PATCH");
    await modal.getByRole("button", { name: "Mover para Nota fiscal emitida", exact: true }).click();
    expect((await emitindo).status()).toBe(200);
    await expect(modal).toHaveCount(0);

    const descricao = `NF ${numeroNf} emitida em ${dataBr(hoje)}`;
    const historico = page.locator("section").filter({ has: page.getByRole("heading", { name: "Histórico do pedido" }) });
    await expect(historico.getByText(descricao, { exact: false })).toBeVisible();
    const cartaoNf = page.locator("section").filter({ has: page.getByRole("heading", { name: "Nota fiscal" }) });
    await expect(cartaoNf).toContainText(numeroNf);
    await expect(cartaoNf).toContainText(dataBr(hoje));
    const detalhe = await (await page.request.get(`/api/pedidos/${pedido.id}`)).json();
    expect(detalhe).toMatchObject({ situacao: "NotaFiscalEmitida", numeroNotaFiscal: numeroNf, dataEmissaoNotaFiscal: hoje, proximaSituacao: "Entregue", podeCancelar: true });

    // Lista: a situação aparece como aba.
    await page.goto(`/pedidos?status=NotaFiscalEmitida`);
    await expect(page.getByRole("tab", { name: /^Nota fiscal emitida/ })).toHaveAttribute("aria-selected", "true");
    await expect(page.locator(`a[href="/pedidos/${pedido.id}"]`).first()).toBeVisible();

    // Entregue depois da NF; o número e a data continuam no detalhe.
    await page.goto(`/pedidos/${pedido.id}`);
    await page.getByRole("button", { name: "Atualizar status", exact: true }).click();
    await expect(modal.getByLabel("Número da nota fiscal")).toHaveCount(0);
    const entregando = page.waitForResponse(r => r.url().endsWith(`/api/pedidos/${pedido.id}/status`) && r.request().method() === "PATCH");
    await modal.getByRole("button", { name: "Mover para Entregue", exact: true }).click();
    expect((await entregando).status()).toBe(200);
    await expect(modal).toHaveCount(0);
    await expect(page.getByText("Fluxo concluído.", { exact: false })).toContainText(descricao);
    await expect(cartaoNf).toContainText(numeroNf);
    expect((await (await page.request.get(`/api/pedidos/${pedido.id}`)).json())).toMatchObject({ situacao: "Entregue", numeroNotaFiscal: numeroNf });
    expect(erros).toEqual([]);
  });
}

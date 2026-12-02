import { expect, test, type Locator, type Page } from "@playwright/test";
import { mkdir } from "node:fs/promises";
import path from "node:path";

// Ensaio completo do roteiro da apresentação (docs/apresentacao/ROTEIRO.md), como Gestor, no ambiente
// zalek360-apresentacao recém-resetado. Gera as capturas numeradas do plano B em docs/apresentacao/capturas.
const PASTA = path.resolve("../docs/apresentacao/capturas");
const CNPJ_DUPLICADO = "12.345.678/0001-95"; // Metalúrgica Horizonte (seed)
const CNPJ_ACADEMIA = "38.221.907/0001-53";
const PRODUTO = "Camiseta preta GG Homem-Aranha";
// PNG 16x16 só para a referência visual (a foto real é escolhida ao vivo).
const png = Buffer.from("iVBORw0KGgoAAAANSUhEUgAAABAAAAAQCAIAAACQkWg2AAAAHElEQVR4nGNQc7yDFX2dz4UVMYxqGNXANWw1AABgfnCQSrM/TAAAAABJRU5ErkJggg==", "base64");

const campo = (raiz: Page | Locator, rotulo: string) =>
  raiz.locator("label").filter({ hasText: new RegExp(`^${rotulo.replace(/[()$]/g, (c) => "\\" + c)}`) }).locator("..");

let n = 0;
async function foto(page: Page, nome: string, inteira = false) {
  n += 1;
  await expect(page.getByRole("status", { name: "Carregando dados" })).toHaveCount(0); // espera os dados carregarem
  await page.waitForTimeout(400); // deixa animações e toasts assentarem
  await page.screenshot({ path: path.join(PASTA, `${String(n).padStart(2, "0")}-${nome}.png`), fullPage: inteira, animations: "disabled" });
}

type Materia = { id: string; nome: string; quantidadeDisponivel: number; quantidadeReservada: number; saldoDisponivel: number };
async function estoque(page: Page, nome: string): Promise<Materia> {
  const lista: Materia[] = await (await page.request.get("/api/estoque/materias-primas")).json();
  const m = lista.find((x) => x.nome === nome);
  if (!m) throw new Error(`Matéria-prima ausente: ${nome}`);
  return m;
}

test("Roteiro da apresentação: cliente → orçamento → pedido com falta → entrada → produção → entrega", async ({ page }) => {
  await mkdir(PASTA, { recursive: true });
  const erros: string[] = []; page.on("pageerror", (e) => erros.push(e.message));
  // Diagnóstico: registra no log qualquer resposta de API com erro ou requisição que falhou (ex.: PDF intermitente).
  page.on("response", (r) => { if (r.url().includes("/api/") && r.status() >= 400) console.log(`[api] ${r.status()} ${r.request().method()} ${r.url()}`); });
  page.on("requestfailed", (r) => console.log(`[falha] ${r.method()} ${r.url()} ${r.failure()?.errorText ?? ""}`));

  // ---------------------------------------------------------------- 1. Login (Gestor) e dashboard
  await page.goto("/login");
  await page.getByLabel("E-mail").fill("gestao@zalekpersonalizados.com.br");
  await page.getByRole("textbox", { name: "Senha" }).fill("Zalek@2026");
  await foto(page, "login");
  await page.getByRole("button", { name: "Entrar", exact: true }).click();
  await expect(page).toHaveURL(/\/dashboard$/);
  await foto(page, "dashboard", true);

  // ---------------------------------------------------------------- 2. Estoque e produto com composição
  const camisetaAntes = await estoque(page, "Camiseta preta GG");
  const estampaAntes = await estoque(page, "Estampa Homem-Aranha");
  expect(camisetaAntes).toMatchObject({ quantidadeDisponivel: 10, quantidadeReservada: 0 });
  expect(estampaAntes).toMatchObject({ quantidadeDisponivel: 4, quantidadeReservada: 0 });
  await page.getByRole("navigation", { name: "Menu principal" }).getByRole("link", { name: "Estoque", exact: true }).click();
  await expect(page.getByText("Estampa Homem-Aranha", { exact: true }).first()).toBeVisible();
  await foto(page, "estoque-materias-primas", true);
  await page.getByRole("navigation", { name: "Menu principal" }).getByRole("link", { name: "Produtos", exact: true }).click();
  await page.getByRole("textbox", { name: "Pesquisar produtos" }).fill("Homem-Aranha");
  await expect(page.getByText(PRODUTO, { exact: true }).first()).toBeVisible();
  await foto(page, "produto-composicao");

  // ---------------------------------------------------------------- 3. Cliente: pesquisa, duplicidade e cadastro
  await page.getByRole("navigation", { name: "Menu principal" }).getByRole("link", { name: "Clientes", exact: true }).click();
  await page.getByRole("textbox", { name: "Pesquisar clientes" }).fill("Academia Movimento");
  await expect(page.getByText("Nenhum cliente encontrado para", { exact: false })).toBeVisible();
  await foto(page, "cliente-nao-encontrado");
  await page.getByRole("button", { name: "Cadastrar novo cliente" }).click();
  await expect(page).toHaveURL(/\/clientes\/novo/);
  await page.getByRole("radio", { name: "Pessoa jurídica" }).click();
  const cnpj = page.getByRole("textbox", { name: /^CNPJ/ });
  await cnpj.fill(CNPJ_DUPLICADO); await cnpj.press("Tab");
  await expect(page.getByText("Este CNPJ já está cadastrado", { exact: false })).toBeVisible();
  await foto(page, "cliente-cnpj-duplicado");
  await cnpj.fill(CNPJ_ACADEMIA); await cnpj.press("Tab");
  await expect(page.getByText("Este CNPJ já está cadastrado", { exact: false })).toHaveCount(0);
  await page.getByLabel("Razão social").fill("Academia Movimento Ltda.");
  await page.getByLabel("Nome fantasia").fill("Academia Movimento");
  await page.getByRole("tab", { name: "Contato", exact: true }).click();
  await page.getByLabel("E-mail", { exact: true }).fill("rafael@academiamovimento.com.br");
  const clienteSalvo = page.waitForResponse((r) => r.url().endsWith("/api/clientes") && r.request().method() === "POST");
  await page.getByRole("button", { name: "Salvar cliente", exact: true }).click();
  const respCliente = await clienteSalvo; expect(respCliente.status(), await respCliente.text()).toBe(201);
  const cliente = await respCliente.json();
  await expect(page).toHaveURL(new RegExp(`/clientes/${cliente.id}$`));
  await foto(page, "cliente-cadastrado");

  // ---------------------------------------------------------------- 4. Orçamento: cálculo, referência, PDF, apresentar, contato
  await page.getByRole("button", { name: "Novo orçamento" }).first().click();
  await expect(page).toHaveURL(/\/orcamentos\/novo\?clienteId=/);
  await expect(page.getByRole("button", { name: "Trocar", exact: true })).toBeVisible();
  await page.getByRole("button", { name: "Adicionar item", exact: true }).click();
  const produtos: { id: string; nome: string }[] = await (await page.request.get("/api/produtos")).json();
  const aranha = produtos.find((p) => p.nome === PRODUTO)!;
  await campo(page, "Produto").getByRole("combobox").selectOption(aranha.id);
  await campo(page, "Quantidade").getByRole("textbox").fill("5");
  const valor = campo(page, "Valor unitário (R$)").getByRole("textbox");
  await expect(valor).toHaveValue(/59,90/); // vem do preço de venda do produto
  const tipo = campo(page, "Tipo de personalização").getByRole("combobox");
  const tipos = await tipo.locator("option").allTextContents();
  const dtf = tipos.find((t) => /dtf/i.test(t));
  if (dtf) await tipo.selectOption({ label: dtf }); else await tipo.selectOption({ index: 1 });
  await page.getByRole("combobox", { name: "Cor da peça" }).selectOption({ label: "Preta" });
  await page.locator('input[type="file"]').setInputFiles({ name: "referencia-homem-aranha.png", mimeType: "image/png", buffer: png });
  await expect(page.getByRole("img", { name: "Prévia de referencia-homem-aranha.png" })).toBeVisible();
  await foto(page, "orcamento-novo", true);
  const salvando = page.waitForResponse((r) => r.url().endsWith("/api/orcamentos") && r.request().method() === "POST");
  await page.getByRole("button", { name: "Salvar orçamento", exact: true }).click();
  const respOrc = await salvando; expect(respOrc.status(), await respOrc.text()).toBe(201);
  const orc = await respOrc.json();
  expect(orc.resumo.valorTotal).toBe(299.5);
  await expect(page).toHaveURL(new RegExp(`/orcamentos/${orc.id}$`));
  await foto(page, "orcamento-em-elaboracao");

  let modal = page.getByRole("dialog");
  await page.getByRole("button", { name: "Apresentar ao cliente", exact: true }).click();
  modal = page.getByRole("dialog", { name: "Enviar proposta", exact: true });
  await modal.getByLabel("Canal de envio").selectOption("WhatsApp");
  await modal.getByLabel("WhatsApp do cliente").fill("47997314520");
  await expect(modal.getByLabel("Mensagem ao cliente")).not.toHaveValue(/custo|margem/i);
  await foto(page, "orcamento-apresentar");
  const baixando = page.waitForEvent("download");
  await modal.getByRole("button", { name: "Baixar PDF da proposta" }).click();
  const pdf = await baixando; await pdf.saveAs(path.join(PASTA, "orcamento-academia-movimento.pdf"));
  await modal.getByRole("checkbox", { name: "Já enviei a mensagem e anexei o PDF ao cliente." }).check();
  await modal.getByRole("button", { name: "Confirmar apresentação" }).click(); await expect(modal).toHaveCount(0);

  await page.getByRole("button", { name: "Registrar contato", exact: true }).click();
  modal = page.getByRole("dialog", { name: "Registrar contato", exact: true });
  await modal.getByRole("radio", { name: "WhatsApp" }).click();
  await modal.getByLabel("O que foi conversado").fill("Rafael confirmou 5 camisetas GG com a estampa do Homem-Aranha.");
  await modal.getByRole("button", { name: "Registrar contato", exact: true }).click(); await expect(modal).toHaveCount(0);
  await foto(page, "orcamento-aguardando-retorno");

  // ---------------------------------------------------------------- 5. Aprovar → pedido com reserva e pendência
  await page.getByRole("button", { name: "Registrar decisão", exact: true }).click();
  modal = page.getByRole("dialog", { name: "Registrar decisão do cliente", exact: true });
  await modal.getByRole("radio", { name: "Aprovado", exact: true }).click();
  await modal.getByRole("radio", { name: "WhatsApp" }).click();
  await modal.getByRole("button", { name: "Continuar", exact: true }).click();
  modal = page.getByRole("dialog", { name: "Aprovar orçamento e gerar pedido" });
  await foto(page, "orcamento-aprovar");
  const aprovando = page.waitForResponse((r) => r.url().endsWith(`/api/orcamentos/${orc.id}/decisao`) && r.request().method() === "POST");
  await modal.getByRole("button", { name: "Aprovar e gerar pedido" }).click();
  const respDec = await aprovando; expect(respDec.status(), await respDec.text()).toBe(200);
  const pedido = (await respDec.json()).pedidoGerado;
  const numeroPedido = `#${String(pedido.numero).padStart(6, "0")}`;
  await page.getByRole("dialog", { name: "Pedido gerado com sucesso" }).getByRole("button", { name: `Ver pedido ${numeroPedido}` }).click();
  await expect(page).toHaveURL(new RegExp(`/pedidos/${pedido.id}$`));
  await expect(page.getByText("Há pendências de materiais ou ficha técnica.", { exact: false })).toBeVisible();
  expect(await estoque(page, "Camiseta preta GG")).toMatchObject({ quantidadeDisponivel: 10, quantidadeReservada: 5 });
  expect(await estoque(page, "Estampa Homem-Aranha")).toMatchObject({ quantidadeDisponivel: 4, quantidadeReservada: 4 });
  await foto(page, "pedido-pendencia", true);
  await page.getByRole("button", { name: "Atualizar status", exact: true }).click();
  modal = page.getByRole("dialog", { name: /Atualizar status do pedido/ });
  await modal.getByRole("button", { name: "Mover para Em produção" }).click();
  await expect(modal.getByRole("alert")).toBeVisible();
  await foto(page, "pedido-producao-bloqueada");
  await page.keyboard.press("Escape");

  // ---------------------------------------------------------------- 6. Entrada de estampas → pendência resolvida → produção → entrega
  await page.getByRole("navigation", { name: "Menu principal" }).getByRole("link", { name: "Estoque", exact: true }).click();
  await page.getByRole("tab", { name: /^Repor estoque/ }).click();
  await page.getByRole("button", { name: "Planejar compra de Estampa Homem-Aranha", exact: true }).click();
  modal = page.getByRole("dialog", { name: "Planejar compra de matéria-prima" });
  const qtd = modal.locator("label").filter({ hasText: "Quantidade" }).locator("..").getByRole("spinbutton");
  await qtd.fill("10");
  const fornecedor = modal.getByLabel("Fornecedor");
  if (await fornecedor.count()) await fornecedor.fill("Estamparia Joinville");
  await foto(page, "compra-planejar");
  const comprando = page.waitForResponse((r) => r.url().endsWith("/api/estoque/compras") && r.request().method() === "POST");
  await modal.getByRole("button", { name: "Salvar compra" }).click(); expect((await comprando).status()).toBe(201);
  await expect(modal).toHaveCount(0);
  await page.getByRole("tab", { name: /^Compras e entradas/ }).click();
  const linhaCompra = page.getByRole("row").filter({ hasText: "Estampa Homem-Aranha" }).filter({ hasText: "Planejada" });
  await foto(page, "compra-planejada");
  await linhaCompra.getByRole("button", { name: "Marcar compra de Estampa Homem-Aranha como recebida", exact: true }).click();
  await expect(linhaCompra).toHaveCount(0);
  expect(await estoque(page, "Estampa Homem-Aranha")).toMatchObject({ quantidadeDisponivel: 14 });

  await page.getByRole("navigation", { name: "Menu principal" }).getByRole("link", { name: "Pedidos", exact: true }).click();
  await page.getByText(numeroPedido, { exact: true }).first().click();
  await expect(page).toHaveURL(new RegExp(`/pedidos/${pedido.id}$`));
  await page.getByRole("button", { name: "Carregar ficha técnica" }).click();
  await expect(page.getByText("Há pendências de materiais ou ficha técnica.", { exact: false })).toHaveCount(0);
  expect(await estoque(page, "Estampa Homem-Aranha")).toMatchObject({ quantidadeDisponivel: 14, quantidadeReservada: 5 });
  await foto(page, "pedido-materiais-reservados", true);

  for (const [status, arquivo] of [["Em produção", "pedido-em-producao"], ["Pronto", "pedido-pronto"], ["Nota fiscal emitida", "pedido-nota-fiscal"], ["Entregue", "pedido-entregue"]] as const) {
    await page.getByRole("button", { name: "Atualizar status", exact: true }).click();
    modal = page.getByRole("dialog", { name: /Atualizar status do pedido/ });
    const atualizando = page.waitForResponse((r) => r.url().endsWith(`/api/pedidos/${pedido.id}/status`) && r.request().method() === "PATCH");
    await modal.getByRole("button", { name: `Mover para ${status}`, exact: true }).click();
    expect((await atualizando).status()).toBe(200); await expect(modal).toHaveCount(0);
    if (status === "Em produção") {
      // Baixa no estoque ao iniciar a produção.
      expect(await estoque(page, "Camiseta preta GG")).toMatchObject({ quantidadeDisponivel: 5, quantidadeReservada: 0 });
      expect(await estoque(page, "Estampa Homem-Aranha")).toMatchObject({ quantidadeDisponivel: 9, quantidadeReservada: 0 });
    }
    if (status === "Em produção" || status === "Entregue") await foto(page, arquivo, true);
  }
  await expect(page.getByText("Fluxo concluído.", { exact: false })).toBeVisible();

  // ---------------------------------------------------------------- 7. Estoque final, alerta de mínimo, histórico do cliente
  await page.goto("/estoque");
  await foto(page, "estoque-final", true);
  await page.goto("/dashboard");
  await foto(page, "dashboard-final", true);
  await page.goto(`/clientes/${cliente.id}`);
  await expect(page.getByText(`#${String(orc.numero).padStart(6, "0")}`).first()).toBeVisible();
  await foto(page, "cliente-historico", true);

  expect(erros).toEqual([]);
});

import { expect, test, type Locator, type Page } from "@playwright/test";
import { cpfNovo, entrar } from "./apoio";

/**
 * Aceite do item 8 (onda 2): referências de produtos (PRD-…) e matérias-primas (MP-…).
 * O banco da revisão persiste entre execuções: códigos gerados são conferidos por formato e as referências
 * próprias usam um sufixo único por execução (maiúsculas, até 20 caracteres).
 */
const sufixo = () => Date.now().toString(36).toUpperCase();
const ERRO_DUPLICADA = "Escolha uma referência que ainda não esteja cadastrada.";

function errosDaPagina(page: Page) {
  const erros: string[] = []; page.on("pageerror", e => erros.push(e.message)); return erros;
}

/** Sem rolagem horizontal na página nem dentro do diálogo aberto, em 360 px e 1280 px. */
async function semRolagemHorizontal(page: Page, dialogo?: Locator) {
  for (const width of [360, 1280]) {
    await page.setViewportSize({ width, height: 900 });
    await page.evaluate(() => window.scrollTo(0, 0));
    await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), { message: `rolagem horizontal em ${width} px` }).toBe(true);
    if (dialogo) await expect.poll(() => dialogo.evaluate(el => el.scrollWidth <= el.clientWidth), { message: `diálogo rola na horizontal em ${width} px` }).toBe(true);
  }
}

async function postar<T = { id: string; versao: number; referencia: string }>(page: Page, url: string, data: unknown, status = 201): Promise<T> {
  const r = await page.request.post(url, { data });
  expect(r.status(), `${url}: ${await r.text()}`).toBe(status);
  return r.json();
}

for (const admin of [false, true]) {
  const perfil = admin ? "Administrador" : "Gestor";

  test(`${perfil}: produto recebe PRD-…, edita a referência, recusa duplicada no campo e a pesquisa encontra`, async ({ page }) => {
    test.setTimeout(90_000);
    const erros = errosDaPagina(page);
    await entrar(page, admin);
    const s = sufixo();
    const nome = `Produto Ref ${perfil} ${s}`;
    const propria = `E2E-${s}`;

    await page.goto("/produtos");
    await page.getByRole("button", { name: "Novo produto", exact: true }).click();
    const novo = page.getByRole("dialog", { name: "Novo produto" });
    const campoNovo = novo.getByLabel("Referência", { exact: true });
    await expect(campoNovo).toHaveAttribute("placeholder", "Gerada automaticamente");
    await expect(campoNovo).toHaveValue("");
    await semRolagemHorizontal(page, novo);
    await novo.getByLabel("Nome do produto").fill(nome);
    await novo.getByLabel("Categoria", { exact: false }).selectOption("Caneca");
    const criacao = page.waitForResponse(r => r.url().endsWith("/api/produtos") && r.request().method() === "POST");
    await novo.getByRole("button", { name: "Salvar produto", exact: true }).click();
    const respostaCriacao = await criacao; expect(respostaCriacao.status()).toBe(201);
    const produto = await respostaCriacao.json();
    expect(produto.referencia).toMatch(/^PRD-\d{4,}$/);
    await expect(novo).toHaveCount(0);

    // A pesquisa de produtos encontra pela referência gerada, e o cartão mostra a referência.
    const pesquisa = page.getByRole("textbox", { name: "Pesquisar produtos" });
    await pesquisa.fill(produto.referencia);
    const cartao = page.getByRole("article").filter({ has: page.getByRole("heading", { name: nome, exact: true }) });
    await expect(cartao).toBeVisible();
    await expect(cartao).toContainText(produto.referencia);

    // Edição: mostra a atual, converte para maiúsculas ao digitar e grava a referência própria.
    await cartao.getByRole("button", { name: `Editar ${nome}`, exact: true }).click();
    const edicao = page.getByRole("dialog", { name: "Editar produto" });
    const campoEdicao = edicao.getByLabel("Referência", { exact: true });
    await expect(campoEdicao).toHaveValue(produto.referencia);
    await campoEdicao.fill(propria.toLowerCase());
    await expect(campoEdicao).toHaveValue(propria);
    const salvando = page.waitForResponse(r => r.url().endsWith(`/api/produtos/${produto.id}`) && r.request().method() === "PUT");
    await edicao.getByRole("button", { name: "Salvar produto", exact: true }).click();
    const respostaEdicao = await salvando; expect(respostaEdicao.status()).toBe(200);
    expect((await respostaEdicao.json()).referencia).toBe(propria);
    await expect(edicao).toHaveCount(0);
    await pesquisa.fill(propria.toLowerCase());
    await expect(cartao).toBeVisible();
    await expect(cartao).toContainText(propria);

    // Duplicada: outro produto tentando usar a mesma referência recebe 409 com o erro no campo.
    const outroNome = `Outro Ref ${perfil} ${s}`;
    await postar(page, "/api/produtos", { nome: outroNome, categoria: "Caneca", descricaoBase: "" });
    await pesquisa.fill(outroNome);
    const outroCartao = page.getByRole("article").filter({ has: page.getByRole("heading", { name: outroNome, exact: true }) });
    await outroCartao.getByRole("button", { name: `Editar ${outroNome}`, exact: true }).click();
    const edicaoOutro = page.getByRole("dialog", { name: "Editar produto" });
    const campoOutro = edicaoOutro.getByLabel("Referência", { exact: true });
    await campoOutro.fill(propria);
    const conflito = page.waitForResponse(r => r.url().includes("/api/produtos/") && r.request().method() === "PUT");
    await edicaoOutro.getByRole("button", { name: "Salvar produto", exact: true }).click();
    const respostaConflito = await conflito; expect(respostaConflito.status()).toBe(409);
    expect((await respostaConflito.json()).code).toBe("REFERENCIA_DUPLICADA");
    await expect(edicaoOutro.getByText(ERRO_DUPLICADA)).toBeVisible();
    await expect(campoOutro).toHaveAttribute("aria-invalid", "true");
    await expect(edicaoOutro).toBeVisible();
    await semRolagemHorizontal(page, edicaoOutro);
    await page.keyboard.press("Escape"); await expect(edicaoOutro).toHaveCount(0);

    // Duplicar produto: a cópia ganha uma referência nova pela sequência, nunca a da origem.
    await pesquisa.fill(propria);
    await cartao.getByRole("button", { name: `Duplicar ${nome}`, exact: true }).click();
    await page.getByLabel("Nome da cópia").fill(`Cópia ${nome}`);
    const duplicando = page.waitForResponse(r => r.url().endsWith(`/api/produtos/${produto.id}/duplicar`));
    await page.getByRole("button", { name: "Confirmar", exact: true }).click();
    const respostaCopia = await duplicando; expect(respostaCopia.status()).toBe(201);
    const copia = await respostaCopia.json();
    expect(copia.referencia).toMatch(/^PRD-\d{4,}$/);
    expect(copia.referencia).not.toBe(propria);
    expect(erros).toEqual([]);
  });

  test(`${perfil}: matéria-prima recebe MP-…, edita a referência, recusa duplicada no campo e aparece nos filtros`, async ({ page }) => {
    test.setTimeout(90_000);
    const erros = errosDaPagina(page);
    await entrar(page, admin);
    const s = sufixo();
    const nome = `Material Ref ${perfil} ${s}`;
    const propria = `MPE2E-${s}`;
    // A busca de matérias-primas filtra a lista já carregada: a segunda matéria-prima é criada antes de abrir a tela.
    const outroNome = `Outro Material Ref ${perfil} ${s}`;
    await postar(page, "/api/estoque/materias-primas", { nome: outroNome, unidade: "un", quantidadeDisponivel: 0, estoqueMinimo: 0 });

    await page.goto("/estoque");
    await page.getByRole("button", { name: "Nova matéria-prima", exact: true }).click();
    const novo = page.getByRole("dialog", { name: "Nova matéria-prima" });
    const campoNovo = novo.getByLabel("Referência", { exact: true });
    await expect(campoNovo).toHaveAttribute("placeholder", "Gerada automaticamente");
    await semRolagemHorizontal(page, novo);
    await novo.getByLabel("Nome do material").fill(nome);
    const criacao = page.waitForResponse(r => r.url().endsWith("/api/estoque/materias-primas") && r.request().method() === "POST");
    await novo.getByRole("button", { name: "Salvar matéria-prima", exact: true }).click();
    const respostaCriacao = await criacao; expect(respostaCriacao.status()).toBe(201);
    const material = await respostaCriacao.json();
    expect(material.referencia).toMatch(/^MP-\d{4,}$/);
    await expect(novo).toHaveCount(0);

    // Coluna Referência na tabela; a busca local também encontra pela referência.
    const painel = page.getByRole("tabpanel");
    await expect(painel.getByRole("columnheader", { name: "Referência" }).first()).toBeVisible();
    await page.getByRole("textbox", { name: "Buscar matérias-primas" }).fill(material.referencia);
    const linha = painel.getByRole("row").filter({ has: page.getByText(nome, { exact: true }) });
    await expect(linha).toBeVisible();
    await expect(linha.getByRole("cell").first()).toHaveText(material.referencia);

    // Edição com referência própria digitada em minúsculas.
    await linha.getByRole("button", { name: `Editar matéria-prima ${nome}`, exact: true }).click();
    const edicao = page.getByRole("dialog", { name: "Editar matéria-prima" });
    const campoEdicao = edicao.getByLabel("Referência", { exact: true });
    await expect(campoEdicao).toHaveValue(material.referencia);
    await campoEdicao.fill(propria.toLowerCase());
    await expect(campoEdicao).toHaveValue(propria);
    const salvando = page.waitForResponse(r => r.url().endsWith(`/api/estoque/materias-primas/${material.id}`) && r.request().method() === "PUT");
    await edicao.getByRole("button", { name: "Salvar matéria-prima", exact: true }).click();
    const respostaEdicao = await salvando; expect(respostaEdicao.status()).toBe(200);
    expect((await respostaEdicao.json()).referencia).toBe(propria);
    await expect(edicao).toHaveCount(0);
    await page.getByRole("textbox", { name: "Buscar matérias-primas" }).fill(propria);
    await expect(linha.getByRole("cell").first()).toHaveText(propria);

    // Duplicada: outra matéria-prima tentando usar a mesma referência.
    await page.getByRole("textbox", { name: "Buscar matérias-primas" }).fill(outroNome);
    const outraLinha = painel.getByRole("row").filter({ has: page.getByText(outroNome, { exact: true }) });
    await outraLinha.getByRole("button", { name: `Editar matéria-prima ${outroNome}`, exact: true }).click();
    const edicaoOutra = page.getByRole("dialog", { name: "Editar matéria-prima" });
    const campoOutra = edicaoOutra.getByLabel("Referência", { exact: true });
    await campoOutra.fill(propria);
    const conflito = page.waitForResponse(r => r.url().includes("/api/estoque/materias-primas/") && r.request().method() === "PUT");
    await edicaoOutra.getByRole("button", { name: "Salvar matéria-prima", exact: true }).click();
    const respostaConflito = await conflito; expect(respostaConflito.status()).toBe(409);
    expect((await respostaConflito.json()).code).toBe("REFERENCIA_DUPLICADA");
    await expect(edicaoOutra.getByText(ERRO_DUPLICADA)).toBeVisible();
    await expect(campoOutra).toHaveAttribute("aria-invalid", "true");
    await semRolagemHorizontal(page, edicaoOutra);
    await page.keyboard.press("Escape"); await expect(edicaoOutra).toHaveCount(0);

    // Selects de matéria-prima: "REF · Nome", com o id como valor (compra e filtro de movimentações).
    await page.getByRole("button", { name: "Planejar compra", exact: true }).click();
    const compra = page.getByRole("dialog", { name: "Planejar compra de matéria-prima" });
    await expect(compra.locator(`option[value="${material.id}"]`)).toHaveText(`${propria} · ${nome} (un)`);
    await page.keyboard.press("Escape"); await expect(compra).toHaveCount(0);
    await page.goto("/estoque?aba=movimentacoes");
    const filtro = page.getByRole("combobox", { name: "Filtrar movimentações por matéria-prima" });
    await expect(filtro.locator(`option[value="${material.id}"]`)).toHaveText(`${propria} · ${nome}`);
    expect(erros).toEqual([]);
  });
}

test("Gestor: orçamento e pedido mostram a referência do produto no item e no select", async ({ page }) => {
  test.setTimeout(90_000);
  const erros = errosDaPagina(page);
  await entrar(page);
  const s = sufixo();
  const referencia = `ORC-${s}`;
  const nome = `Produto Orçamento Ref ${s}`;
  const produto = await postar(page, "/api/produtos", { nome, categoria: "Caneca", descricaoBase: "", precoVenda: 40, referencia: referencia.toLowerCase() });
  expect(produto.referencia).toBe(referencia);
  const cpf = cpfNovo();
  const cliente = await postar(page, "/api/clientes", { tipoPessoa: "PessoaFisica", documento: cpf, nomeRazaoSocial: `Cliente Ref ${cpf}`, email: `ref.${cpf}@example.test` });
  const opcoes = await (await page.request.get("/api/produtos/opcoes")).json();
  const orcamento = await postar<{ id: string; versao: number; itens: { produtoReferencia: string }[] }>(page, "/api/orcamentos", {
    clienteId: cliente.id, validade: new Date(Date.now() + 15 * 86400000).toISOString().slice(0, 10), prazoEstimadoDiasUteis: 5, desconto: 0,
    itens: [{ produtoId: produto.id, quantidade: 2, valorUnitario: 40, valorPersonalizacaoUnitario: 0, tipoPersonalizacao: opcoes.tiposPersonalizacao[0], corPeca: "Preta", anexoIds: [] }],
  });
  expect(orcamento.itens[0].produtoReferencia).toBe(referencia);

  // Detalhe do orçamento: "1. REF · Nome".
  await page.goto(`/orcamentos/${orcamento.id}`);
  await expect(page.getByText(`1. ${referencia} · ${nome}`)).toBeVisible();

  // Edição do orçamento: a opção do produto traz a referência e mantém o id como valor.
  await page.goto(`/orcamentos/${orcamento.id}/editar`);
  await expect(page.locator(`option[value="${produto.id}"]`).first()).toHaveText(`${referencia} · ${nome}`);

  // Pedido gerado: o item mostra a referência registrada no orçamento.
  const aguardando = await page.request.post(`/api/orcamentos/${orcamento.id}/aguardando-retorno`, { data: { meioApresentacao: "Email", versao: orcamento.versao } });
  expect(aguardando.status(), await aguardando.text()).toBe(200);
  const aprovado = await page.request.post(`/api/orcamentos/${orcamento.id}/decisao`, { data: { resultado: "Aprovado", meioContato: "Email", dataHora: new Date().toISOString(), versao: (await aguardando.json()).versao } });
  expect(aprovado.status(), await aprovado.text()).toBe(200);
  const pedido = (await aprovado.json()).pedidoGerado;
  await page.goto(`/pedidos/${pedido.id}`);
  await expect(page.getByRole("cell").filter({ hasText: `${referencia} · ${nome}` })).toBeVisible();
  await semRolagemHorizontal(page);
  expect(erros).toEqual([]);
});

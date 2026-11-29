import { expect, test, type Page } from "@playwright/test";
import { cpfNovo, entrar, garantirOpcao } from "./apoio";

/**
 * Aceite do item 9 (onda 2): listas gerenciáveis no orçamento (cor da peça, cores da arte, local de aplicação),
 * "Cadastrar nova opção" pelo select, inativação em Configurações preservando os itens antigos e categoria de
 * matéria-prima. O banco da revisão persiste: todos os nomes levam um sufixo único por execução.
 */
const sufixo = () => Date.now().toString(36).toUpperCase();

function errosDaPagina(page: Page) {
  const erros: string[] = []; page.on("pageerror", e => erros.push(e.message)); return erros;
}

async function semRolagemHorizontal(page: Page) {
  for (const width of [360, 1280]) {
    await page.setViewportSize({ width, height: 900 });
    await page.evaluate(() => window.scrollTo(0, 0));
    await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), { message: `rolagem horizontal em ${width} px` }).toBe(true);
  }
}

/** Limpeza do banco compartilhado: opções criadas pelo teste não podem ser excluídas; ficam inativas (Administrador). */
async function inativarOpcao(page: Page, id: string) {
  const opcao = (await (await page.request.get("/api/configuracoes/opcoes")).json()).find((o: { id: string }) => o.id === id);
  const r = await page.request.put(`/api/configuracoes/opcoes/${id}`, { data: { ...opcao, ativo: false } });
  expect(r.status(), await r.text()).toBe(200);
}

/** Campo pelo início do rótulo (o asterisco de obrigatório fica no fim). */
const campo = (raiz: Page, rotulo: string) => raiz.locator("label").filter({ hasText: new RegExp(`^${rotulo.replace(/[()$]/g, (c) => "\\" + c)}`) }).locator("..");

test("Gestor cadastra cor pelo select do orçamento; Administrador inativa e o orçamento antigo continua com o texto e editável", async ({ page }) => {
  test.setTimeout(150_000);
  const erros = errosDaPagina(page);
  await entrar(page);
  const s = sufixo();
  const cor = `Cor Aceite ${s}`;
  const local = await garantirOpcao(page, "LocalAplicacao", `Local Aceite ${s}`);
  const cpf = cpfNovo();
  const criado = await page.request.post("/api/clientes", { data: { tipoPessoa: "PessoaFisica", documento: cpf, nomeRazaoSocial: `Cliente Listas ${cpf}`, email: `listas.${cpf}@example.test` } });
  expect(criado.status(), await criado.text()).toBe(201);
  const cliente = await criado.json();
  const [produto] = await (await page.request.get("/api/produtos")).json();

  await page.goto(`/orcamentos/novo?clienteId=${cliente.id}`);
  await expect(page.getByRole("button", { name: "Trocar", exact: true })).toBeVisible();
  await page.getByRole("button", { name: "Adicionar item", exact: true }).click();
  await campo(page, "Produto").getByRole("combobox").selectOption(produto.id);
  await campo(page, "Quantidade").getByRole("textbox").fill("1");
  await campo(page, "Valor unitário (R$)").getByRole("textbox").fill("30,00");
  await campo(page, "Tipo de personalização").getByRole("combobox").selectOption({ index: 1 });

  // "Cadastrar nova opção" ao lado do select: grava pela API e já seleciona.
  await page.getByRole("button", { name: "Cadastrar nova opção: Cor da peça" }).click();
  const dialogo = page.getByRole("dialog", { name: "Cadastrar nova opção" });
  await dialogo.getByLabel("Nome da nova opção").fill(cor);
  const cadastrando = page.waitForResponse(r => r.url().endsWith("/api/catalogo/opcoes") && r.request().method() === "POST");
  await dialogo.getByRole("button", { name: "Salvar opção" }).click();
  const respostaOpcao = await cadastrando; expect(respostaOpcao.status(), await respostaOpcao.text()).toBe(201);
  const opcao = await respostaOpcao.json();
  expect(opcao).toMatchObject({ tipo: "CorPeca", nome: cor, ativo: true });
  await expect(dialogo).toHaveCount(0);
  const selectCor = page.getByRole("combobox", { name: "Cor da peça" });
  await expect(selectCor).toHaveValue(opcao.id);
  await page.getByRole("combobox", { name: "Local de aplicação" }).selectOption(local.id);
  await semRolagemHorizontal(page);

  const salvando = page.waitForResponse(r => r.url().endsWith("/api/orcamentos") && r.request().method() === "POST");
  await page.getByRole("button", { name: "Salvar orçamento", exact: true }).click();
  const resposta = await salvando; expect(resposta.status(), await resposta.text()).toBe(201);
  const orcamento = await resposta.json();
  expect(orcamento.itens[0].personalizacao).toMatchObject({ corPeca: cor, corPecaOpcaoId: opcao.id, localAplicacao: local.nome, localAplicacaoOpcaoId: local.id });
  await expect(page).toHaveURL(new RegExp(`/orcamentos/${orcamento.id}$`));
  await expect(page.getByText(cor, { exact: true })).toBeVisible();

  // Gestor escolhe a categoria da matéria-prima, mas não a gerencia (sem link para Configurações).
  await page.goto("/estoque");
  await page.getByRole("button", { name: "Nova matéria-prima", exact: true }).click();
  const novaMateria = page.getByRole("dialog", { name: "Nova matéria-prima" });
  await expect(novaMateria.getByLabel("Categoria", { exact: true })).toBeVisible();
  await expect(novaMateria.getByRole("link", { name: "Gerenciar categorias" })).toHaveCount(0);
  await page.keyboard.press("Escape");

  // Administrador inativa a cor em Configurações.
  await page.context().clearCookies();
  await entrar(page, true);
  await page.goto("/configuracoes?grupo=CorPeca");
  await expect(page.getByLabel("Grupo de opções")).toHaveValue("CorPeca");
  await page.getByRole("button", { name: `Editar ${cor}`, exact: true }).click();
  const edicaoOpcao = page.getByRole("dialog", { name: "Editar opção" });
  await edicaoOpcao.getByLabel("Opção ativa").uncheck();
  const inativando = page.waitForResponse(r => r.url().includes(`/api/configuracoes/opcoes/${opcao.id}`) && r.request().method() === "PUT");
  await edicaoOpcao.getByRole("button", { name: "Salvar opção" }).click();
  expect((await inativando).status()).toBe(200);
  await expect(page.locator("div.group").filter({ has: page.getByText(cor, { exact: true }) })).toContainText("Inativa");
  // Pelo orçamento, a opção inativa não é recriada nem reativada.
  expect((await page.request.post("/api/catalogo/opcoes", { data: { tipo: "CorPeca", nome: cor } })).status()).toBe(409);

  // O orçamento antigo continua com o texto e pode ser editado mantendo a opção inativa.
  await page.goto(`/orcamentos/${orcamento.id}`);
  await expect(page.getByText(cor, { exact: true })).toBeVisible();
  await page.goto(`/orcamentos/${orcamento.id}/editar`);
  const selectEdicao = page.getByRole("combobox", { name: "Cor da peça" });
  await expect(selectEdicao).toHaveValue(opcao.id);
  await expect(selectEdicao.locator("option:checked")).toHaveText(`${cor} (inativa)`);
  await campo(page, "Observações comerciais").getByRole("textbox").fill(`Editado após inativar ${s}`);
  const editando = page.waitForResponse(r => r.url().endsWith(`/api/orcamentos/${orcamento.id}`) && r.request().method() === "PUT");
  await page.getByRole("button", { name: "Salvar alterações", exact: true }).click();
  const respostaEdicao = await editando; expect(respostaEdicao.status(), await respostaEdicao.text()).toBe(200);
  expect((await respostaEdicao.json()).itens[0].personalizacao).toMatchObject({ corPeca: cor, corPecaOpcaoId: opcao.id });
  await expect(page.getByText(cor, { exact: true })).toBeVisible();

  // Um item novo não oferece a cor inativa (conferido depois de a lista ativa carregar).
  const listas = page.waitForResponse(r => r.url().endsWith("/api/catalogo/opcoes") && r.request().method() === "GET");
  await page.goto(`/orcamentos/novo?clienteId=${cliente.id}`);
  await listas;
  await page.getByRole("button", { name: "Adicionar item", exact: true }).click();
  const coresNovas = page.getByRole("combobox", { name: "Cor da peça" });
  // A lista já carregou: o local ativo criado por este teste aparece no select do item novo.
  await expect(page.getByRole("combobox", { name: "Local de aplicação" }).locator(`option[value="${local.id}"]`)).toBeAttached();
  await expect(coresNovas.locator(`option[value="${opcao.id}"]`)).toHaveCount(0);
  await inativarOpcao(page, local.id);
  expect(erros).toEqual([]);
});

test("Administrador: matéria-prima com categoria da lista, coluna, filtro e link para gerenciar", async ({ page }) => {
  test.setTimeout(90_000);
  const erros = errosDaPagina(page);
  await entrar(page, true);
  const s = sufixo();
  const criada = await page.request.post("/api/configuracoes/opcoes", { data: { tipo: "CategoriaMateriaPrima", nome: `Categoria ${s}`, ativo: true, ordem: 0 } });
  expect(criada.status(), await criada.text()).toBe(201);
  const categoria = await criada.json();
  const nome = `Material Categoria ${s}`;

  await page.goto("/estoque");
  await page.getByRole("button", { name: "Nova matéria-prima", exact: true }).click();
  const dialogo = page.getByRole("dialog", { name: "Nova matéria-prima" });
  await expect(dialogo.getByRole("link", { name: "Gerenciar categorias" })).toHaveAttribute("href", "/configuracoes?grupo=CategoriaMateriaPrima");
  await dialogo.getByLabel("Nome do material").fill(nome);
  await dialogo.getByLabel("Categoria", { exact: true }).selectOption(categoria.id);
  await semRolagemHorizontal(page);
  const salvando = page.waitForResponse(r => r.url().endsWith("/api/estoque/materias-primas") && r.request().method() === "POST");
  await dialogo.getByRole("button", { name: "Salvar matéria-prima", exact: true }).click();
  const resposta = await salvando; expect(resposta.status(), await resposta.text()).toBe(201);
  expect(await resposta.json()).toMatchObject({ categoria: categoria.nome, categoriaOpcaoId: categoria.id });
  await expect(dialogo).toHaveCount(0);

  const painel = page.getByRole("tabpanel");
  await page.getByRole("combobox", { name: "Filtrar por categoria" }).selectOption(categoria.nome);
  const linha = painel.getByRole("row").filter({ has: page.getByText(nome, { exact: true }) });
  await expect(linha).toBeVisible();
  await expect(linha.getByRole("cell").nth(2)).toHaveText(categoria.nome);
  await expect(painel.getByRole("row")).toHaveCount(2); // cabeçalho + a matéria-prima da categoria nova
  await semRolagemHorizontal(page);

  // O link leva ao grupo certo em Configurações.
  await page.getByRole("button", { name: `Editar matéria-prima ${nome}`, exact: true }).click();
  await page.getByRole("dialog", { name: "Editar matéria-prima" }).getByRole("link", { name: "Gerenciar categorias" }).click();
  await expect(page).toHaveURL(/\/configuracoes\?grupo=CategoriaMateriaPrima$/);
  await expect(page.getByLabel("Grupo de opções")).toHaveValue("CategoriaMateriaPrima");
  await expect(page.getByText(categoria.nome, { exact: true })).toBeVisible();
  await inativarOpcao(page, categoria.id);
  expect(erros).toEqual([]);
});

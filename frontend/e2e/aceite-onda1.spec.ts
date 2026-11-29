import { expect, test, type Page } from "@playwright/test";
import { entrar } from "./apoio";

// Aceite da Onda 1 (docs/11-plano-agentes.md): itens 00, 03, 05 e 10, para Gestor e Administrador.
// Dados únicos por execução (cliente, produtos e matérias-primas com sufixo próprio); nada depende da 1ª página.

const perfis = [{ admin: false, nome: "Gestor" }, { admin: true, nome: "Administrador" }];
const sufixo = () => `${Date.now().toString(36)}${Math.floor(Math.random() * 1e4).toString(36)}`;
const aleatorio = (digitos: number) => String(Math.floor(Math.random() * 10 ** digitos)).padStart(digitos, "0");

function cpfAleatorio() {
  let cpf = String(Date.now()).slice(-5) + aleatorio(4);
  for (let peso = 10; peso <= 11; peso++) {
    const resto = [...cpf].reduce((t, d, i) => t + Number(d) * (peso - i), 0) * 10 % 11;
    cpf += resto === 10 ? "0" : String(resto);
  }
  return cpf;
}
function cnpjAleatorio() {
  let cnpj = String(Date.now()).slice(-6) + aleatorio(6);
  for (const pesos of [[5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2], [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2]]) {
    const resto = [...cnpj].reduce((t, d, i) => t + Number(d) * pesos[i], 0) % 11;
    cnpj += resto < 2 ? "0" : String(11 - resto);
  }
  return cnpj;
}
const cnpjFormatado = (c: string) => c.replace(/(\d{2})(\d{3})(\d{3})(\d{4})(\d{2})/, "$1.$2.$3/$4-$5");

function vigiarErros(page: Page) {
  const erros: string[] = []; page.on("pageerror", e => erros.push(e.message)); return erros;
}

/** A página não pode rolar na horizontal em 360 px nem em 1280 px (tabelas rolam dentro do próprio contêiner). */
async function semRolagemHorizontal(page: Page) {
  for (const width of [360, 1280]) {
    await page.setViewportSize({ width, height: 900 });
    await page.evaluate(() => window.scrollTo(0, 0));
    await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), { message: `rolagem horizontal em ${width} px` }).toBe(true);
  }
}

async function postar<T = { id: string; versao: number }>(page: Page, url: string, data: unknown, status = 201): Promise<T> {
  const r = await page.request.post(url, { data });
  expect(r.status(), `${url}: ${await r.text()}`).toBe(status);
  return r.json();
}

async function criarCliente(page: Page, dados: Record<string, string>) {
  return postar<{ id: string; nomeExibicao?: string }>(page, "/api/clientes", dados);
}

/** Orçamento → aguardando retorno → aprovado: devolve o orçamento e o pedido gerado (reservas e pendências entram na aprovação). */
async function pedidoAprovado(page: Page, clienteId: string, produtoId: string, quantidade: number) {
  const opcoes = await (await page.request.get("/api/produtos/opcoes")).json();
  const validade = new Date(Date.now() + 15 * 86400000).toISOString().slice(0, 10);
  const orcamento = await postar<{ id: string; versao: number }>(page, "/api/orcamentos", { clienteId, validade, prazoEstimadoDiasUteis: 5, desconto: 0,
    itens: [{ produtoId, quantidade, valorUnitario: 40, valorPersonalizacaoUnitario: 0, tipoPersonalizacao: opcoes.tiposPersonalizacao[0], corPeca: "Preta", anexoIds: [] }] });
  const aguardando = await postar<{ versao: number }>(page, `/api/orcamentos/${orcamento.id}/aguardando-retorno`, { meioApresentacao: "Email", versao: orcamento.versao }, 200);
  const decisao = await postar<{ pedidoGerado: { id: string; numero: number } }>(page, `/api/orcamentos/${orcamento.id}/decisao`,
    { resultado: "Aprovado", meioContato: "Email", dataHora: new Date().toISOString(), versao: aguardando.versao }, 200);
  return { orcamento, pedido: decisao.pedidoGerado };
}

for (const perfil of perfis) {
  test(`${perfil.nome}: item 3 — lista sinaliza "Sem ficha técnica" e "Falta material", filtro "Com pendência" e indicador do dashboard`, async ({ page }) => {
    test.setTimeout(120_000);
    const erros = vigiarErros(page);
    await entrar(page, perfil.admin);
    const id = sufixo();
    const nomeCliente = `Cliente Pendencia Onda ${id}`;
    const cliente = await criarCliente(page, { tipoPessoa: "PessoaFisica", documento: cpfAleatorio(), nomeRazaoSocial: nomeCliente, email: `pendencia.${id}@example.test` });
    const escasso = await postar(page, "/api/estoque/materias-primas", { nome: `Material Escasso ${id}`, unidade: "un", quantidadeDisponivel: 1, estoqueMinimo: 0 });
    const farto = await postar(page, "/api/estoque/materias-primas", { nome: `Material Farto ${id}`, unidade: "un", quantidadeDisponivel: 100, estoqueMinimo: 0 });
    const semFicha = await postar(page, "/api/produtos", { nome: `Produto Sem Ficha ${id}`, categoria: "Caneca", precoVenda: 40, custo: 12 });
    const comFalta = await postar(page, "/api/produtos", { nome: `Produto Com Falta ${id}`, categoria: "Caneca", precoVenda: 40, custo: 12, materiais: [{ materiaPrimaId: escasso.id, quantidadePorUnidade: 2 }] });
    const completo = await postar(page, "/api/produtos", { nome: `Produto Completo ${id}`, categoria: "Caneca", precoVenda: 40, custo: 12, materiais: [{ materiaPrimaId: farto.id, quantidadePorUnidade: 1 }] });

    const { pedido: pFicha } = await pedidoAprovado(page, cliente.id, semFicha.id, 1);
    const { pedido: pFalta } = await pedidoAprovado(page, cliente.id, comFalta.id, 3);   // precisa de 6, só há 1 → faltam 5
    const { pedido: pOk } = await pedidoAprovado(page, cliente.id, completo.id, 1);

    // Contrato da API (diagnóstico rápido antes da tela).
    const api = await (await page.request.get(`/api/pedidos?clienteId=${cliente.id}&tamanhoPagina=100`)).json();
    const alertas = Object.fromEntries(api.itens.map((p: { id: string; alertas: unknown }) => [p.id, p.alertas]));
    expect(alertas[pFicha.id]).toMatchObject({ semFichaTecnica: true, faltaMaterial: false, prazoVencido: false });
    expect(alertas[pFalta.id]).toMatchObject({ semFichaTecnica: false, faltaMaterial: true, materiaisEmFalta: [`Material Escasso ${id} (faltam 5 un)`], prazoVencido: false });
    expect(alertas[pOk.id]).toMatchObject({ semFichaTecnica: false, faltaMaterial: false, materiaisEmFalta: [], prazoVencido: false });

    const linha = (pedidoId: string) => page.getByRole("row").filter({ has: page.locator(`a[href="/pedidos/${pedidoId}"]`) });
    await page.goto("/pedidos?periodo=todos");
    await page.getByRole("textbox", { name: "Pesquisar pedidos" }).fill(nomeCliente);
    await expect(linha(pFicha.id)).toBeVisible(); await expect(linha(pFalta.id)).toBeVisible(); await expect(linha(pOk.id)).toBeVisible();
    await expect(linha(pFicha.id).getByText("Sem ficha técnica", { exact: true })).toBeVisible();
    await expect(linha(pFicha.id).getByText("Falta material", { exact: true })).toHaveCount(0);
    await expect(linha(pFalta.id).getByText("Falta material", { exact: true })).toBeVisible();
    await expect(linha(pFalta.id).getByText("Sem ficha técnica", { exact: true })).toHaveCount(0);
    await expect(linha(pOk.id).getByRole("list", { name: "Pendências do pedido" })).toHaveCount(0);
    // A dica do selo lista os materiais em falta (mouse e teclado).
    await linha(pFalta.id).getByText("Falta material", { exact: true }).hover();
    await expect(page.getByRole("tooltip")).toContainText(`Material Escasso ${id} (faltam 5 un)`);
    await page.mouse.move(0, 0); await expect(page.getByRole("tooltip")).toHaveCount(0);
    await semRolagemHorizontal(page);

    // Filtro "Com pendência": mantém os dois sinalizados, esconde o pedido sem alerta e fica na URL.
    const filtro = page.getByRole("checkbox", { name: "Com pendência" });
    await filtro.check(); await expect(page).toHaveURL(/comPendencia=true/);
    await expect(linha(pFicha.id)).toBeVisible(); await expect(linha(pFalta.id)).toBeVisible(); await expect(linha(pOk.id)).toHaveCount(0);
    await semRolagemHorizontal(page);
    await filtro.uncheck(); await expect(page).not.toHaveURL(/comPendencia/);
    await expect(linha(pOk.id)).toBeVisible();

    // Indicador do dashboard: mesmo número da API e leva à lista já filtrada.
    await page.goto("/dashboard");
    const total = (await (await page.request.get("/api/dashboard")).json()).indicadores.pedidosComPendencia as number;
    expect(total).toBeGreaterThanOrEqual(2);
    const indicador = page.getByRole("link", { name: /^Pedidos com pendência/ });
    await expect(indicador).toContainText(String(total));
    await indicador.click();
    await expect(page).toHaveURL(/\/pedidos\?.*comPendencia=true/);
    await expect(page.getByRole("checkbox", { name: "Com pendência" })).toBeChecked();
    await page.getByRole("textbox", { name: "Pesquisar pedidos" }).fill(nomeCliente);
    await expect(linha(pFicha.id)).toBeVisible(); await expect(linha(pFalta.id)).toBeVisible(); await expect(linha(pOk.id)).toHaveCount(0);
    expect(erros).toEqual([]);
  });

  test(`${perfil.nome}: item 5 — IE do cliente PJ junto do CNPJ no detalhe do orçamento e do pedido`, async ({ page }) => {
    test.setTimeout(90_000);
    const erros = vigiarErros(page);
    await entrar(page, perfil.admin);
    const id = sufixo(); const cnpj = cnpjAleatorio(); const ie = aleatorio(9);
    const cliente = await criarCliente(page, { tipoPessoa: "PessoaJuridica", documento: cnpj, nomeRazaoSocial: `Empresa IE Onda ${id} Ltda`,
      nomeFantasia: `Fantasia IE ${id}`, inscricaoEstadual: ie, email: `ie.${id}@example.test` });
    const produtos = await (await page.request.get("/api/produtos")).json();
    const { orcamento, pedido } = await pedidoAprovado(page, cliente.id, produtos[0].id, 1);
    const esperado = `PJ · ${cnpjFormatado(cnpj)} · IE ${ie}`;

    await page.goto(`/orcamentos/${orcamento.id}`);
    await expect(page.getByText(esperado, { exact: true })).toBeVisible();
    await page.goto(`/pedidos/${pedido.id}`);
    await expect(page.getByText(esperado, { exact: true })).toBeVisible();
    expect(erros).toEqual([]);
  });

  test(`${perfil.nome}: item 10 — estoque em abas por clique, teclado e URL; Movimentações lista os movimentos`, async ({ page }) => {
    test.setTimeout(120_000);
    const erros = vigiarErros(page);
    await entrar(page, perfil.admin);
    const nome = `Material Movimentos ${sufixo()}`;
    const material = await postar<{ id: string; versao: number }>(page, "/api/estoque/materias-primas", { nome, unidade: "un", quantidadeDisponivel: 5, estoqueMinimo: 0 });
    const ajuste = await page.request.put(`/api/estoque/materias-primas/${material.id}`, { data: { nome, unidade: "un", quantidadeDisponivel: 8, estoqueMinimo: 0 } });
    expect(ajuste.status(), await ajuste.text()).toBe(200);

    const abas = [
      { id: "materias-primas", aba: /^Matérias-primas/, titulo: "Matérias-primas" },
      { id: "produtos", aba: /^Produtos e fichas técnicas/, titulo: "Produtos e fichas técnicas" },
      { id: "compras", aba: /^Compras e entradas/, titulo: "Compras previstas e entradas" },
      { id: "movimentacoes", aba: /^Movimentações/, titulo: "Movimentações de estoque" },
      { id: "repor", aba: /^Repor estoque/, titulo: "Repor estoque" },
    ];
    const caminho = () => { const u = new URL(page.url()); return u.pathname + u.search; };
    const urlDa = (id: string) => id === "materias-primas" ? "/estoque" : `/estoque?aba=${id}`;
    async function conferirAba(a: typeof abas[number]) {
      await expect(page.getByRole("tab", { name: a.aba })).toHaveAttribute("aria-selected", "true");
      await expect(page.getByRole("tab", { selected: true })).toHaveCount(1);
      await expect(page.getByRole("tabpanel").getByRole("heading", { name: a.titulo, exact: true })).toBeVisible();
    }

    // Padrão: Matérias-primas, sem parâmetro na URL.
    await page.goto("/estoque");
    await conferirAba(abas[0]);
    // Clique em cada aba: URL ?aba= e conteúdo da aba.
    for (const a of [...abas.slice(1), abas[0]]) {
      await page.getByRole("tab", { name: a.aba }).click();
      await expect.poll(caminho).toBe(urlDa(a.id));
      await conferirAba(a);
      await semRolagemHorizontal(page);
    }
    // Teclado: setas e Home/End movem a aba ativa, o foco e a URL.
    await page.getByRole("tab", { name: abas[0].aba }).focus();
    await page.keyboard.press("ArrowRight"); await expect.poll(caminho).toBe(urlDa(abas[1].id));
    await expect(page.getByRole("tab", { name: abas[1].aba })).toBeFocused();
    await page.keyboard.press("End"); await expect.poll(caminho).toBe(urlDa(abas[4].id)); await conferirAba(abas[4]);
    await page.keyboard.press("Home"); await expect.poll(caminho).toBe(urlDa(abas[0].id)); await conferirAba(abas[0]);
    // Endereço direto de cada aba.
    for (const a of abas) {
      await page.goto(urlDa(a.id));
      await conferirAba(a);
    }
    // Valor inválido cai em Matérias-primas.
    await page.goto("/estoque?aba=nao-existe");
    await conferirAba(abas[0]);

    // Movimentações: o ajuste mais recente aparece primeiro; o filtro por matéria-prima mostra cadastro (+5) e ajuste (+3).
    await page.goto("/estoque?aba=movimentacoes");
    const painel = page.getByRole("tabpanel");
    await expect(painel.getByRole("row").nth(1)).toContainText(nome);
    await expect(painel.getByRole("row").nth(1)).toContainText("+3");
    // Seleciona pelo id: o texto da opção é "MP-0001 · Nome" desde o item 8.
    await painel.getByRole("combobox", { name: "Filtrar movimentações por matéria-prima" }).selectOption(material.id);
    const linhas = painel.getByRole("row").filter({ hasText: nome });
    await expect(linhas).toHaveCount(2);
    await expect(linhas.nth(0)).toContainText("+3");
    await expect(linhas.nth(1)).toContainText("+5");
    await semRolagemHorizontal(page);
    expect(erros).toEqual([]);
  });

  test(`${perfil.nome}: item 0 — após "Sair" a URL é exatamente /login`, async ({ page }) => {
    test.setTimeout(60_000);
    const erros = vigiarErros(page);
    await entrar(page, perfil.admin);
    await page.goto("/pedidos?periodo=todos");
    await page.getByRole("button", { name: "Sair", exact: true }).click();
    await expect(page).toHaveURL(/\/login$/);
    await expect(page.getByRole("button", { name: "Entrar", exact: true })).toBeVisible();
    await page.waitForLoadState("networkidle");
    // Sem redirecionamento tardio para /login?redirect=… (corrida do item 00).
    const url = new URL(page.url());
    expect(url.pathname + url.search).toBe("/login");
    // A sessão terminou de verdade: área interna volta ao login com o retorno.
    await page.goto("/dashboard");
    await expect(page).toHaveURL(/\/login\?redirect=%2Fdashboard$/);
    expect(erros).toEqual([]);
  });
}

test("Gestor: item 0 — em 360 px, Sair pelo menu também termina em /login", async ({ page }) => {
  test.setTimeout(60_000);
  const erros = vigiarErros(page);
  await entrar(page);
  await page.setViewportSize({ width: 360, height: 800 });
  await page.getByRole("button", { name: "Abrir menu" }).click();
  await page.getByRole("dialog", { name: "Menu de navegação" }).getByRole("button", { name: "Sair", exact: true }).click();
  await expect(page).toHaveURL(/\/login$/);
  await expect(page.getByRole("button", { name: "Entrar", exact: true })).toBeVisible();
  await page.waitForLoadState("networkidle");
  const url = new URL(page.url());
  expect(url.pathname + url.search).toBe("/login");
  expect(erros).toEqual([]);
});

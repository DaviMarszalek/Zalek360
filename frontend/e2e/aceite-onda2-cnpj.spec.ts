import { expect, test, type Page, type Route } from "@playwright/test";
import { entrar } from "./apoio";

// Aceite do item 2 — tela da consulta de CNPJ (docs/11-plano-agentes.md §5), para Gestor e Administrador.
// A rota /api/clientes/cnpj/** é SEMPRE interceptada com page.route antes de abrir a tela: nenhum provedor real é chamado.
// CNPJ aleatório e válido por execução: a verificação de duplicidade usa o banco da revisão.

const perfis = [{ admin: false, nome: "Gestor" }, { admin: true, nome: "Administrador" }];
const AVISO = "Dados públicos da Receita/provedores podem estar desatualizados; confira antes de salvar.";
const aleatorio = (digitos: number) => String(Math.floor(Math.random() * 10 ** digitos)).padStart(digitos, "0");

function cnpjAleatorio() {
  let cnpj = String(Date.now()).slice(-6) + aleatorio(6);
  for (const pesos of [[5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2], [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2]]) {
    const resto = [...cnpj].reduce((t, d, i) => t + Number(d) * pesos[i], 0) % 11;
    cnpj += resto < 2 ? "0" : String(11 - resto);
  }
  return cnpj;
}

const encontrado = {
  encontrado: true, fonte: "BrasilAPI + CNPJá", razaoSocial: "EMPRESA EXEMPLO DE TESTE LTDA", nomeFantasia: "EXEMPLO TESTE",
  telefone: "1123851939", email: "contato@example.test",
  endereco: { cep: "01311902", logradouro: "AVENIDA PAULISTA", numero: "37", complemento: "ANDAR 4", bairro: "BELA VISTA", cidade: "SAO PAULO", uf: "SP" },
  inscricoesEstaduais: [{ numero: "111111111", uf: "RJ", ativa: true }, { numero: "222222222", uf: "SP", ativa: false }, { numero: "333333333", uf: "SP", ativa: true }],
  mensagem: null,
};
const naoEncontrado = {
  encontrado: false, fonte: null, razaoSocial: null, nomeFantasia: null, telefone: null, email: null, endereco: null, inscricoesEstaduais: [],
  mensagem: "CNPJ não encontrado nas bases públicas. Preencha os dados manualmente.",
};

/** Intercepta a consulta (nunca chega ao backend nem aos provedores) e conta as chamadas. */
async function simularConsulta(page: Page, corpo: unknown) {
  const chamadas: string[] = [];
  await page.route("**/api/clientes/cnpj/**", async (rota: Route) => {
    chamadas.push(rota.request().url());
    await rota.fulfill({ status: 200, contentType: "application/json", body: JSON.stringify(corpo) });
  });
  return chamadas;
}

async function semRolagemHorizontal(page: Page) {
  await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), { message: "rolagem horizontal" }).toBe(true);
}

async function abrirNovoCliente(page: Page, admin: boolean) {
  await entrar(page, admin);
  await page.goto("/clientes/novo");
  await expect(page.getByRole("tab", { name: /Identificação/ })).toHaveAttribute("aria-selected", "true");
}

for (const perfil of perfis) {
  test(`${perfil.nome}: item 2 — várias IEs, pré-seleção pela UF e aplicação só dos campos vazios`, async ({ page }) => {
    const erros: string[] = []; page.on("pageerror", (e) => erros.push(e.message));
    const chamadas = await simularConsulta(page, encontrado);
    await abrirNovoCliente(page, perfil.admin);
    const cnpj = cnpjAleatorio();

    await page.getByRole("textbox", { name: /^CNPJ/ }).fill(cnpj);
    await page.getByRole("button", { name: "Buscar dados do CNPJ" }).click();
    const painel = page.getByRole("region", { name: "Dados encontrados" });
    await expect(painel).toBeVisible();
    await expect(painel.getByRole("heading", { name: "Dados encontrados" })).toBeFocused();
    await expect(painel.getByText(AVISO, { exact: true })).toBeVisible();
    await expect(painel.getByText("Fonte: BrasilAPI + CNPJá")).toBeVisible();
    expect(chamadas).toHaveLength(1);
    expect(chamadas[0]).toContain(`/api/clientes/cnpj/${cnpj}`);

    // Ativas primeiro; pré-selecionada a ativa da UF do endereço (SP).
    const ies = painel.getByRole("radio");
    await expect(ies).toHaveCount(4);
    await expect(ies.nth(1)).toBeChecked();
    await expect(painel.locator("label").filter({ has: ies.nth(1) })).toContainText("333333333");

    await page.setViewportSize({ width: 360, height: 900 });
    await semRolagemHorizontal(page);
    await page.setViewportSize({ width: 1280, height: 900 });

    await painel.getByRole("button", { name: "Aplicar" }).click();
    await expect(painel).toBeHidden();
    await expect(page.getByTestId("status-consulta-cnpj")).toContainText("Endereço (7)");
    await expect(page.getByRole("tab", { name: /Identificação/ })).toHaveAttribute("aria-selected", "true");
    await expect(page.getByRole("textbox", { name: /^Razão social/ })).toHaveValue("EMPRESA EXEMPLO DE TESTE LTDA");
    await expect(page.getByRole("textbox", { name: "Inscrição estadual" })).toHaveValue("333333333");
    await page.getByRole("tab", { name: /Endereço/ }).click();
    await expect(page.getByRole("textbox", { name: "CEP" })).toHaveValue("01311-902");
    await expect(page.getByRole("combobox", { name: /^UF/ })).toHaveValue("SP");
    await page.getByRole("tab", { name: /Contato/ }).click();
    await expect(page.getByRole("textbox", { name: "Telefone" })).toHaveValue("(11) 2385-1939");
    expect(chamadas).toHaveLength(1);
    expect(erros).toEqual([]);
  });

  test(`${perfil.nome}: item 2 — campo preenchido não é sobrescrito sem confirmação`, async ({ page }) => {
    await simularConsulta(page, encontrado);
    await abrirNovoCliente(page, perfil.admin);

    await page.getByRole("textbox", { name: /^Razão social/ }).fill("Razão digitada pelo usuário");
    await page.getByRole("textbox", { name: /^CNPJ/ }).fill(cnpjAleatorio());
    await page.getByRole("textbox", { name: /^CNPJ/ }).blur(); // busca automática ao sair do campo
    const painel = page.getByRole("region", { name: "Dados encontrados" });
    await expect(painel).toBeVisible();
    await expect(painel.getByText("Razão digitada pelo usuário")).toBeVisible();
    const substituir = painel.getByRole("checkbox", { name: "Substituir razão social" });
    await expect(substituir).not.toBeChecked();

    await page.setViewportSize({ width: 360, height: 900 });
    await semRolagemHorizontal(page);
    await page.setViewportSize({ width: 1280, height: 900 });

    await painel.getByRole("button", { name: "Aplicar" }).click();
    await expect(page.getByRole("textbox", { name: /^Razão social/ })).toHaveValue("Razão digitada pelo usuário");
    await expect(page.getByRole("textbox", { name: "Nome fantasia" })).toHaveValue("EXEMPLO TESTE");

    // Com confirmação explícita, substitui.
    await page.getByRole("button", { name: "Buscar dados do CNPJ" }).click();
    await expect(painel).toBeVisible();
    await painel.getByRole("checkbox", { name: "Substituir razão social" }).check();
    await painel.getByRole("button", { name: "Aplicar" }).click();
    await expect(page.getByRole("textbox", { name: /^Razão social/ })).toHaveValue("EMPRESA EXEMPLO DE TESTE LTDA");
  });

  test(`${perfil.nome}: item 2 — não encontrado mostra a mensagem e segue com cadastro manual`, async ({ page }) => {
    const chamadas = await simularConsulta(page, naoEncontrado);
    await abrirNovoCliente(page, perfil.admin);

    await page.getByRole("textbox", { name: /^CNPJ/ }).fill(cnpjAleatorio());
    await page.getByRole("textbox", { name: /^CNPJ/ }).blur();
    await expect(page.getByTestId("status-consulta-cnpj")).toHaveText(naoEncontrado.mensagem);
    await expect(page.getByRole("region", { name: "Dados encontrados" })).toHaveCount(0);
    await expect(page.getByRole("textbox", { name: /^Razão social/ })).toBeEditable();
    expect(chamadas).toHaveLength(1);

    // CNPJ com DV inválido nunca é consultado.
    await page.getByRole("textbox", { name: /^CNPJ/ }).fill("11.111.111/1111-12");
    await page.getByRole("textbox", { name: /^CNPJ/ }).blur();
    await expect(page.getByRole("button", { name: "Buscar dados do CNPJ" })).toBeDisabled();
    expect(chamadas).toHaveLength(1);

    await page.setViewportSize({ width: 360, height: 900 });
    await semRolagemHorizontal(page);
  });
}

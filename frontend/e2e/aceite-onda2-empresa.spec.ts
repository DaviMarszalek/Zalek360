import { expect, test, type APIRequestContext, type Page } from "@playwright/test";
import { criarOrcamento, entrar, png } from "./apoio";

/**
 * Aceite do item 4 (onda 2): Dados da empresa em Configurações e no detalhe do orçamento.
 * O banco da revisão é compartilhado e persiste: o teste lê os dados antes e os grava de volta no fim (mesmo se
 * falhar no meio), para não deixar o nome da empresa trocado para os demais testes.
 */
type DadosEmpresa = Record<string, unknown> & { versao: number; logoAnexoId: string | null; logo: { nome: string; contentType: string } | null };
const CAMPOS = ["nomeFantasia", "razaoSocial", "cnpj", "inscricaoEstadual", "cep", "logradouro", "numero", "complemento", "bairro", "cidade", "uf", "telefone", "whatsApp", "email", "site"] as const;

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

/** Bytes do logo atual (para restaurar); só quando o download responde com sucesso. */
async function baixarLogo(request: APIRequestContext, d: DadosEmpresa): Promise<Buffer | null> {
  if (!d.logoAnexoId) return null;
  const r = await request.get(`/api/anexos/${d.logoAnexoId}/download`);
  return r.ok() ? Buffer.from(await r.body()) : null;
}

async function lerEmpresa(request: APIRequestContext): Promise<DadosEmpresa> {
  const r = await request.get("/api/configuracoes/empresa"); expect(r.status(), await r.text()).toBe(200); return r.json();
}

/**
 * Restaura os campos e o logo anteriores. O logo antigo pode ter sido liberado ao trocar: os bytes são baixados antes
 * e reenviados como um anexo novo (mesmo conteúdo) quando necessário.
 */
async function restaurar(request: APIRequestContext, original: DadosEmpresa, logoOriginal: Buffer | null) {
  const atual = await lerEmpresa(request);
  let logoAnexoId: string | null = original.logoAnexoId;
  if (original.logoAnexoId && atual.logoAnexoId !== original.logoAnexoId && logoOriginal && original.logo) {
    const envio = await request.post("/api/anexos", { multipart: { arquivo: { name: original.logo.nome, mimeType: original.logo.contentType, buffer: logoOriginal } } });
    expect(envio.status(), await envio.text()).toBe(201);
    logoAnexoId = (await envio.json()).id;
  }
  const dados = Object.fromEntries(CAMPOS.map(c => [c, original[c] ?? null]));
  const r = await request.put("/api/configuracoes/empresa", { data: { ...dados, logoAnexoId, versao: atual.versao } });
  expect(r.status(), `restauração dos dados da empresa: ${await r.text()}`).toBe(200);
}

test("Administrador preenche e salva os dados da empresa com logo; orçamento mostra os dados e o PDF baixa", async ({ page }) => {
  test.setTimeout(120_000);
  const erros = errosDaPagina(page);
  await entrar(page, true);
  const original = await lerEmpresa(page.request);
  const logoOriginal = await baixarLogo(page.request, original);
  const sufixo = Date.now().toString(36).toUpperCase();
  const nome = `Zalek Aceite ${sufixo}`;
  try {
    await page.goto("/configuracoes");
    await page.getByRole("tab", { name: "Dados da empresa" }).click();
    await expect(page).toHaveURL(/\/configuracoes\?aba=empresa$/);
    const form = page.getByRole("form", { name: "Dados da empresa" });
    await expect(form).toBeVisible();

    // Erro por campo vindo da API (CNPJ com dígito verificador inválido).
    await form.getByLabel("CNPJ", { exact: true }).fill("11.111.111/1111-11");
    const invalido = page.waitForResponse(r => r.url().endsWith("/api/configuracoes/empresa") && r.request().method() === "PUT");
    await form.getByRole("button", { name: "Salvar dados da empresa" }).click();
    expect((await invalido).status()).toBe(400);
    await expect(form.getByText("CNPJ inválido. Confira os dígitos.")).toBeVisible();
    await expect(form.getByLabel("CNPJ", { exact: true })).toHaveAttribute("aria-invalid", "true");

    // Preenche com máscaras, envia o logo e salva.
    await form.getByLabel("Nome fantasia").fill(nome);
    await form.getByLabel("Razão social").fill(`${nome} Ltda.`);
    await form.getByLabel("CNPJ", { exact: true }).fill("38221907000153");
    await expect(form.getByLabel("CNPJ", { exact: true })).toHaveValue("38.221.907/0001-53");
    await form.getByLabel("Telefone").fill("4733334444");
    await expect(form.getByLabel("Telefone")).toHaveValue("(47) 3333-4444");
    await form.getByLabel("E-mail").fill(`contato.${sufixo.toLowerCase()}@example.test`);
    await form.getByLabel("CEP").fill("89201000");
    await expect(form.getByLabel("CEP")).toHaveValue("89201-000");
    await form.getByLabel("Logradouro").fill("Rua do Aceite");
    await form.getByLabel("Número").fill("10");
    await form.getByLabel("Cidade").fill("Joinville");
    await form.getByLabel("UF").selectOption("SC");
    const enviando = page.waitForResponse(r => r.url().endsWith("/api/anexos") && r.request().method() === "POST");
    await page.locator("#empresa-logo").setInputFiles({ name: "logo-aceite.png", mimeType: "image/png", buffer: png });
    expect((await enviando).status()).toBe(201);
    await expect(form.getByRole("img", { name: "Prévia do logo da empresa" })).toBeVisible();
    await semRolagemHorizontal(page);

    const salvando = page.waitForResponse(r => r.url().endsWith("/api/configuracoes/empresa") && r.request().method() === "PUT");
    await form.getByRole("button", { name: "Salvar dados da empresa" }).click();
    const resposta = await salvando; expect(resposta.status(), await resposta.text()).toBe(200);
    const salvo = await resposta.json();
    expect(salvo).toMatchObject({ nomeFantasia: nome, cnpj: "38221907000153", telefone: "4733334444", cep: "89201000", uf: "SC", configurado: true });
    expect(salvo.logoAnexoId).toBeTruthy();
    await expect(form.getByText(/Última atualização em/)).toBeVisible();
    await expect(form.getByLabel("Nome fantasia")).toHaveValue(nome);

    // Orçamento: cabeçalho discreto com os dados públicos; configurado → sem aviso para o Administrador.
    const o = await criarOrcamento(page);
    await page.goto(`/orcamentos/${o.id}`);
    const empresa = page.getByRole("region", { name: "Dados da empresa" });
    await expect(empresa).toContainText(nome);
    await expect(empresa).toContainText("CNPJ 38.221.907/0001-53");
    await expect(empresa).toContainText("(47) 3333-4444");
    await expect(page.getByText("Configure os dados da empresa")).toHaveCount(0);
    await semRolagemHorizontal(page);

    // O PDF continua baixando com os dados novos (inclusive o logo).
    const baixando = page.waitForEvent("download");
    await page.getByRole("button", { name: "Exportar PDF", exact: true }).click();
    const download = await baixando;
    expect(download.suggestedFilename()).toMatch(/\.pdf$/);
    expect(erros).toEqual([]);
  } finally {
    await restaurar(page.request, original, logoOriginal);
  }
});

test("Administrador sem dados salvos vê o aviso no orçamento com link para Configurações", async ({ page }) => {
  test.setTimeout(90_000);
  await entrar(page, true);
  const original = await lerEmpresa(page.request);
  const logoOriginal = await baixarLogo(page.request, original);
  try {
    // "Não configurado" = sem nome fantasia e sem razão social gravados no banco.
    const limpo = await page.request.put("/api/configuracoes/empresa", { data: { ...Object.fromEntries(CAMPOS.map(c => [c, original[c] ?? null])), nomeFantasia: null, razaoSocial: null, logoAnexoId: original.logoAnexoId, versao: original.versao } });
    expect(limpo.status(), await limpo.text()).toBe(200);
    expect((await limpo.json()).configurado).toBe(false);
    const o = await criarOrcamento(page);
    await page.goto(`/orcamentos/${o.id}`);
    await expect(page.getByText("Configure os dados da empresa")).toBeVisible();
    await page.getByRole("link", { name: /Dados da empresa/ }).click();
    await expect(page).toHaveURL(/\/configuracoes\?aba=empresa$/);
    await expect(page.getByRole("tab", { name: "Dados da empresa" })).toHaveAttribute("aria-selected", "true");
  } finally {
    await restaurar(page.request, original, logoOriginal);
  }
});

test("Gestor: Configurações com acesso restrito, sem aviso no orçamento e 403 na API", async ({ page }) => {
  test.setTimeout(90_000);
  await entrar(page);
  expect((await page.request.get("/api/configuracoes/empresa")).status()).toBe(403);
  expect((await page.request.put("/api/configuracoes/empresa", { data: { versao: 0 } })).status()).toBe(403);
  const publico = await page.request.get("/api/empresa"); expect(publico.status()).toBe(200);
  await page.goto("/configuracoes?aba=empresa");
  await expect(page.getByText("Somente o Administrador pode acessar as configurações.")).toBeVisible();
  await expect(page.getByRole("form", { name: "Dados da empresa" })).toHaveCount(0);
  const o = await criarOrcamento(page);
  await page.goto(`/orcamentos/${o.id}`);
  await expect(page.getByRole("heading", { level: 1 })).toContainText("Orçamento");
  await expect(page.getByText("Configure os dados da empresa")).toHaveCount(0);
  if ((await publico.json()).nomeFantasia) await expect(page.getByRole("region", { name: "Dados da empresa" })).toBeVisible();
  await semRolagemHorizontal(page);
});

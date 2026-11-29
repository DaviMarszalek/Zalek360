import { expect, test, type Page } from "@playwright/test";
import { entrar } from "./apoio";

// Aceite do item 1 — telas de endereços e contatos do cliente e uso no orçamento (docs/11-plano-agentes.md §5), para
// Gestor e Administrador. Dados únicos por execução (CPF e cidades com sufixo). Cliente PF: a consulta pública de CNPJ
// não entra no fluxo; mesmo assim a rota é interceptada para nunca chegar aos provedores.

const perfis = [{ admin: false, nome: "Gestor" }, { admin: true, nome: "Administrador" }];
const sufixo = () => `${Date.now().toString(36)}${Math.floor(Math.random() * 1e4).toString(36)}`;

function cpfAleatorio() {
  let cpf = String(Date.now()).slice(-5) + String(Math.floor(Math.random() * 1e4)).padStart(4, "0");
  for (let peso = 10; peso <= 11; peso++) {
    const resto = [...cpf].reduce((t, d, i) => t + Number(d) * (peso - i), 0) * 10 % 11;
    cpf += resto === 10 ? "0" : String(resto);
  }
  return cpf;
}

async function semRolagemHorizontal(page: Page) {
  for (const width of [360, 1280]) {
    await page.setViewportSize({ width, height: 900 });
    await page.evaluate(() => window.scrollTo(0, 0));
    await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), { message: `rolagem horizontal em ${width} px` }).toBe(true);
  }
}

const grupo = (page: Page, nome: string) => page.getByRole("group", { name: new RegExp(`^${nome}`) });

interface ClienteApi {
  id: string;
  contatos: { id: string; nome: string | null; email: string | null; whatsApp: string | null; principal: boolean }[];
  enderecos: { id: string; apelido: string | null; cidade: string | null; principal: boolean }[];
}
const obterCliente = async (page: Page, id: string): Promise<ClienteApi> => (await page.request.get(`/api/clientes/${id}`)).json();

for (const perfil of perfis) {
  test(`${perfil.nome}: item 1 — 2 contatos e 2 endereços, principal, edição, busca e orçamento com entrega/contato`, async ({ page }) => {
    test.setTimeout(150_000);
    const erros: string[] = []; page.on("pageerror", (e) => erros.push(e.message));
    await page.route("**/api/clientes/cnpj/**", (rota) => rota.fulfill({ status: 200, contentType: "application/json",
      body: JSON.stringify({ encontrado: false, fonte: null, razaoSocial: null, nomeFantasia: null, telefone: null, email: null, endereco: null, inscricoesEstaduais: [], mensagem: "Simulado." }) }));
    await entrar(page, perfil.admin);
    const id = sufixo();
    const nome = `Cliente Endereços ${perfil.nome} ${id}`;
    const cidadeSecundaria = `Cidadesec${id}`;
    const cidadeFilial = `Filial${id}`;

    // Cadastro: 2 contatos (o 2º vira principal) e 2 endereços.
    await page.goto("/clientes/novo");
    await page.getByRole("radio", { name: "Pessoa física" }).click();
    await page.getByLabel("CPF", { exact: false }).fill(cpfAleatorio());
    await page.getByLabel("Nome completo").fill(nome);
    await page.getByRole("tab", { name: "Contato", exact: true }).click();
    await grupo(page, "Contato 1").getByRole("textbox", { name: "Nome do contato" }).fill(`Contato Um ${id}`);
    await grupo(page, "Contato 1").getByRole("textbox", { name: "E-mail" }).fill(`um.${id}@example.test`);
    await page.getByRole("button", { name: "Adicionar contato" }).click();
    await expect(grupo(page, "Contato 2").getByRole("textbox", { name: "Nome do contato" })).toBeFocused();
    await grupo(page, "Contato 2").getByRole("textbox", { name: "Nome do contato" }).fill(`Contato Dois ${id}`);
    await grupo(page, "Contato 2").getByRole("textbox", { name: "WhatsApp" }).fill("47988887777");
    await grupo(page, "Contato 2").getByRole("radio", { name: "Principal" }).check();
    await expect(grupo(page, "Contato 1").getByRole("radio", { name: "Principal" })).not.toBeChecked();

    await page.getByRole("tab", { name: "Endereço", exact: true }).click();
    await grupo(page, "Endereço 1").getByRole("textbox", { name: "Logradouro" }).fill("Rua Principal");
    await grupo(page, "Endereço 1").getByRole("textbox", { name: "Cidade" }).fill(`Cidadeprincipal${id}`);
    await grupo(page, "Endereço 1").getByRole("combobox", { name: /^UF/ }).selectOption("SC");
    await page.getByRole("button", { name: "Adicionar endereço" }).click();
    await grupo(page, "Endereço 2").getByRole("textbox", { name: "Apelido (opcional)" }).fill(`Depósito ${id}`);
    await grupo(page, "Endereço 2").getByRole("textbox", { name: "Logradouro" }).fill("Rua Secundária");
    await grupo(page, "Endereço 2").getByRole("textbox", { name: "Cidade" }).fill(cidadeSecundaria);
    await grupo(page, "Endereço 2").getByRole("combobox", { name: /^UF/ }).selectOption("PR");
    await semRolagemHorizontal(page);

    const salvo = page.waitForResponse((r) => r.url().endsWith("/api/clientes") && r.request().method() === "POST");
    await page.getByRole("button", { name: "Salvar cliente", exact: true }).click();
    const resposta = await salvo;
    expect(resposta.status(), await resposta.text()).toBe(201);
    const { id: clienteId } = await resposta.json();
    await expect(page).toHaveURL(new RegExp(`/clientes/${clienteId}$`));
    let c = await obterCliente(page, clienteId);
    expect(c.contatos.map((x) => [x.nome, x.principal])).toEqual([[`Contato Um ${id}`, false], [`Contato Dois ${id}`, true]]);
    expect(c.enderecos.map((x) => [x.cidade, x.principal])).toEqual([[`Cidadeprincipal${id}`, true], [cidadeSecundaria, false]]);

    // Detalhe: todos os contatos e endereços, com o principal destacado.
    await expect(page.getByRole("list", { name: "Contatos do cliente" }).getByRole("listitem")).toHaveCount(2);
    await expect(page.getByRole("list", { name: "Endereços do cliente" }).getByRole("listitem")).toHaveCount(2);
    await expect(page.getByRole("list", { name: "Contatos do cliente" }).getByRole("listitem").first()).toContainText(`Contato Dois ${id}`);
    await expect(page.getByRole("list", { name: "Contatos do cliente" }).getByRole("listitem").first()).toContainText("Principal");
    await semRolagemHorizontal(page);

    // Edição: remove o endereço principal (o Depósito é promovido), adiciona uma filial e altera um contato.
    await page.goto(`/clientes/${clienteId}/editar`);
    await page.getByRole("tab", { name: "Endereço", exact: true }).click();
    await page.getByRole("button", { name: "Remover endereço 1" }).click();
    await expect(page.getByRole("group", { name: /^Endereço \d/ })).toHaveCount(1);
    await expect(grupo(page, "Endereço 1").getByRole("textbox", { name: "Cidade" })).toHaveValue(cidadeSecundaria);
    await expect(grupo(page, "Endereço 1").getByRole("radio", { name: "Principal" })).toBeChecked();
    await page.getByRole("button", { name: "Adicionar endereço" }).click();
    await grupo(page, "Endereço 2").getByRole("textbox", { name: "Apelido (opcional)" }).fill(`Filial ${id}`);
    await grupo(page, "Endereço 2").getByRole("textbox", { name: "Logradouro" }).fill("Avenida da Filial");
    await grupo(page, "Endereço 2").getByRole("textbox", { name: "Cidade" }).fill(cidadeFilial);
    await page.getByRole("tab", { name: "Contato", exact: true }).click();
    await grupo(page, "Contato 1").getByRole("textbox", { name: "E-mail" }).fill(`um.editado.${id}@example.test`);
    const atualizado = page.waitForResponse((r) => r.url().endsWith(`/api/clientes/${clienteId}`) && r.request().method() === "PUT");
    await page.getByRole("button", { name: "Salvar alterações", exact: true }).click();
    expect((await atualizado).status()).toBe(200);
    await expect(page).toHaveURL(new RegExp(`/clientes/${clienteId}$`));
    c = await obterCliente(page, clienteId);
    expect(c.enderecos.map((x) => [x.apelido, x.principal])).toEqual([[`Depósito ${id}`, true], [`Filial ${id}`, false]]);
    expect(c.contatos.find((x) => x.nome === `Contato Um ${id}`)?.email).toBe(`um.editado.${id}@example.test`);
    expect(c.contatos.filter((x) => x.principal)).toHaveLength(1);

    // Busca pela cidade de um endereço não principal.
    await page.goto("/clientes");
    await page.getByRole("textbox", { name: "Pesquisar clientes" }).fill(cidadeFilial);
    await expect(page.getByText(nome).first()).toBeVisible();

    // Orçamento: na criação os selects aparecem com o principal; na edição escolhe entrega e contato não principais.
    await page.goto(`/orcamentos/novo?clienteId=${clienteId}`);
    await expect(page.getByLabel("Endereço de entrega")).toHaveValue("");
    await expect(page.getByLabel("Endereço de entrega").locator("option")).toHaveCount(2);
    await expect(page.getByLabel("Contato", { exact: true })).toHaveValue("");
    await semRolagemHorizontal(page);

    const produtos = await (await page.request.get("/api/produtos")).json();
    const opcoes = await (await page.request.get("/api/produtos/opcoes")).json();
    const criado = await page.request.post("/api/orcamentos", { data: { clienteId, validade: new Date(Date.now() + 15 * 86400000).toISOString().slice(0, 10),
      prazoEstimadoDiasUteis: 5, desconto: 0, itens: [{ produtoId: produtos[0].id, quantidade: 1, valorUnitario: 40, valorPersonalizacaoUnitario: 0,
        tipoPersonalizacao: opcoes.tiposPersonalizacao[0], corPeca: "Preta", anexoIds: [] }] } });
    expect(criado.status(), await criado.text()).toBe(201);
    const orcamento = await criado.json();
    const filial = c.enderecos.find((x) => !x.principal)!;
    const contatoUm = c.contatos.find((x) => !x.principal)!;

    await page.goto(`/orcamentos/${orcamento.id}/editar`);
    await page.getByLabel("Endereço de entrega").selectOption(filial.id);
    await page.getByLabel("Contato", { exact: true }).selectOption(contatoUm.id);
    const salvoOrcamento = page.waitForResponse((r) => r.url().endsWith(`/api/orcamentos/${orcamento.id}`) && r.request().method() === "PUT");
    await page.getByRole("button", { name: "Salvar alterações", exact: true }).click();
    expect((await salvoOrcamento).status()).toBe(200);
    await expect(page).toHaveURL(new RegExp(`/orcamentos/${orcamento.id}$`));
    const detalhe = await (await page.request.get(`/api/orcamentos/${orcamento.id}`)).json();
    expect(detalhe.enderecoEntregaId).toBe(filial.id);
    expect(detalhe.contatoClienteId).toBe(contatoUm.id);
    await expect(page.getByText("Endereço de entrega", { exact: true }).first()).toBeVisible();
    await expect(page.getByText(`Filial ${id}`).first()).toBeVisible();
    await expect(page.getByText(`Contato Um ${id}`).first()).toBeVisible();
    await semRolagemHorizontal(page);
    expect(erros).toEqual([]);
  });
}

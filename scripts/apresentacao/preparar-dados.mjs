// Prepara os dados da apresentação no ambiente zalek360-apresentacao, pela API (logado como Administrador).
// Idempotente: pode rodar várias vezes; só cria o que ainda não existe.
//   node scripts/apresentacao/preparar-dados.mjs
// Variáveis opcionais: ZALEK_API (padrão http://127.0.0.1:5300) e ZALEK_SENHA_DEMO (padrão: senha de demonstração).

const API = process.env.ZALEK_API ?? "http://127.0.0.1:5300";
const SENHA = process.env.ZALEK_SENHA_DEMO ?? "Zalek@2026";
const ADMIN = "admin@zalekpersonalizados.com.br";

const MATERIAIS = [
  { nome: "Camiseta preta GG", quantidadeDisponivel: 10, estoqueMinimo: 5 },
  { nome: "Estampa Homem-Aranha", quantidadeDisponivel: 4, estoqueMinimo: 3 },
  { nome: "Caneca branca 325 ml", quantidadeDisponivel: 20, estoqueMinimo: 5 },
];
const PRODUTO_ARANHA = "Camiseta preta GG Homem-Aranha";
const PRODUTO_CANECA = "Caneca personalizada"; // já existe no seed (PRD-0004); recebe preço e composição
const CLIENTE_PLANO_B_ORCAMENTO = "Transportes Rota Litoral";
const CLIENTE_PLANO_B_PEDIDO = "Clínica Bem Viver";

let token = "";
const log = (msg) => console.log(`  ${msg}`);

async function chamar(metodo, caminho, corpo) {
  const r = await fetch(API + caminho, {
    method: metodo,
    headers: { "Content-Type": "application/json", ...(token ? { Authorization: `Bearer ${token}` } : {}) },
    body: corpo === undefined ? undefined : JSON.stringify(corpo),
  });
  const texto = await r.text();
  if (!r.ok) throw new Error(`${metodo} ${caminho} -> HTTP ${r.status}: ${texto.slice(0, 400)}`);
  return texto ? JSON.parse(texto) : null;
}

async function entrar() {
  const limite = Date.now() + 120_000;
  let ultimo = "";
  while (Date.now() < limite) {
    try {
      const r = await chamar("POST", "/api/auth/login", { email: ADMIN, senha: SENHA, manterConectado: false });
      token = r.accessToken;
      return;
    } catch (e) {
      ultimo = e.message;
      await new Promise((ok) => setTimeout(ok, 2000));
    }
  }
  throw new Error(`Não foi possível entrar como Administrador: ${ultimo}`);
}

const hoje = () => new Date().toISOString().slice(0, 10);
const daquiA = (dias) => new Date(Date.now() + dias * 86_400_000).toISOString().slice(0, 10);

async function cliente(trecho) {
  const r = await chamar("GET", `/api/clientes?busca=${encodeURIComponent(trecho)}&tamanhoPagina=50`);
  const c = (r.itens ?? r).find((x) => JSON.stringify(x).includes(trecho));
  if (!c) throw new Error(`Cliente do seed não encontrado: ${trecho}`);
  return c;
}

async function aprovarAteAguardando(orcamento) {
  const ag = await chamar("POST", `/api/orcamentos/${orcamento.id}/aguardando-retorno`, { meioApresentacao: "WhatsApp", versao: orcamento.versao });
  return ag;
}

async function principal() {
  console.log(`Preparando dados da apresentação em ${API} ...`);
  await entrar();
  log("login do Administrador ok");

  // 0) Nome da empresa no PDF e na mensagem da proposta (sem isso aparece "Sua Empresa").
  const empresa = await chamar("GET", "/api/configuracoes/empresa");
  const generico = (v) => !v || /^Sua Empresa/i.test(v);
  if (generico(empresa.nomeFantasia) || generico(empresa.razaoSocial)) {
    await chamar("PUT", "/api/configuracoes/empresa", { ...empresa, nomeFantasia: "Zalek Personalizados", razaoSocial: "Zalek Personalizados", logoAnexoId: null, versao: empresa.versao });
    log("dados da empresa: Zalek Personalizados (nome fantasia e razão social)");
  }

  const preta = await chamar("POST", "/api/catalogo/opcoes", { tipo: "CorPeca", nome: "Preta" });
  const branca = await chamar("POST", "/api/catalogo/opcoes", { tipo: "CorPeca", nome: "Branca" });

  // 1) Matérias-primas (unidade "un", quantidades inteiras)
  let materias = await chamar("GET", "/api/estoque/materias-primas");
  const porNome = {};
  for (const m of MATERIAIS) {
    let existente = materias.find((x) => x.nome === m.nome);
    if (!existente) {
      existente = await chamar("POST", "/api/estoque/materias-primas", { ...m, unidade: "un" });
      log(`matéria-prima criada: ${m.nome} (saldo ${m.quantidadeDisponivel}, mínimo ${m.estoqueMinimo})`);
    } else log(`matéria-prima já existe: ${m.nome}`);
    porNome[m.nome] = existente;
  }

  // 2) Produtos com composição (ficha técnica) e preço de venda/custo
  let produtos = await chamar("GET", "/api/produtos");
  let aranha = produtos.find((p) => p.nome === PRODUTO_ARANHA);
  if (!aranha) {
    aranha = await chamar("POST", "/api/produtos", {
      nome: PRODUTO_ARANHA, categoria: "Camiseta",
      descricaoBase: "Camiseta preta tamanho GG com estampa do Homem-Aranha na frente",
      precoVenda: 59.9, custo: 28,
      materiais: [
        { materiaPrimaId: porNome["Camiseta preta GG"].id, quantidadePorUnidade: 1 },
        { materiaPrimaId: porNome["Estampa Homem-Aranha"].id, quantidadePorUnidade: 1 },
      ],
    });
    log(`produto criado: ${PRODUTO_ARANHA} = 1 camiseta + 1 estampa (R$ 59,90)`);
  } else log(`produto já existe: ${PRODUTO_ARANHA}`);

  const canecaResumo = produtos.find((p) => p.nome === PRODUTO_CANECA);
  if (!canecaResumo) throw new Error(`Produto do seed não encontrado: ${PRODUTO_CANECA}`);
  let caneca = await chamar("GET", `/api/produtos/${canecaResumo.id}`);
  if (!caneca.materiais?.length) {
    caneca = await chamar("PUT", `/api/produtos/${caneca.id}`, {
      nome: caneca.nome, categoria: caneca.categoria, descricaoBase: caneca.descricaoBase,
      precoVenda: 35, custo: 12, versao: caneca.versao, referencia: caneca.referencia,
      materiais: [{ materiaPrimaId: porNome["Caneca branca 325 ml"].id, quantidadePorUnidade: 1 }],
    });
    log(`produto atualizado: ${PRODUTO_CANECA} = 1 caneca branca (R$ 35,00)`);
  } else log(`produto já tem composição: ${PRODUTO_CANECA}`);

  const opcoes = await chamar("GET", "/api/produtos/opcoes");
  const tipos = opcoes.tiposPersonalizacao ?? [];
  const tipo = (trecho) => tipos.find((t) => t.toLowerCase().includes(trecho)) ?? tipos[0];

  // 3) Plano B: orçamento já "Aguardando Retorno" com o produto Homem-Aranha
  const rota = await cliente(CLIENTE_PLANO_B_ORCAMENTO);
  const orcRota = await chamar("GET", `/api/orcamentos?clienteId=${rota.id}&tamanhoPagina=50`);
  if ((orcRota.itens ?? orcRota).length === 0) {
    const o = await chamar("POST", "/api/orcamentos", {
      clienteId: rota.id, validade: daquiA(15), prazoEstimadoDiasUteis: 7, desconto: 0,
      observacoesComerciais: "Camisetas para a equipe de motoristas.",
      itens: [{
        produtoId: aranha.id, quantidade: 5, valorUnitario: 59.9, valorPersonalizacaoUnitario: 0,
        tipoPersonalizacao: tipo("dtf"), corPeca: preta.nome, medidas: "28 × 35 cm", localAplicacao: "Frente",
        referenciaArte: "Homem-Aranha clássico", anexoIds: [],
      }],
    });
    await aprovarAteAguardando(o);
    log(`plano B: orçamento #${String(o.numero).padStart(6, "0")} (${CLIENTE_PLANO_B_ORCAMENTO}) em Aguardando Retorno`);
  } else log(`plano B: ${CLIENTE_PLANO_B_ORCAMENTO} já tem orçamento`);

  // 4) Plano B: pedido já gerado com pendência de material (25 canecas, só 20 em estoque)
  const clinica = await cliente(CLIENTE_PLANO_B_PEDIDO);
  const pedClinica = await chamar("GET", `/api/pedidos?clienteId=${clinica.id}&tamanhoPagina=50`);
  const jaTem = (pedClinica.itens ?? pedClinica).some((p) => p.situacao === "Aberto");
  if (!jaTem) {
    const o = await chamar("POST", "/api/orcamentos", {
      clienteId: clinica.id, validade: daquiA(15), prazoEstimadoDiasUteis: 5, desconto: 0,
      observacoesComerciais: "Canecas para a confraternização de fim de ano da equipe.",
      itens: [{
        produtoId: caneca.id, quantidade: 25, valorUnitario: 35, valorPersonalizacaoUnitario: 0,
        tipoPersonalizacao: tipo("sublima"), corPeca: branca.nome, medidas: "20 × 9 cm", localAplicacao: "Contorno total",
        referenciaArte: "Logo da clínica", anexoIds: [],
      }],
    });
    const ag = await aprovarAteAguardando(o);
    const dec = await chamar("POST", `/api/orcamentos/${o.id}/decisao`, {
      resultado: "Aprovado", meioContato: "WhatsApp", dataHora: new Date().toISOString(), versao: ag.versao,
      observacao: "Aprovado pela Helena por WhatsApp.",
    });
    log(`plano B: pedido #${String(dec.pedidoGerado.numero).padStart(6, "0")} (${CLIENTE_PLANO_B_PEDIDO}) aberto com pendência de 5 canecas`);
  } else log(`plano B: ${CLIENTE_PLANO_B_PEDIDO} já tem pedido aberto`);

  // Aquecimento do gerador de PDF: o primeiro PDF depois de subir o container é bem mais lento.
  // Usa a prévia (GET exportar-pdf), que não registra nada no histórico do orçamento.
  const primeiroOrc = ((await chamar("GET", `/api/orcamentos?clienteId=${rota.id}&tamanhoPagina=50`)).itens ?? [])[0];
  if (primeiroOrc) {
    const inicio = Date.now();
    const r = await fetch(`${API}/api/orcamentos/${primeiroOrc.id}/exportar-pdf`, { headers: { Authorization: `Bearer ${token}`, Accept: "application/pdf" } });
    await r.arrayBuffer();
    log(`gerador de PDF aquecido (HTTP ${r.status}, ${((Date.now() - inicio) / 1000).toFixed(1)} s)`);
  }

  // Conferência final
  materias = await chamar("GET", "/api/estoque/materias-primas");
  for (const m of MATERIAIS) {
    const x = materias.find((y) => y.nome === m.nome);
    log(`estoque: ${x.nome}: físico ${x.quantidadeDisponivel}, reservado ${x.quantidadeReservada}, livre ${x.saldoDisponivel}, mínimo ${x.estoqueMinimo}`);
  }
  console.log(`Dados da apresentação prontos (${hoje()}).`);
}

principal().catch((e) => { console.error(`ERRO ao preparar dados: ${e.message}`); process.exit(1); });

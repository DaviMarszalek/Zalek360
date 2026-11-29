# Plano dos agentes — pacote de melhorias de cadastro, pedidos e estoque

**Início:** 28/11/2026. **Autorização:** o usuário autorizou executar o plano inteiro (Partes A–F do pedido) sem esperar, incluindo merges no `main`, respeitando os limites absolutos e os portões de qualidade.
**Como retomar:** ler `AGENTS.md`, este arquivo (seções 1 e 9) e conferir `git log`/PRs no GitHub antes de agir.

> Nome do arquivo: o pedido chamou este documento de `docs/11-plano-agentes.md`. Já existe `docs/11-atualizar-ambiente-principal.md`; os dois convivem e `docs/10` §G aponta para este plano.

## 1. Estado atual (checkpoint)

| Onda | Situação | Branch / PR |
|---|---|---|
| Pré-etapa (Parte C) | **Já concluída antes deste plano**: PR #3 (Fase 1, R1 definitiva) e PR #4 (AGENTS.md + docs/10) mesclados em 24/11/2026. Nada a refazer. | — |
| Onda 0 — plano, contratos, linha de base | concluída | `integracao/melhorias-cadastro-pedidos` (inclui `item/00-base-e2e-estavel`) |
| Onda 1 | **mesclada no main** (itens 00, 02 backend, 03, 05, 06, 10 + QA) | [PR #16](https://github.com/DaviMarszalek/Zalek360/pull/16), merge `5a52995` |
| Onda 2 | **mesclada no main** (modelo M2–M6; telas dos itens 1, 2, 4, 7, 8 e 9; QA) | [PR #17](https://github.com/DaviMarszalek/Zalek360/pull/17), merge `fbf8773` |
| Onda 3 | **mesclada no main** (acabamento, QA final e documentação) | [PR #18](https://github.com/DaviMarszalek/Zalek360/pull/18), merge `1779eac` |

## 2. Reconciliação do pedido com o repositório

O pedido foi escrito antes das Fases 2–7. O que cada item encontra hoje:

| Item | Situação no código | Consequência |
|---|---|---|
| 1 Endereços/contatos | Novo. `Cliente` tem 1 endereço e 1 contato em colunas próprias. | Tabelas novas; colunas atuais viram espelho do principal. |
| 2 Consulta CNPJ | Novo. Só existe `GET /api/clientes/verificar-documento`. | Serviço novo no backend. |
| 3 Alertas pedidos | Parcial. `PendenciaFichaTecnicaPedido`, reservas parciais e falta por item já existem no detalhe; a lista não sinaliza. | Só consulta/DTO/tela. |
| 4 Dados da empresa | Parcial. PDF e proposta leem `EmpresaOptions` (`Empresa__*`). Configurações já existe (opções e modelos). | Tabela nova; `Empresa__*` vira fallback. |
| 5 IE do cliente | Novo na exibição: IE é gravada, mas não aparece no orçamento, PDF e pedido. | Sem banco. |
| 6 Pesquisa | Parcial. Clientes por `busca_normalizada`; orçamentos por número/cliente; pedidos por número/cliente. | Ampliar consultas e colunas normalizadas. |
| 7 NF emitida | Novo. Fluxo atual Aberto → Em produção → Pronto → Entregue (`Pedido.ProximaSituacao`). | Novo valor de enum (gravado como texto). |
| 8 Referência | Novo (docs/10 §F listava "código único" sem fase). | Colunas + sequências. |
| 9 Listas gerenciáveis | Parcial. `OpcaoCatalogo` com `TipoPersonalizacao`, `CondicaoPagamento`, `MotivoDecisao`, `CategoriaProduto`; Configurações (Admin) já gerencia. Cor da peça, cores da arte e local de aplicação são texto livre nos itens; matéria-prima não tem categoria. | Novos tipos de opção + colunas de referência. |
| 10 Estoque em abas | Parcial. `Estoque.tsx` em tela única com Repor estoque, compras, fichas e matérias-primas. Movimentos só por matéria-prima. | Tela em abas + consulta global de movimentos. |

## 3. Linha de base (antes de qualquer mudança, `main` em `b5504f7`)

- Backend: **162 aprovados, 0 falhas, 0 ignorados** (PostgreSQL real, ~2,5 min).
- Frontend: typecheck OK; Vitest **50/50** nas 3 execuções; build OK (`npm ci` + tudo ~6 min).
- E2E Edge: **22/24** (~7,7 min). Falhas pré-existentes, que passam isoladas:
  - `acabamento.spec.ts:118` — corrida no "Sair": `qc.clear()` refaz `/auth/me`, o 401 aciona o redirecionamento de sessão expirada e a URL fica `/login?redirect=...`. Corrigido em `item/00-base-e2e-estavel` (ver seção 8).
  - `catalogo.spec.ts:59` — opção recém-criada não aparece na lista sob carga. Não se repetiu em nenhuma execução posterior (Ondas 0–3); a Onda 3 acrescentou nova tentativa às listas do catálogo.
- Backup do banco da revisão antes das migrations: `C:\dev\zalek360-agentes\backups\banco-zalek360-revisao-20261128-132714.dump` (22 tabelas com dados) e anexos (81 arquivos). Fora do repositório.

## 4. Regras para todos os agentes (vão em cada briefing)

1. Trabalhar **somente** no worktree `C:\dev\zalek360-agentes\<agente>` e nas branches `item/NN-*` indicadas.
2. **Nunca** executar `docker compose` (o `docker-compose.yml` declara `name: zalek360`: sem `-p`, atinge o projeto principal). Nunca `docker system/volume/network prune`. Só `docker run`/`docker rm`/`docker network create|rm`/`docker volume rm` com nomes exatos `zalek360-agente-<agente>-*`.
3. Portas proibidas: 3000, 5000, 5432, 3100, 5100, 55432, 5180. Cada agente usa a sua (tabela da seção 6).
4. Nunca ler, copiar ou exibir `.env`, `.env.revisao` ou seus `*.anterior/*.novo`. Bancos dos agentes usam credenciais descartáveis.
5. Migrations, `ZalekDbContextModelSnapshot`, `Mapeamentos`/`*Map.cs`, `ZalekDbContext`, entidades, enums e seed: **somente o Agente Banco**. Os demais pedem mudanças de modelo ao orquestrador.
6. `frontend/types/api.ts` e `frontend/services/index.ts`: só **acrescentar** o que o contrato define. `AppShell`, `Program.cs`, `ConfiguracaoServicos.cs`, `DependencyInjection.cs` e políticas: orquestrador (o agente pode propor a linha exata no relatório).
7. Commits pequenos em português, terminando com `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. Sem push: o orquestrador integra.
8. Antes de entregar: testes backend com o PostgreSQL próprio (0 falhas, 0 ignorados), `npm run typecheck` e `npm test` no worktree. E2E, build completo e Compose: só orquestrador/QA no `zalek360-revisao`.
9. Nada de chamadas reais a provedores externos em testes.

### Testes backend no worktree do agente

```powershell
docker network create zalek360-agente-<a>-net
docker run -d --name zalek360-agente-<a>-db --network zalek360-agente-<a>-net --network-alias db `
  -e POSTGRES_USER=agente -e POSTGRES_PASSWORD=agente-descartavel-123 -e POSTGRES_DB=postgres -p <porta>:5432 postgres:16-alpine
docker run --rm --network zalek360-agente-<a>-net -e POSTGRES_USER=agente -e POSTGRES_PASSWORD=agente-descartavel-123 `
  --mount "type=bind,source=C:\dev\zalek360-agentes\<a>\backend,target=/src" `
  --mount type=volume,source=zalek360-agente-<a>-nuget,target=/root/.nuget/packages -w /src `
  mcr.microsoft.com/dotnet/sdk:8.0 sh -c "sed 's/\r$//' scripts/testar-revisao.sh > /tmp/t.sh && sh /tmp/t.sh"
```

## 5. Contratos (definidos antes dos agentes)

Convenções: tabelas/colunas em `snake_case` (convenção existente), enums gravados como **texto** (máx. 30), novos valores de enum sempre **acrescentados** sem renumerar. Erros no envelope `{status, code, message, errors}`. Normalização de busca: `TextoBusca.Normalizar` (trim, `ToLowerInvariant`, mapa fixo `áàâãäåéèêëíìîïóòôõöúùûüçñý → aaaaaaeeeeiiiiooooouuuucny`). Em SQL, a expressão equivalente obrigatória é:

```sql
-- zalek_normalizar(x): traduz as maiúsculas acentuadas antes do lower (o banco pode ter ctype C)
translate(lower(translate(btrim(x), 'ÁÀÂÃÄÅÉÈÊËÍÌÎÏÓÒÔÕÖÚÙÛÜÇÑÝ', 'AAAAAAEEEEIIIIOOOOOUUUUCNY')),
          'áàâãäåéèêëíìîïóòôõöúùûüçñý', 'aaaaaaeeeeiiiiooooouuuucny')
```

Toda migration que gravar texto normalizado usa essa expressão e há teste de paridade C# × SQL.

### Item 1 — Endereços e contatos

- `TipoEnderecoCliente { Principal = 1, Entrega = 2, Cobranca = 3, Outro = 4 }`.
- Tabela `clientes_enderecos`: `id`, `cliente_id` (FK cascade), `tipo` (texto), `apelido` (60, null), `cep` (8), `logradouro` (150), `numero` (20), `complemento` (100), `bairro` (100), `cidade` (100), `uf` (2), `principal` (bool), `ordem` (int). Índice único parcial `(cliente_id) WHERE principal`.
- Tabela `clientes_contatos`: `id`, `cliente_id` (FK cascade), `nome` (100, null), `cargo` (60, null), `telefone` (15, null), `whatsapp` (15, null) — 15 para caber os telefones legados de `clientes` (correção I2 do QA da Onda 2), `email` (150, null), `principal`, `ordem`. Índice único parcial `(cliente_id) WHERE principal`.
- As colunas atuais de endereço/contato em `clientes` **continuam** e passam a ser **espelho do principal**, mantido pelo domínio. Quem já lê essas colunas continua funcionando.
- Migration: para cada cliente, cria 1 endereço principal (tipo `Principal`) se houver qualquer campo de endereço, e 1 contato principal com `contato_nome`, `contato_cargo`, `telefone`, `whatsapp`, `email`. Nada é apagado.
- Regras: exatamente um principal em cada lista quando a lista não estiver vazia; remover o principal promove o próximo por `ordem`; ao menos um meio de contato (telefone, WhatsApp ou e-mail) em algum contato; validações de tamanho/formato atuais aplicadas por item (erros com chave `enderecos[i].campo` / `contatos[i].campo`).
- API (`ClienteRequest`): acrescenta `Enderecos: EnderecoClienteRequest[]?` e `Contatos: ContatoClienteRequest[]?`. **Compatibilidade:** se as listas vierem `null`, os campos planos atuais montam o principal (testes e clientes antigos continuam válidos); se vierem, os campos planos são ignorados.
  - `EnderecoClienteRequest(Guid? Id, TipoEnderecoCliente? Tipo, string? Apelido, string? Cep, string? Logradouro, string? Numero, string? Complemento, string? Bairro, string? Cidade, string? Uf, bool Principal)`
  - `ContatoClienteRequest(Guid? Id, string? Nome, string? Cargo, string? Telefone, string? WhatsApp, string? Email, bool Principal)`
- `ClienteDetalheDto` acrescenta `Enderecos: EnderecoClienteDto[]` e `Contatos: ContatoClienteDto[]` (com `Id`, campos, `Principal`, `Ordem`); campos planos atuais = principal.
- Orçamento: `orcamentos.endereco_entrega_id` e `orcamentos.contato_cliente_id` (FK nulas, `ON DELETE SET NULL`). `null` = principal. `OrcamentoRequest` acrescenta `EnderecoEntregaId?` e `ContatoClienteId?` (devem pertencer ao cliente → 400). `OrcamentoDetalheDto` acrescenta `EnderecoEntrega: EnderecoClienteDto?` e `ContatoCliente: ContatoClienteDto?` já resolvidos (selecionado ou principal). PDF e mensagens usam os resolvidos.
- Busca de clientes considera todos os endereços e contatos (via `busca_normalizada`, item 6).

### Item 2 — Consulta de CNPJ

- `GET /api/clientes/cnpj/{cnpj}` (`Operacao`). CNPJ com 14 dígitos e DV válido; senão 400 `CNPJ_INVALIDO`.
- Resposta sempre 200 quando o CNPJ é válido: `ConsultaCnpjDto(bool Encontrado, string? Fonte, string? RazaoSocial, string? NomeFantasia, string? Telefone, string? Email, EnderecoDto? Endereco, IReadOnlyList<InscricaoEstadualDto> InscricoesEstaduais, string? Mensagem)`; `InscricaoEstadualDto(string Numero, string Uf, bool Ativa)`. Falha, timeout ou limite → `Encontrado=false` e `Mensagem` amigável (cadastro manual, sem erro).
- Interface `IConsultaCnpj` (Application) e implementação na Infrastructure: `HttpClient` nomeado, hosts fixos, timeout 5 s por provedor, cache em memória de 10 min por CNPJ, fallback BrasilAPI → CNPJá pública para dados; CNPJá pública → CNPJ.ws para IE. Endpoints e formatos confirmados na documentação pública antes de implementar (nunca com o CNPJ da empresa).
- Testes só com `HttpMessageHandler` simulado: sucesso, sem IE, várias IEs, timeout, limite (429).
- Tela: botão "Buscar dados do CNPJ" e busca ao sair do campo (PJ, CNPJ válido); painel "Dados encontrados" com "Aplicar", nunca sobrescreve campo preenchido sem confirmação; escolha da IE (prioriza a UF do endereço); aviso de dados públicos possivelmente desatualizados.

### Item 3 — Alertas na lista de pedidos

- `PedidoListaItemDto` acrescenta `Alertas: AlertasPedidoDto(bool SemFichaTecnica, bool FaltaMaterial, IReadOnlyList<string> MateriaisEmFalta, bool PrazoVencido)`, calculados na mesma consulta (sem N+1), só para pedidos não entregues/cancelados.
  - `SemFichaTecnica`: existe pendência de ficha técnica do pedido.
  - `FaltaMaterial`: alguma reserva com quantidade pendente (mesma regra do detalhe/materiais); `MateriaisEmFalta` = nomes com a quantidade faltante.
  - `PrazoVencido`: prazo de entrega < hoje (fuso do sistema).
- `PedidoFiltro` acrescenta `ComPendencia: bool?`. `IndicadoresDto` (dashboard) acrescenta `PedidosComPendencia: int`.

### Item 4 — Dados da empresa

- Tabela `dados_empresa` (linha única): `id`, `nome_fantasia` (100), `razao_social` (150), `cnpj` (14), `inscricao_estadual` (20), `cep`, `logradouro`, `numero`, `complemento`, `bairro`, `cidade`, `uf`, `telefone`, `whatsapp`, `email` (150), `site` (150), `logo_anexo_id` (FK `arquivos_anexos`, null), `versao`, `atualizado_em`, `atualizado_por`. Todos opcionais.
- `GET/PUT /api/configuracoes/empresa` (`Administracao`) e `GET /api/empresa` (`Operacao`, só dados públicos + `Configurado: bool`). Logo pelo fluxo de anexos existente.
- Precedência: valor do banco → `Empresa__*` (fallback/valor inicial, documentado) → vazio. PDF nunca quebra sem dados; Administrador vê "Configure os dados da empresa" no detalhe do orçamento.
- Seed de demonstração: apenas valores de exemplo neutros.

### Item 5 — IE do cliente

- Resumos de cliente no orçamento, pedido e documento do PDF acrescentam `InscricaoEstadual` (PJ). Exibida junto do CNPJ. Sem banco.

### Item 6 — Pesquisa universal

- Colunas `busca_normalizada` (texto, default `''`) em `produtos`, `materias_primas`; em `itens_orcamento` a coluna `produto_nome_normalizado`. `clientes.busca_normalizada` passa a incluir fantasia, razão social, IE, cidades, logradouros e todos os contatos. Preenchidas pelo domínio ao salvar; backfill na migration com a expressão SQL da seção 5.
- Índices: GIN `pg_trgm` nessas colunas se a extensão for aceita pelo comparador; senão, sem índice e registrado (volume pequeno).
- Clientes: nome, razão, fantasia, CPF/CNPJ com/sem máscara, telefones, e-mails, cidade, IE.
- Produtos: nome, referência, descrição, matérias-primas da composição.
- Orçamentos: número (`124`, `000124`, `#000124`), cliente, produtos dos itens, status (rótulo), data (`25/11/2026`; `25/11` = esse dia/mês em qualquer ano) e valor.
- **Regra de valor (decidida pelo usuário):** termo numérico encontra orçamentos com valor total **igual** (`50` → R$ 50,00; `50,5`/`50.5` → R$ 50,50; aceita `R$` e `1.234,56`) **e** números de orçamento que **contenham** o termo.

### Item 7 — Nota fiscal emitida

- `SituacaoPedido.NotaFiscalEmitida = 6` (texto `NotaFiscalEmitida`). Fluxo: Aberto → Em produção → Pronto → **Nota fiscal emitida** → Entregue. Etapa obrigatória: Pronto não vai direto para Entregue. Cancelamento continua permitido em Nota fiscal emitida (igual a Pronto).
- Colunas `pedidos.numero_nota_fiscal` (20, null) e `pedidos.data_emissao_nota_fiscal` (date, null). `AtualizarSituacaoPedidoRequest` acrescenta `NumeroNotaFiscal?` e `DataEmissaoNotaFiscal?`, aceitos só na transição para NF; registrados no histórico. O sistema não emite nota.
- Rótulo: "Nota fiscal emitida". Telas, abas/filtros, dashboard e testes atualizados.

### Item 8 — Referência

- `produtos.referencia` e `materias_primas.referencia` (20, único, obrigatório após a migration). Sequências `seq_referencia_produto`/`seq_referencia_materia_prima`. Formato gerado `PRD-0001`/`MP-0001`; editável (maiúsculas, `[A-Z0-9-]`, 1–20, único → 409 `REFERENCIA_DUPLICADA`).
- Migration gera para os existentes por data de criação e ajusta as sequências.
- Snapshot `itens_orcamento.produto_referencia` e `itens_pedido.produto_referencia` (null; backfill pelo produto atual).
- Requests de produto e matéria-prima acrescentam `Referencia?` (vazio = gerar). DTOs, selects, orçamento, pedido e PDF exibem.

### Item 9 — Listas gerenciáveis

- `TipoOpcaoCatalogo` acrescenta `CorPeca`, `CorArte`, `LocalAplicacao`, `CategoriaMateriaPrima` (`CategoriaProduto` já existe).
- Colunas de referência (FK `opcoes_catalogo`, null, `ON DELETE RESTRICT`): `itens_orcamento.cor_peca_opcao_id`, `cor_arte_opcao_id`, `local_aplicacao_opcao_id`; o mesmo em `itens_pedido`; `materias_primas.categoria` (50, null) e `materias_primas.categoria_opcao_id`.
- Itens continuam guardando o **texto** (`cor_peca`, `cores_arte`, `local_aplicacao`) no momento do uso, além da referência.
- `ItemOrcamentoRequest` acrescenta `CorPecaOpcaoId?`, `CorArteOpcaoId?`, `LocalAplicacaoOpcaoId?`; com id, o texto passa a ser o nome da opção ativa; sem id (compatibilidade), o texto é aceito e associado à opção ativa de mesmo nome normalizado, se existir.
- `POST /api/catalogo/opcoes` (`Operacao`) para "Cadastrar nova opção" no orçamento, limitado a `CorPeca`, `CorArte`, `LocalAplicacao`. Configurações (Admin) lista os novos grupos; opções usadas só são inativadas.
- Migration: agrupamento **conservador** dos textos existentes por chave = normalização da seção 5 com espaços colapsados (variações como "Preto"/"preta" ficam separadas); nome da opção = grafia mais frequente (empate: ordem alfabética). Relatório do mapeamento na seção 7 e consulta somente leitura para o usuário rodar no banco principal antes de atualizar.

### Item 10 — Estoque em abas

- Abas `?aba=materias-primas | produtos | compras | movimentacoes | repor` (padrão `materias-primas`). Carregamento, vazio e erro por aba.
- `GET /api/estoque/movimentos?pagina=&tamanhoPagina=&materiaPrimaId=` (`Operacao`), paginado, mais recentes primeiro (`PaginaDto<MovimentoMateriaPrimaDto>`).

## 6. Organização

| Agente | Worktree | Porta do banco | Itens |
|---|---|---|---|
| Banco e Domínio | `C:\dev\zalek360-agentes\banco` | 56101 | modelo de 1, 4, 7, 8, 9 e colunas/índices de 6 |
| Pedidos e Estoque | `C:\dev\zalek360-agentes\pedidos` | 56102 | 3, 10 (onda 1); 7 telas/transições (onda 2) |
| Pesquisa | `C:\dev\zalek360-agentes\pesquisa` | 56103 | 6 |
| Clientes e CNPJ | `C:\dev\zalek360-agentes\clientes` | 56104 | 5, 2 backend (onda 1); 1 e 2 telas (onda 2) |
| Configurações e Catálogo | `C:\dev\zalek360-agentes\catalogo` | 56105 | 4, 8 telas, 9 telas (onda 2) |
| QA | `C:\dev\zalek360-agentes\qa` | 56106 | revisão, e2e de aceite, matriz 200/403, regressão |

- Máximo de 3 agentes ao mesmo tempo. Uma branch por item (`item/NN-nome`), a partir da integração, para que um item bloqueado fique de fora sem travar a onda.
- O orquestrador integra por merge (sem rebase/force), roda os portões no `zalek360-revisao` e abre um PR por onda da integração para o `main`.

## 7. Mapeamento das listas (item 9)

Migration `20261129014355_ListasGerenciaveis`.

Fonte: dump do banco de revisão `banco-zalek360-revisao-20261128-132714.dump` (já com as migrations M1–M5), itens de orçamento **e** de pedido juntos.
Regra: chave = normalização de busca (minúsculas, sem acento, sem espaços nas pontas) com espaços internos colapsados; nome da opção = grafia mais frequente (empate: ordem alfabética `COLLATE "C"`); `ordem` sequencial por nome; textos dos itens não são alterados. Prévia equivalente no banco principal: `infra/implantacao/previa-listas-gerenciaveis.sql` (somente `SELECT`; rode no banco principal ANTES de atualizar para ver o mapeamento que a migration fará).

### Cores da arte (`CorArte`) — 11 opções, 42 linhas associadas

| Opção criada | Grafias agrupadas (linhas) | Linhas |
|---|---|---|
| 1 cor | “1 cor” (2) | 2 |
| 1 cor (azul) | “1 cor (azul)” (1) | 1 |
| 1 cor (preto) | “1 cor (preto)” (2) | 2 |
| 1 cor (rosa) | “1 cor (rosa)” (2) | 2 |
| 2 cores | “2 cores” (7) | 7 |
| 2 cores (azul e laranja) | “2 cores (azul e laranja)” (2) | 2 |
| 2 cores (branco e laranja) | “2 cores (branco e laranja)” (3) | 3 |
| Colorida | “Colorida” (2) | 2 |
| Colorida (foto) | “Colorida (foto)” (3) | 3 |
| Monocromática | “Monocromática” (10) | 10 |
| Vermelho e azul | “Vermelho e azul” (8) | 8 |

Textos parecidos que ficaram em opções **separadas** (diferem além da chave — ex.: gênero, prefixo ou letra; alguns são de fato diferentes). Para unir, inative um em Configurações:

- “1 cor” (2) × “1 cor (azul)” (1)
- “1 cor” (2) × “1 cor (preto)” (2)
- “1 cor” (2) × “1 cor (rosa)” (2)
- “2 cores” (7) × “2 cores (azul e laranja)” (2)
- “2 cores” (7) × “2 cores (branco e laranja)” (3)
- “Colorida” (2) × “Colorida (foto)” (3)

### Cor da peça (`CorPeca`) — 14 opções, 791 linhas associadas

| Opção criada | Grafias agrupadas (linhas) | Linhas |
|---|---|---|
| Amarela | “Amarela” (2) | 2 |
| Azul | “Azul” (90) | 90 |
| Azul marinho | “Azul marinho” (5) | 5 |
| Branca | “Branca” (9) | 9 |
| Cinza mescla | “Cinza mescla” (2) | 2 |
| Cru | “Cru” (4) | 4 |
| Inox escovado | “Inox escovado” (1) | 1 |
| Prata | “Prata” (3) | 3 |
| Preta | “Preta” (663), “PRETA” (2) | 665 |
| Preto | “Preto” (2) | 2 |
| Preto fosco | “Preto fosco” (2) | 2 |
| Rosa | “Rosa” (2) | 2 |
| cinza | “cinza” (2) | 2 |
| njbjlbl | “njbjlbl” (2) | 2 |

Textos parecidos que ficaram em opções **separadas** (diferem além da chave — ex.: gênero, prefixo ou letra; alguns são de fato diferentes). Para unir, inative um em Configurações:

- “Azul” (90) × “Azul marinho” (5)
- “Cinza mescla” (2) × “cinza” (2)
- “Prata” (3) × “Preta” (665)
- “Prata” (3) × “Preto” (2)
- “Preta” (665) × “Preto” (2)
- “Preto” (2) × “Preto fosco” (2)

### Local de aplicação (`LocalAplicacao`) — 8 opções, 44 linhas associadas

| Opção criada | Grafias agrupadas (linhas) | Linhas |
|---|---|---|
| Contorno total | “Contorno total” (5) | 5 |
| Corpo | “Corpo” (5) | 5 |
| Corpo do copo | “Corpo do copo” (5) | 5 |
| Frente | “Frente” (21) | 21 |
| Frente e costas | “Frente e costas” (1) | 1 |
| Peito esquerdo | “Peito esquerdo” (3) | 3 |
| Peito esquerdo e costas | “Peito esquerdo e costas” (2) | 2 |
| peito centro | “peito centro” (2) | 2 |

Textos parecidos que ficaram em opções **separadas** (diferem além da chave — ex.: gênero, prefixo ou letra; alguns são de fato diferentes). Para unir, inative um em Configurações:

- “Corpo” (5) × “Corpo do copo” (5)
- “Frente” (21) × “Frente e costas” (1)
- “Peito esquerdo” (3) × “Peito esquerdo e costas” (2)

### Conferência após a migration no dump

- Opções criadas: CorArte 11, CorPeca 14, LocalAplicacao 8 (33); as 52 opções existentes ficaram idênticas (hash).
- Itens associados: orçamento 470/29/30 e pedido 321/13/14 (cor da peça / cores da arte / local) = 791/42/44, iguais à prévia somente leitura.
- Hash de todas as linhas de itens (sem as colunas novas) idêntico antes/depois: nenhum texto alterado. Matérias-primas: nenhuma categoria (nada a agrupar).

## 8. Decisões tomadas sem o usuário

| # | Decisão | Por quê | Como desfazer |
|---|---|---|---|
| D1 | Parte C não refeita: PR #3 e #4 já mesclados e R1 já vigente. | Evitar retrabalho. | — |
| D2 | Branches remotas mescladas **não** são apagadas. | O pedido manda apagar, mas o AGENTS.md proíbe apagar branches remotas; prevalece o mais conservador. | Apagar manualmente no GitHub. |
| D3 | Este documento usa o nome pedido (`docs/11-plano-agentes.md`), convivendo com `docs/11-atualizar-ambiente-principal.md`. | O pedido usa o nome para retomada. | Renomear e ajustar links. |
| D4 | Colunas atuais de endereço/contato do cliente ficam como espelho do principal. | Migration só aditiva; consumidores atuais seguem funcionando; reversível. | Migration futura que remova as colunas. |
| D5 | Endereço/contato do orçamento por FK `SET NULL`: removido o endereço, o orçamento volta a usar o principal. | Simples e sem perda de cadastro. | Snapshot de endereço no orçamento. |
| D6 | NF emitida: etapa obrigatória; número e data opcionais; cancelamento permitido como em Pronto. O usuário pode querer "pular com motivo" depois. | Decisão padrão do pedido. | Permitir transição Pronto → Entregue com motivo. |
| D7 | Consulta de CNPJ responde 200 com `Encontrado=false` em falha/limite. | Pedido: falha vira cadastro manual, sem erro. | — |
| D8 | Agrupamento das listas colapsa espaços, sem removê-los. | "Ignorando espaços" lido do modo que junta menos. | Reagrupar manualmente em Configurações. |
| D9 | Correção da corrida do "Sair" (pré-existente) incluída antes da Onda 1. | E2E da linha de base vermelho bloquearia todos os merges. | Reverter `item/00-base-e2e-estavel`. |
| D11 | Consulta de CNPJ chama BrasilAPI e CNPJá em paralelo (a CNPJá serve a dados e IE) e usa a CNPJ.ws quando a CNPJá não traz IE; cache só de resultado definitivo. Formato da CNPJá pública **não confirmado** (site responde 429 a acessos automatizados); BrasilAPI e CNPJ.ws confirmadas na documentação oficial. | Menor tempo no pior caso; se a CNPJá estiver em outro formato, os dados vêm da BrasilAPI e a IE da CNPJ.ws. | Ordem sequencial em `ConsultaCnpjPublica`. |
| D12 | CNPJ alfanumérico (Receita, 2026) ainda recebe 400: o validador existente só aceita 14 dígitos. | Fora do contrato; exige decisão. | Ampliar `DocumentoFiscal`. |
| D13 | Portões finais (backend, Vitest ×3, build, E2E completo, Compose) rodam com nenhum agente ativo. | Com agentes compilando em paralelo, o PostgreSQL da revisão estoura o tempo de autenticação e o E2E falha por ambiente. AGENTS.md já proíbe testes pesados em paralelo. | — |
| D14 | Pesquisa de orçamentos: termo só numérico procura número (contém) e valor (igual), e só compara com CPF/CNPJ/telefone a partir de 8 dígitos; `#124`/`000124` = número exato; termo com `R$` ou decimal = só valor. Efeito: "Caneca 500" não aparece pesquisando só `500`. | Sem isso, `50` traria todo cliente com 50 no telefone e anularia a regra de valor decidida pelo usuário. | Ajustar `InterpretadorBusca`. |
| D15 | Categoria do produto continua pesquisável por filtro à parte (não está em `busca_normalizada`); pedidos não mudaram a busca. | Fora do contrato; evita perder comportamento atual. | Incluir a categoria na coluna numa migration futura. |
| D16 | Referências dos existentes: produtos e matérias-primas não têm data de criação; a ordem usa o primeiro orçamento que usou o produto / primeiro movimento da matéria-prima; nunca usados ficam por último, por nome. | Ordem determinística e próxima da cronológica. | Editar as referências na tela. |
| D17 | Referência em branco na edição mantém a atual (gera só na criação). | Telas atuais não enviam o campo e ganhariam código novo a cada gravação. | — |
| D18 | NF: número e data enviados em transição que não seja para NF → 400; data não pode ser futura. Pedidos já em Pronto passam por NF. | Evita dado de NF em etapa errada. | Ignorar os campos em vez de recusar. |
| D19 | Endereços: todas as colunas opcionais (endereços legados podem ser parciais). Sem nenhum marcado como principal, o primeiro da lista vira principal (também ao remover o principal); dois principais → 400. | Cadastro legado tem só cidade em alguns clientes. | — |
| D20 | Listas do cliente sempre carregadas (`AutoInclude`) e troca de principal gravada em duas etapas na mesma transação. | O índice único parcial é verificado comando a comando. | — |
| D21 | Opção já associada a um item continua aceita depois de inativada; categoria da matéria-prima em branco na edição mantém a atual. | Editar um orçamento antigo não pode falhar por opção inativada. | — |
| D22 | `POST /api/catalogo/opcoes` (Operacao) para "Cadastrar nova opção" no orçamento fica com o Agente Catálogo (tela). | O Banco tratou como endpoint de tela. | — |
| D10 | `testes-selenium/` fica sob responsabilidade do QA: o item 1 muda o formulário de cliente. | Manter a suíte verde; o zip do professor já foi entregue e não muda. | — |

## 9. Diário de checkpoints

- 28/11/2026 — Onda 0 iniciada. Integração criada a partir de `main` `b5504f7`. Linha de base registrada (seção 3). Backup da revisão feito.
- 28/11/2026 — `item/00-base-e2e-estavel` integrado: E2E **24/24** após a correção (a falha de `catalogo.spec.ts:59` não se repetiu; segue em observação). Onda 0 concluída. Worktrees `banco`, `pedidos`, `clientes` criados; agentes da Onda 1 iniciados.
- 28/11/2026 — Agente Clientes concluiu: `item/05-ie-cliente` (169 testes backend, Vitest 55/55) e `item/02-cnpj` (194 testes, 32 novos, todos com provedores simulados). Ambos integrados sem conflito (`d62a6d9`).
- 28/11/2026 — Agente Banco concluiu a M1 (`20261128171633_BuscaNormalizadaProdutosMateriasItens`): comparador próprio e oficial na revisão com **0 divergências** (21 tabelas, 238 colunas, 71 constraints, 76 índices, 2 sequências); upgrade do dump antigo com contagens e hashes idênticos em 21 tabelas e backfill conferido contra reimplementação independente; `pg_trgm` mantido (extensão "trusted", funciona com dono do banco sem superusuário). Agente Pedidos concluiu `item/03-alertas-pedidos` e `item/10-estoque-abas`. Os três integrados sem conflito (`774dc66`).
- 28/11/2026 — Portões parciais da integração: backend **211/0/0**; Vitest **68/68** ×3; typecheck e build OK. Compose: o container `backend` antigo da revisão ficou zumbi ao recriar (erro do Docker Desktop); encerrou sozinho (137) e um segundo `up --build -d --wait` subiu saudável. Nenhum volume foi tocado.
- 28/11/2026 — Agentes em andamento: Pesquisa (`item/06b-pesquisa`) e Banco (M2 `item/08-referencias-modelo` e M3 `item/07-nota-fiscal-modelo`, empilhadas). A M2/M3 só entram na integração depois do PR da Onda 1.
- 28/11/2026 — E2E da integração com 3 agentes ativos: 21/24 em 24,6 min (linha de base: 7 min). A reexecução isolada de `acabamento` passou; `cenario-completo` falhou de novo nos dois perfis. Logs da API: **timeouts ao autenticar no PostgreSQL da revisão** (máquina saturada pelas compilações/testes dos agentes), sem erro de regra. Decisão D13: os portões finais de cada onda rodam com os agentes parados.
- 28/11/2026 — Agente Pesquisa concluiu `item/06b-pesquisa` (283 testes backend, 47 novos; todas as buscas por `LIKE ... ESCAPE`, sem `strpos`; índice trigram usado em clientes/produtos por texto). Integrado (`3955440`). Onda 1 completa em código; falta revisão do QA e portões finais com a máquina livre.
- 28/11/2026 — QA da Onda 1: **nenhum bloqueante**. Integrados os testes do QA (`AceiteOnda1PostgresTests`: matriz 200/401/403 dos endpoints novos e exclusivos da R1; regressão orçamento → pedido → estoque; `e2e/aceite-onda1.spec.ts`) e os ajustes `item/03b-ajustes-qa-onda1` (I1 pedido aberto sem reservas passa a ser pendência na lista/filtro/dashboard; M1 saída voluntária também no interceptor de 401; M2 CNPJ sem redirecionamento e com limite de 256 KB; M5 HTML da dica; M6 número do pedido com zeros). Pendentes menores registrados: M3 cota dos provedores de CNPJ (D11), M4 filtros da lista de pedidos lidos só ao abrir (padrão anterior), M5 `aria-controls` nas abas, M7 selo "Prazo vencido" repete "(atrasado)".
- 28/11/2026 — Agente Banco concluiu M2 `20261128181902_ReferenciasProdutosMateriasPrimas` (`item/08-referencias-modelo`) e M3 `20261128191641_NotaFiscalPedido` (`item/07-nota-fiscal-modelo`, empilhada): comparador 0 divergências em ambas (M3: 21 tabelas, 244 colunas, 71 constraints, 78 índices, 4 sequências); dump antigo com contagens/hashes idênticos e backfill conferido; backend 222/0/0. Ficam para a Onda 2. A M3 exige "Nota fiscal emitida" nos specs `cenario-completo` e `estoque-vendas`.
- 28/11/2026 — Portões finais da Onda 1 (máquina livre): backend **285/0/0**; typecheck OK; Vitest **68/68** ×3; build OK; Compose saudável.
- 28/11/2026 — E2E da Onda 1 com a máquina livre: **33/33** (6,0 min). Sem commits novos de outros no origin/main. PR #16 aberto e mesclado com merge commit (5a52995); branch remota mantida (D2); main local atualizado.
- 28/11/2026 — Onda 2 iniciada: M2 e M3 integradas na integração; backend **296/0/0**; comparador oficial **0 divergências** (21 tabelas, 244 colunas, 71 constraints, 78 índices, 4 sequências).
- 28/11/2026 — Onda 2 integrada até aqui: `item/07b-nf-telas` (Vitest 76), `item/08b-referencias-telas` (backend 300/0/0; conflito só de import resolvido), M4 `20261128201131_DadosEmpresa` (comparador 0 divergências: 22 tabelas, 264 colunas, 75 constraints, 81 índices, 4 sequências; dump antigo sem gravação de dados; backend 301/0/0), `item/02b-cnpj-tela` (Vitest 98) e `item/04b-empresa-tela` (Vitest 123). Backend na integração: **305/0/0**. Os agentes Banco e Clientes travaram uma vez por inatividade do stream; foram retomados sem perda (trabalho em andamento preservado em commit WIP).
- 28/11/2026 — E2E preliminares (com agentes ativos): specs novos/alterados de NF, referências, CNPJ, estoque-vendas e cenário completo **15/17** → a falha era seletor do spec do CNPJ (corrigido em `55d908c`; 6/6); specs da empresa, acabamento e proposta **13/13**.
- 29/11/2026 — Agente Banco concluiu M5 `20261129012805_EnderecosEContatosCliente` e M6 `20261129014355_ListasGerenciaveis` (comparador 0 divergências em ambas; dump antigo sem perda; backfill conferido; 33 opções criadas — mapeamento na seção 7). Integradas sem conflito. Integração: backend **325/0/0**; typecheck OK; Vitest **123/123**; comparador oficial **0 divergências** (24 tabelas, 296 colunas, 88 constraints, 96 índices, 4 sequências). Prévia somente leitura do mapeamento para o banco principal: `infra/implantacao/previa-listas-gerenciaveis.sql`.
- 29/11/2026 — QA da Onda 2 (parte integrada): nenhum bloqueante. I1 (Vitest com timeout de 5 s sob carga) → `testTimeout` 20 s; I2 (M5 copiava telefone `varchar(15)` para `varchar(11)`; abortaria no banco principal com dado legado) → colunas de telefone/WhatsApp dos contatos com 15 na própria M5, que ainda não estava aplicada em banco compartilhado (`item/01c-telefones-contatos`; validado com cliente legado de 15 caracteres). Itens 1 e 9 (telas) integrados; mock do catálogo ajustado no teste do item 1.
- 29/11/2026 — Portões finais da Onda 2 (máquina livre): backend **330/0/0**; typecheck OK; Vitest **150/150** ×3; build OK; comparador oficial **0 divergências** (24 tabelas, 296 colunas, 88 constraints, 96 índices, 4 sequências); upgrade do banco da revisão M4 → M6 com contagens e hashes idênticos em clientes, orçamentos, itens, pedidos, produtos, matérias-primas, movimentos e histórico (só `opcoes_catalogo` cresceu de 57 para 90, com as 57 antigas idênticas); E2E **52/53** → falha real de rolagem horizontal em 360 px no formulário de orçamento com nome/e-mail longos, corrigida em `2a1fd64`; E2E completo de novo **53/53**; Selenium **9/9**.
- Migrations em linha: cada migration do Agente Banco é integrada antes da próxima começar (evita conflito de `ModelSnapshot` entre branches).

- 29/11/2026 — Onda 2 mesclada (PR #17, `fbf8773`). Onda 3: acabamento do catálogo (`item/90-acabamento-catalogo`: listas com nova tentativa, corrida do cadastro de opção, IE da empresa no rodapé do PDF, logo validado antes do upload, `Suspense`, abas com `aria-controls`) e de clientes (`item/91-acabamento-clientes`: rádios com nome único, "Sede/Comercial", erro no apelido); documentação (`item/92-documentacao`). QA final: nenhum bloqueante; o importante I1 (no guia de atualização, a prévia vinha antes do `git pull` que traz o arquivo) foi corrigido, com a seção 8.6 sobre como voltar.
- 29/11/2026 — Portões finais da Onda 3 (máquina livre): backend **337/0/0**; typecheck OK; Vitest **159/159** ×3; build OK; comparador **0 divergências** (sem migration nova na Onda 3); Compose saudável; E2E **53/53** (7,7 min); Selenium **9/9**.
- 29/11/2026 — Onda 3 mesclada (PR #18, `1779eac`). Conferências pós-merge: 3 bancos temporários `schema_test_%` deixados pelo comparador (pipeline interrompido) removidos do PostgreSQL da revisão; prévia da seção 8.3 executada como escrita no PowerShell contra a revisão; constatado que o checkout do ambiente principal ainda não tem `.env` (Fase 7.1 pendente), então o guia ganhou a ordem combinada passos 0–7 + seção 8. Selenium regenerado no `main` (**9/9**).
- 29/11/2026 — Encerramento mesclado (PR #19, `f5236ef`). A revisão final apontou que a ordem combinada do guia punha o backup e a prévia antes do `git pull` que traz os arquivos (mesmo problema do I1 da Onda 3); corrigido no PR #20 (passo 0 → passo 2 → 8.1 → 8.3 → passos 3–6 → passo 7 + 8.5). PRs só de documentação, mesclados sem rodar de novo os portões de código.

## 10. Estado final (entrega)

- **PRs:** [#16](https://github.com/DaviMarszalek/Zalek360/pull/16) (Onda 1), [#17](https://github.com/DaviMarszalek/Zalek360/pull/17) (Onda 2) e [#18](https://github.com/DaviMarszalek/Zalek360/pull/18) (Onda 3, merge `1779eac`) mesclados; encerramento só de documentação nos PRs [#19](https://github.com/DaviMarszalek/Zalek360/pull/19) (merge `f5236ef`: guia de atualização para quem ainda não fez a Fase 7.1, este registro e o relatório Selenium regenerado) e [#20](https://github.com/DaviMarszalek/Zalek360/pull/20) (ordem corrigida no guia: `git pull` antes do backup e da prévia).
- **Itens bloqueados:** nenhum. Os 10 itens da Parte D foram entregues.
- **Migrations criadas (6):** `20261128171633_BuscaNormalizadaProdutosMateriasItens`, `20261128181902_ReferenciasProdutosMateriasPrimas`, `20261128191641_NotaFiscalPedido`, `20261128201131_DadosEmpresa`, `20261129012805_EnderecosEContatosCliente`, `20261129014355_ListasGerenciaveis`.
- **Não verificado:**
  - formato da API pública da CNPJá (site recusa acesso automatizado) e qualquer chamada real aos provedores de CNPJ (testes só com respostas simuladas);
  - execução da seção 8 do `docs/11-atualizar-ambiente-principal.md` numa cópia do banco principal (o upgrade foi provado no banco da revisão e no dump antigo);
  - envio real de e-mail (continua dependendo de SMTP da empresa).
- **Pendências menores conhecidas (não bloqueiam):** cota dos provedores de CNPJ sem limitador próprio (D11); busca de pedidos ainda por `Contains` (fora do item 6); categoria do produto fora de `busca_normalizada` (D15); termos duplicados em `clientes.busca_normalizada` (cosmético); modal da NF começa com a data de hoje (apagar para registrar sem data).
- **Decisões a confirmar com o usuário:** D6 (NF obrigatória, sem "pular com motivo"), D14 (termo numérico em orçamentos), D16 (ordem das referências dos existentes), D8/mapeamento das listas (seção 7), D19 ("Sede/Comercial" como rótulo do tipo Principal), D12 (CNPJ alfanumérico), D2 (branches remotas mescladas mantidas; apagar manualmente se quiser), item 9: botão "+" ao lado da lista para cadastrar opção, em vez de uma opção dentro da lista.
- **Ambiente:** worktrees e containers dos agentes removidos ao final; o backup do banco da revisão feito antes das migrations está em `C:\dev\zalek360-agentes\backups\` (fora do repositório). O ambiente principal `zalek360` não foi tocado.
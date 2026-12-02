# 11 — Atualizar o ambiente principal com segurança

**Para quem:** o responsável pelo computador onde roda o ambiente principal `zalek360` (portas 3000/5000/5432).
**Quando:** antes do próximo `docker compose up --build` do ambiente principal com o código da Fase 7.1 ou posterior.
**Duração:** cerca de 20 a 30 minutos, com o sistema indisponível por alguns minutos nos passos 4 e 5.
**Testado:** procedimento completo executado no ambiente de revisão (`zalek360-revisao`) em 25/11/2026, com os comandos abaixo e os nomes de container da revisão.

> **Já fez os passos 0–7 (Fase 7.1)?** Para trazer o pacote de melhorias de 29/11/2026 (endereços e contatos, consulta de CNPJ, dados da empresa, nota fiscal, referências, listas gerenciáveis, pesquisa, alertas e estoque em abas), vá direto para a [seção 8](#8-pacote-de-melhorias-de-29112026).
>
> **Ainda não fez os passos 0–7?** (Não existe `.env` na pasta do repositório: `Test-Path .env` responde `False`.) Faça tudo de uma vez, **nesta ordem**, porque as migrations do pacote rodam assim que a API nova sobe no passo 4:
>
> 1. passo 0 (conferir o ponto de partida);
> 2. passo 2 (`git switch main` / `git pull`; traz o script de backup e o arquivo da prévia; não mexe nos containers; se o repositório já estiver no `main` atualizado, não muda nada);
> 3. seção 8.1 (backup com `infra/backup/backup.ps1`; ele não usa `docker compose` e funciona sem `.env`) — substitui o passo 1; se o script falhar, use os comandos manuais do passo 1;
> 4. seção 8.3 (prévia das listas, somente leitura) — **antes** do passo 4;
> 5. passos 3, 4, 5 e 6 — as migrations rodam no passo 4; confira o log como na seção 8.4;
> 6. passo 7 e a lista da seção 8.5.
>
> Se precisar voltar depois do passo 4, siga a seção 8.6 (restaurar o backup da 8.1), mantendo o `.env` novo.

## Por que é preciso

A partir da Fase 7.1:
- o `docker-compose.yml` **não tem mais** chave JWT nem senha de banco padrão. Sem `JWT_CHAVE` e `POSTGRES_PASSWORD` no `.env`, **qualquer** comando `docker compose` desse projeto para com a mensagem `required variable ... is missing a value: Defina ... no .env`;
- fora de Development, a API **não sobe** com chave JWT curta ou já publicada no repositório, nem com senha de banco com menos de 16 caracteres ou publicada. O log mostra `Configuração insegura; a API não será iniciada.` e o motivo, sem valores;
- o PostgreSQL e a API passam a ser publicados só em `127.0.0.1` (o frontend continua acessível na rede, porta 3000);
- o Swagger só existe em Development; o cookie de sessão usa `Secure` por padrão; o seed de demonstração fica desligado por padrão.

O ambiente principal foi criado sem `.env`, ou seja, com a chave JWT e a senha de banco que estavam publicadas no repositório (que é **público** no GitHub). Quem conhece esses valores consegue forjar um login de Administrador. Este guia troca tudo sem perder dados.

> **Regras durante todo o procedimento**
> - Nunca use `docker compose down -v` nem remova volumes: o banco e as artes estão neles.
> - Não cole senhas ou chaves no chat, em e-mail, em commits ou em documentos. Os scripts geram e gravam os valores sem exibi-los.
> - Use o **PowerShell**, na pasta raiz do repositório (onde está o `docker-compose.yml`).

## 0. Conferir o ponto de partida

```powershell
docker ps --filter "label=com.docker.compose.project=zalek360" --format "{{.Names}}  {{.Status}}"
git status
```

Esperado: `zalek360-db-1`, `zalek360-backend-1` e `zalek360-frontend-1` em execução e o Git sem alterações locais.

## 1. Backup antes de qualquer mudança

Com os containers atuais ainda rodando:

```powershell
$destino = "C:\Backups\Zalek360"
New-Item -ItemType Directory -Force $destino | Out-Null
$data = Get-Date -Format yyyyMMdd-HHmmss
docker exec zalek360-db-1 sh -c 'pg_dump -U $POSTGRES_USER -d $POSTGRES_DB -Fc -f /tmp/zalek360.dump'
docker cp zalek360-db-1:/tmp/zalek360.dump "$destino\banco-$data.dump"
docker exec zalek360-db-1 rm /tmp/zalek360.dump
docker exec zalek360-backend-1 tar czf /tmp/anexos.tgz -C /app/data uploads
docker cp zalek360-backend-1:/tmp/anexos.tgz "$destino\anexos-$data.tar.gz"
docker exec zalek360-backend-1 rm /tmp/anexos.tgz
Get-ChildItem $destino | Select-Object Name, Length
```

Confira que os dois arquivos existem e não estão vazios, e copie a pasta para **outro disco ou nuvem** antes de seguir.

Os comandos acima funcionam com o código atual, antes do `git pull`. Depois de atualizado, use o script testado `infra/backup/backup.ps1` (gera também um manifesto com SHA-256) e teste a restauração com `infra/backup/restaurar.ps1`, como descrito em `docs/12-backup-e-restauracao.md`.

## 2. Atualizar o código

```powershell
git switch main
git pull
```

A partir daqui, os comandos `docker compose` do projeto exigem o `.env` (passo 3). Os containers atuais continuam rodando até serem recriados.

## 3. Criar o `.env` e trocar a senha do banco (ordem segura)

```powershell
powershell -ExecutionPolicy Bypass -File infra/implantacao/preparar-segredos.ps1 -ArquivoEnv .env -ContainerBanco zalek360-db-1 -GerarChaveJwt -TrocarSenhaBanco
```

O script, nesta ordem:
1. gera uma chave JWT nova (64 caracteres aleatórios) e uma senha nova para o PostgreSQL (43 caracteres aleatórios);
2. lê o usuário e o nome do banco do container atual, para continuarem iguais aos do volume existente;
3. grava o arquivo novo como `.env.novo`;
4. executa `ALTER ROLE CURRENT_USER WITH PASSWORD ...` **dentro do container do banco**, com a senha passada por variável de ambiente e `\getenv` do `psql` — nunca por argumento de linha de comando;
5. somente se o `ALTER ROLE` der certo, substitui o `.env` (UTF-8 sem BOM) e guarda o anterior como `.env.anterior`, se existia. Se falhar, o `.env` não é alterado.

Saída esperada, sem valores:

```
JWT_CHAVE gerada.
Senha do PostgreSQL alterada no banco.
Arquivo .env atualizado (anterior guardado como .env.anterior, se existia).
Próximo passo: recrie a API (docker compose ... up -d --build --no-deps backend frontend).
```

> A partir deste momento a API em execução ainda usa a senha antiga do banco nas conexões já abertas e vai falhar nas novas. Faça o passo 4 **em seguida**.

Depois, abra o `.env` num editor só para conferir as opções **não secretas** (não é preciso ler as linhas de segredo). Se quiser, copie do `.env.example` as linhas de `Empresa__*` e `Email__*`.

| Variável | Recomendação | Observação |
|---|---|---|
| `COOKIE_SEGURA` | `true` (padrão; pode omitir) | Veja o aviso abaixo. |
| `EXECUTAR_SEED` | `false` (padrão; pode omitir) | Nunca `true` em banco com dados reais. |
| `Empresa__*`, `Email__*` | conforme a empresa | Como no `.env.example`. |

> **Aviso sobre o cookie seguro (`COOKIE_SEGURA`)**
> Com `true` (padrão), o navegador só mantém o login em conexões **HTTPS** ou em `http://localhost`.
> Se alguém acessa o sistema por `http://IP-do-computador:3000` (outro computador da rede, sem HTTPS), o login **deixa de se manter**.
> Nesse caso: configure HTTPS (exemplo em `infra/nginx/zalek360.conf`) **ou** grave `COOKIE_SEGURA=false` no `.env` sabendo que o cookie de sessão passa a trafegar sem criptografia na rede local.

## 4. Recriar somente a API e o frontend

```powershell
docker compose up -d --build --no-deps backend frontend
```

O `--no-deps` não mexe no banco neste passo. Se aparecer `ports are not available ... bind: Normalmente é permitida apenas uma utilização`, o container antigo ainda estava liberando a porta: rode o mesmo comando de novo sem `--build` (`docker compose up -d --no-deps backend frontend`).

Conferência:

```powershell
curl.exe -s -o NUL -w "%{http_code}`n" http://localhost:5000/health        # 200
curl.exe -s -o NUL -w "%{http_code}`n" http://localhost:3000/api/auth/me   # 401 (sem login)
docker compose logs backend --since 5m | Select-String "Configuração insegura|password authentication failed"   # nada
```

- `Configuração insegura` no log: a mensagem diz qual variável corrigir no `.env`.
- `password authentication failed`: o `.env` e o banco ficaram diferentes; veja "Se algo der errado".

**Todos precisam entrar de novo:** a chave JWT mudou e as sessões antigas deixam de valer (esperado).

## 5. Publicar o banco só em 127.0.0.1

```powershell
docker compose up -d --wait
docker compose restart backend
docker compose port db 5432       # esperado: 127.0.0.1:5432
docker compose port backend 8080  # esperado: 127.0.0.1:5000
```

O primeiro comando recria o container do banco **com o mesmo volume** (alguns segundos fora do ar). O `restart backend` descarta as conexões antigas do pool: sem ele, as primeiras requisições depois do reinício do banco podem responder erro 500 (`57P01: terminating connection due to administrator command` no log), o que foi observado no teste da revisão.

## 6. Trocar a senha dos usuários de demonstração

As contas do seed antigo usam a senha de demonstração publicada no repositório. Redefina cada uma que existir no ambiente principal (`admin@zalekpersonalizados.com.br` e `gestor@...` ou `gestao@...`):

```powershell
powershell -ExecutionPolicy Bypass -File backend/tools/redefinir-senha/redefinir-senha.ps1 -Email admin@zalekpersonalizados.com.br
powershell -ExecutionPolicy Bypass -File backend/tools/redefinir-senha/redefinir-senha.ps1 -Email gestor@zalekpersonalizados.com.br
```

- A senha nova é pedida **duas vezes, sem eco** (mínimo de 12 caracteres). Ela não passa por argumento, log ou arquivo.
- Se o e-mail não existir, aparece `Nenhum usuário com esse e-mail. Nada foi alterado.`; tente o outro endereço do Gestor.
- As contas legadas Atendente/Operador não entram no sistema; não é preciso redefini-las.
- Detalhes: `backend/tools/redefinir-senha/README.md`.

Depois, entre no sistema com cada conta e a senha nova.

### 6.1 Criar a conta Gestor (se o banco não tiver uma)

Bancos antigos podem ter só o Administrador e contas Atendente legadas, que não entram mais. Para o dia a dia, crie uma conta Gestor (enquanto a tela de Usuários não existe):

```powershell
powershell -ExecutionPolicy Bypass -File infra/implantacao/criar-gestor.ps1 -Nome "Nome da pessoa" -Email gestao@empresa.com.br
```

- O script pede a senha **atual do Administrador** e a senha nova do Gestor (duas vezes), **sem eco**. Nenhuma senha passa por argumento, arquivo ou log.
- Ele entra como Administrador pela API deste computador (`http://127.0.0.1:5000`) e chama `POST /api/usuarios`. A senha segue a política da API (mínimo de 12 caracteres).
- Mensagens de erro vêm da API (por exemplo, e-mail já cadastrado ou senha curta); nesse caso nada é criado.

## 7. Conferência final

- [ ] `http://localhost:3000` abre o login e o login funciona com a senha nova.
- [ ] Dashboard, clientes, orçamentos e pedidos mostram os dados de antes.
- [ ] Gerar o PDF de um orçamento funciona.
- [ ] `http://localhost:5000/swagger/index.html` não abre (401 sem login; 404 com login): o Swagger só existe em Development.
- [ ] `docker compose port db 5432` mostra `127.0.0.1:5432`.
- [ ] O backup do passo 1 está copiado fora do computador.
- [ ] `git status` não mostra `.env`, `.env.anterior` nem `.env.novo` (são ignorados).
- [ ] Opcional: apague o `.env.anterior` quando tudo estiver conferido (ele contém os valores antigos).

## Se algo der errado

- **API não conecta ao banco (`password authentication failed`):** o `ALTER ROLE` e o `.env` ficaram diferentes. Rode o passo 3 de novo apenas com `-TrocarSenhaBanco` (gera outra senha, altera o banco e regrava o `.env`) e repita o passo 4.
- **Existe `.env.novo` e nenhuma mensagem de sucesso:** o `ALTER ROLE` pode ter sido aplicado sem a troca do arquivo. Renomeie `.env.novo` para `.env` e repita o passo 4.
- **Voltar o código:** `git switch --detach <commit anterior>` e `docker compose up -d --build`. O `.env` novo continua válido para o código antigo (mesmas variáveis). Não apague o `.env`: a senha antiga do banco não vale mais. Depois do pacote de 29/11/2026, voltar exige também restaurar o backup: veja a seção 8.6.
- **Restaurar dados:** restaure primeiro num banco temporário para conferir. Com os arquivos do passo 1: `docker cp banco-AAAAMMDD-HHMMSS.dump zalek360-db-1:/tmp/b.dump` e `docker exec zalek360-db-1 sh -c 'createdb -U $POSTGRES_USER zalek360_restauracao && pg_restore -U $POSTGRES_USER -d zalek360_restauracao --no-owner /tmp/b.dump'`. Para substituir o banco principal, siga a seção 4 do `docs/12-backup-e-restauracao.md`.

## Observações de segurança

- Os scripts nunca imprimem os valores. O `ALTER ROLE` envia a senha ao PostgreSQL dentro do container; a imagem `postgres:16-alpine` não registra comandos por padrão (`log_statement = none`). Não ative registro de comandos durante a troca.
- Para invalidar todas as sessões no futuro (por exemplo, ao desligar um colaborador), gere outra chave: `preparar-segredos.ps1 -ArquivoEnv .env -GerarChaveJwt -Substituir` e recrie a API (passo 4).

## 8. Pacote de melhorias de 29/11/2026

Traz as Ondas 1 a 3 do plano em `docs/11-plano-agentes.md` (PRs #16, #17 e #18), com **seis migrations novas**, todas só acrescentam (não apagam colunas nem dados):

| Migration | O que faz no banco |
|---|---|
| `BuscaNormalizadaProdutosMateriasItens` | Colunas de busca normalizada e índices `pg_trgm` (cria a extensão `pg_trgm`, que já vem no `postgres:16-alpine` e pode ser criada pelo dono do banco). |
| `ReferenciasProdutosMateriasPrimas` | Referências `PRD-0001`/`MP-0001` para os existentes (ordem: primeiro uso do produto / primeiro movimento da matéria-prima; nunca usados por último, por nome). |
| `NotaFiscalPedido` | Número e data da nota fiscal no pedido. Pedidos em **Pronto** passam a ir para **Nota fiscal emitida** antes de **Entregue**. |
| `DadosEmpresa` | Tabela dos dados da empresa (vazia; o sistema continua usando `Empresa__*` até você preencher em Configurações). |
| `EnderecosEContatosCliente` | Copia o endereço e o contato atuais de cada cliente para as listas novas como **principais**. As colunas antigas continuam. |
| `ListasGerenciaveis` | Cria opções de cor da peça, cores da arte e local de aplicação a partir dos textos já usados (agrupando só maiúsculas, acentos e espaços) e associa os itens. Os textos dos itens não mudam. |

As migrations rodam sozinhas quando a API sobe (por padrão; não é preciso nenhuma variável no `.env`).

### 8.1 Backup

```powershell
powershell -ExecutionPolicy Bypass -File infra/backup/backup.ps1 -Projeto zalek360 -Destino C:\Backups\Zalek360
```

Copie os três arquivos (dump, anexos e manifesto) para outro disco ou nuvem antes de seguir.

### 8.2 Atualizar o código (os containers continuam como estão)

```powershell
git switch main
git pull
```

Puxar o código não mexe nos containers em execução: o sistema continua na versão atual até o passo 8.4.

### 8.3 Prévia das listas (somente leitura, antes de atualizar)

Mostra as opções que a migration `ListasGerenciaveis` vai criar no **seu** banco, com as grafias agrupadas e quantos itens usam cada uma. Não altera nada (`BEGIN READ ONLY` e só `SELECT`).

```powershell
docker cp infra/implantacao/previa-listas-gerenciaveis.sql zalek360-db-1:/tmp/previa.sql
docker exec zalek360-db-1 sh -c 'psql -U $POSTGRES_USER -d $POSTGRES_DB -f /tmp/previa.sql'
```

Grafias parecidas que **não** forem agrupadas (ex.: "Preta" e "Preto") viram opções separadas; depois da atualização, inative a que não quiser em **Configurações > Opções**. Opções usadas não podem ser excluídas, só inativadas.

### 8.4 Subir a versão nova

```powershell
docker compose up -d --build --wait
docker compose restart backend
```

O `restart backend` descarta conexões antigas do pool caso o container do banco tenha sido recriado (é inofensivo se não foi). Conferência:

```powershell
curl.exe -s -o NUL -w "%{http_code}`n" http://localhost:3000/api/auth/me   # 401 (sem login)
docker compose logs backend --since 10m | Select-String "fail|Exception"    # nada
```

**Se o `--wait` falhar** (a API não fica saudável) ou o log mostrar erro de migration: rode `docker compose logs backend --since 10m` para ver o motivo e siga 8.6.

### 8.5 Depois de atualizar

- [ ] Entre como **Administrador** e preencha **Configurações > Dados da empresa** (nome, CNPJ, IE, endereço, contatos e logo). Enquanto estiver vazio, o PDF usa `Empresa__*` e o Administrador vê o aviso "Configure os dados da empresa" no orçamento.
- [ ] Em **Configurações > Opções**, revise os grupos "Cores da peça", "Cores da arte" e "Locais de aplicação" e inative as opções duplicadas ou de teste.
- [ ] Confira um cliente antigo: o endereço e o contato aparecem como principais.
- [ ] Confira a numeração `PRD-`/`MP-` em Produtos e Estoque; ajuste as referências que quiser (são editáveis).
- [ ] Pedidos que estavam em **Pronto** agora seguem para **Nota fiscal emitida** e depois **Entregue**.
- [ ] Gerar o PDF de um orçamento funciona.

### 8.6 Se precisar voltar

Depois que estas migrations rodam, **não basta voltar o código** (`git switch --detach <commit anterior>`): o banco passa a ter valores que a versão antiga não conhece (situação `NotaFiscalEmitida` nos pedidos e os tipos novos de opção), e a versão antiga quebra ao lê-los. Para voltar:

1. volte o código para o commit anterior (`git switch --detach <commit anterior>`);
2. **restaure o backup do passo 8.1**, seguindo a seção 4 do `docs/12-backup-e-restauracao.md` (o banco atual é preservado por renomeação);
3. `docker compose up -d --build --wait`.

Não use os `Down` das migrations: eles apagam endereços e contatos extras e as opções novas, e devolvem pedidos com nota fiscal para Pronto.

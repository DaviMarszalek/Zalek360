# Roteiro da apresentação final — Zalek360 (02/12/2026)

Duração: 10 minutos. O roteiro inteiro foi ensaiado de ponta a ponta com Playwright
(`frontend/e2e-apresentacao/roteiro.spec.ts`) no ambiente de apresentação recém-resetado.
As capturas do ensaio, que servem de plano B, estão em `docs/apresentacao/capturas/`.

## Antes de começar (até 15 min antes)

1. Abra o Docker Desktop e espere aparecer **Engine running**.
2. No PowerShell, na pasta do projeto:

   ```powershell
   powershell -ExecutionPolicy Bypass -File scripts\apresentacao\resetar.ps1
   ```

   Leva cerca de 2 minutos e termina com o quadro "ZALEK360 - APRESENTAÇÃO".
3. Abra o navegador em **http://localhost:3300**, com zoom de 100% a 110% e uma janela só. Deixe a tela de login aberta.
4. Deixe aberta, em segundo plano, a pasta `docs\apresentacao\capturas` (plano B).
5. Deixe na Área de Trabalho uma imagem de referência, por exemplo `homem-aranha.png`, para anexar ao orçamento.
6. Feche notificações (Teams, Outlook e WhatsApp Desktop).

| Login | E-mail | Senha |
|---|---|---|
| Gestor (usar na demonstração) | `gestao@zalekpersonalizados.com.br` | `Zalek@2026` |
| Administrador (só se perguntarem sobre configurações) | `admin@zalekpersonalizados.com.br` | `Zalek@2026` |

### Dados que o ambiente já traz

| O quê | Valor |
|---|---|
| Camiseta preta GG | saldo 10, mínimo 5 |
| Estampa Homem-Aranha | saldo 4, mínimo 3 |
| Caneca branca 325 ml | saldo 20, mínimo 5, toda reservada pelo pedido #000057 |
| Produto "Camiseta preta GG Homem-Aranha" | 1 camiseta + 1 estampa; venda R$ 59,90; custo R$ 28,00 |
| Plano B — orçamento #000124 | Transportes Rota Litoral, 5 camisetas Homem-Aranha, **Aguardando Retorno** |
| Plano B — pedido #000057 | Clínica Bem Viver, 25 canecas, **Aberto com pendência de 5 canecas** |
| Cliente que já existe (para a duplicidade) | CNPJ 12.345.678/0001-95 (Metalúrgica Horizonte) |
| Cliente novo da demonstração | Academia Movimento, CNPJ 38.221.907/0001-53 (não existe no banco) |

Números que vão aparecer ao vivo: o orçamento novo será o **#000126** e o pedido, o **#000058**.

---

## 0:00 – 1:30 · Contexto (sem sistema na tela, ou só na tela de login)

> "A Zalek Personalizados faz camisetas, canecas e brindes personalizados. Hoje o atendimento roda em
> WhatsApp, planilha e caderno. Isso gera três problemas: orçamento feito na mão, que leva tempo e sai com erro de conta;
> pedido aprovado sem saber se há material; e estoque que só se descobre que acabou na hora de produzir."

> "O Zalek360 junta isso num fluxo só: **cliente → orçamento → pedido → estoque**. O orçamento calcula sozinho,
> a aprovação gera o pedido e já reserva o material, e a baixa acontece quando a produção começa."

> "Vou mostrar um caso real de ponta a ponta: a Academia Movimento quer 5 camisetas pretas GG com a estampa do Homem-Aranha.
> Só que tenho 10 camisetas e **só 4 estampas**."

---

## 1:30 – 8:30 · Demonstração

### 1. Login (Gestor) e dashboard (1:30 – 2:00)

| Clique / digite | Diga |
|---|---|
| E-mail `gestao@zalekpersonalizados.com.br`, senha `Zalek@2026` → **Entrar** | "Entro como Gestor, o perfil do dia a dia. O Administrador só configura o sistema." |
| No dashboard, aponte "Orçamentos em aberto", "Vendas e operação" e "Aguardando retorno" | "O dashboard mostra o que precisa de atenção hoje: orçamentos esperando resposta, pedidos e o que repor no estoque." |

### 2. Estoque e composição do produto (2:00 – 2:45)

| Clique / digite | Diga |
|---|---|
| Menu **Estoque** (aba Matérias-primas) | "A matéria-prima é contada em unidades inteiras. Tenho 10 camisetas pretas GG e 4 estampas do Homem-Aranha, com mínimo de 3." |
| Menu **Produtos** → pesquisar `Homem-Aranha` | "O produto tem composição: 1 camiseta + 1 estampa, além de preço de venda e custo. É a composição que faz a reserva automática." |

### 3. Cliente: pesquisa, duplicidade e cadastro (2:45 – 3:45)

| Clique / digite | Diga |
|---|---|
| Menu **Clientes** → pesquisar `Academia Movimento` | "Antes de cadastrar, eu pesquiso. Não existe." |
| **Cadastrar novo cliente** → **Pessoa jurídica** → CNPJ `12.345.678/0001-95` → Tab | "O sistema não deixa cadastrar o mesmo CNPJ duas vezes: esse já é da Metalúrgica Horizonte." (aparece *Este CNPJ já está cadastrado*) |
| Troque o CNPJ por `38.221.907/0001-53` → Tab | "Com o CNPJ certo, sigo." |
| Razão social `Academia Movimento Ltda.` · Nome fantasia `Academia Movimento` | — |
| Aba **Contato** → E-mail `rafael@academiamovimento.com.br` → **Salvar cliente** | "Cliente salvo. Daqui já abro o orçamento." |

**Não clique em "Buscar dados do CNPJ".** Esse botão consulta serviços públicos externos e depende da internet. É um extra, não é requisito.

### 4. Orçamento: cálculo, foto, PDF, apresentar e contato (3:45 – 5:30)

| Clique / digite | Diga |
|---|---|
| Na página do cliente: **Novo orçamento** (o cliente já vem preenchido) | "O responsável é preenchido automaticamente com o usuário logado." |
| **Adicionar item** → Produto `PRD-0009 · Camiseta preta GG Homem-Aranha` → Quantidade `5` | "O valor unitário vem do preço de venda: R$ 59,90. O total é calculado sozinho: **R$ 299,50**." |
| Aponte o quadro do item: *Estampa Homem-Aranha … Falta: 1 un* | "Já na hora do orçamento o sistema avisa que falta 1 estampa, mas não bloqueia a venda." |
| Tipo de personalização `DTF` · Cor da peça `Preta` | — |
| **Anexar arte ou referência** → escolher a imagem da Área de Trabalho (opcional) | "A arte ou foto de referência fica anexada e passa para o pedido." |
| Aponte **Análise interna** (custo, margem) | "Custo e margem aparecem só aqui dentro; nunca vão no PDF nem na mensagem ao cliente." |
| Condição de pagamento: deixe **A combinar** → **Salvar orçamento** | "A condição de pagamento é opcional. O orçamento nasce **Em Elaboração**: #000126." |
| **Apresentar ao cliente** → Canal `WhatsApp` → WhatsApp `47997314520` | "A mensagem já vem pronta, sem custo nem margem." |
| **Baixar PDF da proposta** (abra o PDF por 5 s, se der tempo) | "Este é o PDF que vai para o cliente." |
| Marque *Já enviei a mensagem e anexei o PDF ao cliente.* → **Confirmar apresentação** | "Agora ele está **Aguardando Retorno**." |
| **Registrar contato** → WhatsApp → `Rafael confirmou 5 camisetas GG com a estampa do Homem-Aranha.` → **Registrar contato** | "Todo contato fica no histórico do orçamento e do cliente." |

**Não clique em "Abrir WhatsApp".** Isso abriria o aplicativo de verdade.

### 5. Aprovar → pedido com reserva e pendência (5:30 – 6:30)

| Clique / digite | Diga |
|---|---|
| **Registrar decisão** → **Aprovado** → WhatsApp → **Continuar** → **Aprovar e gerar pedido** | "Aprovou: o pedido é gerado automaticamente, com cliente, itens, artes e valores herdados." |
| Na janela *Pedido gerado com sucesso*, clique em **Ver pedido #000058** | "Status **Aberto**. Em *Materiais deste pedido*: 5 camisetas reservadas e só **4 de 5 estampas** reservadas; **1 pendente**." |
| **Atualizar status** → **Mover para Em produção** | "Se eu tento produzir com material faltando, o sistema **bloqueia**." |
| Leia a mensagem vermelha e clique em **Voltar** | Diga "**5 necessárias, 4 reservadas, 1 pendente**". A mensagem mostra "5.000 / 4.000 / 1.000", mas são unidades: é um problema conhecido de formatação, só no texto. |

### 6. Entrada das estampas → produção → entrega (6:30 – 7:45)

| Clique / digite | Diga |
|---|---|
| Menu **Estoque** → aba **Repor estoque** → passe o mouse na linha *Estampa Homem-Aranha* e clique no ícone **Planejar compra** (caixa com +). Alternativa: botão **Planejar compra** no topo e escolha *Estampa Homem-Aranha* | "O sistema já sugere o que comprar." |
| Quantidade `10` · Fornecedor `Estamparia Joinville` → **Salvar compra** | "Planejei a compra de 10 estampas." |
| Aba **Compras e entradas** → passe o mouse na linha *Planejada* e clique no **2º ícone** (caixa com ✓, *Marcar compra … como recebida*) | "Chegou: o saldo físico de estampas foi para 14." |
| Menu **Pedidos** → **#000058** → **Carregar ficha técnica** | "Recalculo a reserva do pedido: agora as 5 estampas estão reservadas e a pendência sumiu." |
| **Atualizar status** → **Mover para Em produção** | "Agora pode. **A baixa no estoque acontece aqui**, no início da produção: 5 camisetas e 5 estampas saem do físico." |
| **Atualizar status** → **Mover para Pronto** | — |
| **Atualizar status** → **Mover para Nota fiscal emitida** | "A nota fiscal é emitida fora do sistema; aqui só se registra que foi emitida (número e data são opcionais)." |
| **Atualizar status** → **Mover para Entregue** | "Fluxo concluído. O status avança uma etapa por vez e tudo fica no histórico." |

### 7. Estoque final, alerta de mínimo e histórico do cliente (7:45 – 8:30)

| Clique / digite | Diga |
|---|---|
| Menu **Estoque** | "Camisetas: 10 → **5**, exatamente no mínimo. Estampas: 4 + 10 − 5 = **9**. O contador *abaixo do mínimo* aponta as canecas, que estão todas reservadas para outro pedido." |
| Aba **Repor estoque** (opcional) | "O sistema diz o que repor e quanto falta comprar." |
| Menu **Clientes** → **Academia Movimento** | "No cliente, vejo o orçamento #000126, o pedido #000058 e todo o histórico." |

---

## 8:30 – 10:00 · Arquitetura e encerramento

> "Por baixo, o backend é **ASP.NET Core 8** em Clean Architecture: Domínio, Aplicação, Infraestrutura e API.
> As regras (reserva limitada ao saldo, bloqueio de produção, baixa no início da produção, saldo nunca negativo)
> estão no domínio e também como restrições no banco **PostgreSQL 16**."

> "O frontend é **Next.js e React** com TanStack Query. São dois perfis: **Gestor** para a operação e **Administrador**
> para configurações e usuários. A autenticação usa JWT em cookie."

> "Tudo sobe com **Docker Compose**; este ambiente de apresentação é isolado e é recriado com um comando.
> Os testes rodam contra PostgreSQL real: testes de backend com xUnit, testes de interface com Vitest e testes de ponta a ponta
> com Playwright. O roteiro que vocês viram também foi ensaiado automaticamente."

> "Ficaram como trabalhos futuros: integração de nota fiscal, ordem de serviço, financeiro e relatórios.
> Obrigado!"

(Os números exatos dos testes estão na COLA.)

---

## Se der erro, faça isto

| Situação | O que fazer |
|---|---|
| Site não abre / "não foi possível conectar" | Docker Desktop aberto? Rode `scripts\apresentacao\subir.ps1 -SemBuild`. Se demorar, vá para as **capturas**. |
| Login falha | Confira o endereço (**3300**) e a senha `Zalek@2026`. Se persistir, rode `resetar.ps1`. |
| CNPJ 38.221.907/0001-53 "já cadastrado" | O ambiente não foi resetado. Diga "esse cliente já existe, então vou direto ao orçamento", abra o cliente e siga do passo 4. Depois da apresentação, rode `resetar.ps1`. |
| O orçamento não salva ou o upload da imagem falha | Remova a imagem (ela é opcional) e salve de novo. Se ainda falhar, use o **atalho do plano B** abaixo. |
| A aprovação falha | Use o atalho do plano B (orçamento #000124). |
| "Mover para Em produção" passa sem bloquear | A pendência já foi resolvida (ambiente sem reset). Diga "neste caso o material já estava reservado" e mostre o bloqueio no **pedido #000057** (canecas). |
| "Não foi possível concluir a operação" ao **Baixar PDF da proposta** | Clique de novo. Se falhar outra vez, clique em **Registrar por outro meio** → **Marcar como apresentado** (sem PDF) e mostre o PDF de `capturas\orcamento-academia-movimento.pdf`. "Confirmar apresentação" só habilita depois que o PDF baixa. |
| Toast de erro de rede ou tela em branco | Recarregue com F5. Os dados ficam salvos; continue de onde parou. |
| Qualquer travamento com menos de 3 minutos restantes | Pare a demo ao vivo e mostre as capturas `13` a `22`, narrando. |

## Atalho do plano B (sem cadastrar nada)

Use só se a falha acontecer **antes de aprovar** o orçamento ao vivo.

1. Menu **Orçamentos** → **#000124** (Transportes Rota Litoral, *Aguardando Retorno*, 5 camisetas Homem-Aranha).
2. **Registrar decisão** → Aprovado → WhatsApp → Continuar → **Aprovar e gerar pedido**. Gera o próximo pedido, com a mesma situação: 5 camisetas reservadas, 4 de 5 estampas e 1 pendente.
3. Continue no passo 5 do roteiro (bloqueio → compra → carregar ficha técnica → produção → entrega).

Para mostrar só a pendência e o bloqueio, sem aprovar nada: abra o **pedido #000057** (Clínica Bem Viver), que tem 20 de 25 canecas reservadas e 5 pendentes.

## Plano C: capturas

Se o sistema não subir, apresente as imagens de `docs/apresentacao/capturas/`, na ordem:

| Nº | Tela |
|---|---|
| 01–02 | Login e dashboard |
| 03–04 | Estoque inicial e produto com composição |
| 05–07 | Cliente: não encontrado, CNPJ duplicado, cadastrado |
| 08–11 | Orçamento: novo (cálculo e falta), em elaboração, apresentar, aguardando retorno |
| 12 | Aprovar e gerar pedido |
| 13–14 | Pedido com pendência; produção bloqueada |
| 15–16 | Planejar compra; compra planejada |
| 17–19 | Pedido com materiais reservados; em produção (baixa); entregue |
| 20–22 | Estoque final, dashboard final e histórico do cliente |

O PDF da proposta está em `docs/apresentacao/capturas/orcamento-academia-movimento.pdf`.
O vídeo do ensaio fica fora do Git, em `data\apresentacao\video-roteiro.webm`.

## Depois da apresentação

- Para recomeçar do zero: `powershell -ExecutionPolicy Bypass -File scripts\apresentacao\resetar.ps1`.
- Para parar e manter os dados: `powershell -ExecutionPolicy Bypass -File scripts\apresentacao\parar.ps1`.
- O ambiente principal (`zalek360`, portas 3000/5000/5432) não é usado nem alterado por esses scripts.

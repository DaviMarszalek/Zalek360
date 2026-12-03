# COLA — Zalek360 (10 min)

**Antes:** Docker Desktop → *Engine running* → `powershell -ExecutionPolicy Bypass -File scripts\apresentacao\resetar.ps1` → **http://localhost:3300**
**Login:** `gestao@zalekpersonalizados.com.br` / `Zalek@2026` (Gestor)
**Ao vivo:** orçamento **#000126** · pedido **#000058** · Plano B: orçamento **#000124** (aprovar) · pedido **#000057** (pendência de canecas)

| Tempo | Passo | Clique / digite | Frase-chave |
|---|---|---|---|
| 0:00 | Contexto | — | "WhatsApp, planilha e caderno → um fluxo só: cliente → orçamento → pedido → estoque." |
| 1:30 | 1. Login | Gestor → **Entrar** → dashboard | "Gestor opera; Administrador só configura." |
| 2:00 | 2. Estoque | **Estoque**: camiseta 10 (mín. 5), estampa **4** (mín. 3) | "Unidades inteiras." |
| | Produto | **Produtos** → `Homem-Aranha` | "1 camiseta + 1 estampa; venda R$ 59,90, custo R$ 28,00." |
| 2:45 | 3. Cliente | **Clientes** → `Academia Movimento` → não existe | "Primeiro eu pesquiso." |
| | Duplicado | **Cadastrar novo cliente** → PJ → CNPJ `12.345.678/0001-95` → Tab | "CNPJ repetido é bloqueado." |
| | Cadastro | CNPJ `38.221.907/0001-53` · Razão `Academia Movimento Ltda.` · Fantasia `Academia Movimento` · aba Contato: `rafael@academiamovimento.com.br` → **Salvar cliente** | — |
| 3:45 | 4. Orçamento | **Novo orçamento** → **Adicionar item** → `Camiseta preta GG Homem-Aranha` · Qtd `5` · DTF · Preta · (imagem) | "Valor vem do produto: total **R$ 299,50**; já avisa *Falta: 1 estampa*." |
| | Interno | Aponte **Análise interna** · pagamento **A combinar** → **Salvar orçamento** | "Custo e margem nunca saem para o cliente." |
| | Apresentar | **Apresentar ao cliente** → WhatsApp `47997314520` → **Baixar PDF da proposta** → marcar → **Confirmar apresentação** | "Agora: **Aguardando Retorno**." |
| | Contato | **Registrar contato** → WhatsApp → texto → **Registrar contato** | "Tudo vai para o histórico." |
| 5:30 | 5. Aprovar | **Registrar decisão** → Aprovado → WhatsApp → **Continuar** → **Aprovar e gerar pedido** | "Pedido gerado e material reservado." |
| | Pedido | **Ver pedido #000058**: camiseta 5/5 · estampa **4/5, 1 pendente** | "A aprovação não trava; a falta vira pendência." |
| | Bloqueio | **Atualizar status** → **Mover para Em produção** → erro → **Voltar** | "Sem material não produz." (diga **5 / 4 / 1**; a tela mostra 5.000/4.000/1.000) |
| 6:30 | 6. Entrada | **Estoque** → **Repor estoque** → mouse na linha da estampa → ícone *Planejar compra* → Qtd `10` → **Salvar compra** → aba **Compras e entradas** → mouse na linha → **2º ícone** (recebida) | "Chegaram 10: estampa vai a 14." |
| | Reserva | **Pedidos** → #000058 → **Carregar ficha técnica** | "Pendência resolvida." |
| | Fluxo | **Em produção** → **Pronto** → **Nota fiscal emitida** → **Entregue** | "**Baixa no início da produção.** NF é só registro." |
| 7:45 | 7. Final | **Estoque**: camiseta **5** (= mínimo) · estampa **9** · alerta (canecas) → **Clientes** → Academia | "Histórico completo do cliente." |
| 8:30 | Arquitetura | — | ".NET 8 Clean Architecture · PostgreSQL 16 · Next.js/React · Docker Compose · JWT · 2 perfis · testes com PostgreSQL real." |

**Testes (02/12/2026):** backend 337 aprovados (0 falhas, 0 ignorados) · Vitest 159/159 · Playwright suíte completa 52/53 (o restante, por tempo de espera, aprovado ao repetir) · ensaio do roteiro 1/1.

**Não clicar:** "Buscar dados do CNPJ" (internet) · "Abrir WhatsApp" (abre o app).
**Erro?** F5 e continue. **Falhou antes de aprovar** → orçamento **#000124** → aprovar → siga do passo 5. **Sem sistema** → `docs\apresentacao\capturas` (01–22).
**PDF falhou?** Clique de novo em **Baixar PDF da proposta**. Se falhar de novo: **Registrar por outro meio** → **Marcar como apresentado** e mostre `capturas\orcamento-academia-movimento.pdf`.

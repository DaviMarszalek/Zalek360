# Alterações do Documento de Projeto — V4 → V5 (02/12/2026)

A V5 alinha o documento ao sistema entregue em 02/12/2026. Cada correção foi conferida no código (entidades, serviços, controllers, migrations e telas). A V4 foi preservada sem alterações em `Zalek360_Documento_Projeto_V4.docx`.

Arquivos:

- `Zalek360_Documento_Projeto.docx`: versão final entregue ao cliente (antes `Zalek360_Documento_Projeto_V5.docx`), gerada a partir da V4, mantendo estilos, cabeçalho, rodapé e imagens.
- `Zalek360_Documento_Projeto.pdf`: exportado pelo Microsoft Word (109 páginas). O LibreOffice não está instalado nesta máquina.

## Resumo por seção

| Seção | O que mudou |
|---|---|
| Histórico | Nova linha **02/12/2026 — V5**. |
| Introdução | Atores reais: Cliente (indireto), Gestor e Administrador. Funcionalidades descritas como entregues (reserva limitada ao saldo, pendências, baixa no início da produção, custo e margem só internos, registro de NF). Gestão de Serviços, Fornecedores, Compras completas, Financeiro e integração de NF passam a trabalhos futuros. |
| 1. Contexto | Novo diagrama de contexto: módulos entregues, extras opcionais (APIs públicas de CNPJ, SMTP) e futuros. |
| 2. Módulos | Gestão de Serviços marcada como **trabalho futuro**. Relacionamentos reescritos: reserva na aprovação, baixa ao passar a Em produção e liberação no cancelamento. Compras descritas como registro simples. |
| 3. Ambiente | Swagger só em desenvolvimento. UI com Tailwind e componentes próprios. Docker Compose com ambientes principal, revisão e apresentação. Nginx só como exemplo opcional. Azure e Vercel não implementados (futuro). |
| 4. Requisitos | Cada RF com **Situação: entregue, parcial ou futuro**. Fluxo do pedido Aberto → Em produção → Pronto → Nota fiscal emitida → Entregue. 4.3 (Ordem de Serviço) condensada como trabalho futuro. Nova **4.4**, com 11 requisitos acrescentados durante o desenvolvimento (produtos, análise interna, proposta, contatos, decisão, expiração, dados do cliente, configurações, usuários, registro de NF e consulta de CNPJ). |
| 5. RNF | Situação de cada RNF. PWA, HTTPS, tempo de resposta e disponibilidade marcados como parciais ou não medidos. Perfis Gestor e Administrador. |
| 6. Prioridades | Título "Definição das Prioridades e Escopo Entregue". Itens de OS como "Futuro" na tabela do MVP 2. Removida a tabela de fases antiga. Decisões **D1–D9** reescritas. Novas subseções: **Escopo entregue**, **Testes em 02/12/2026**, **Fora do escopo / trabalhos futuros** e a tabela **Situação dos requisitos em 02/12/2026**. |
| 7. Processos | RN 11–28 reescritas pelas regras reais. Processo 4 passou a "Produção e entrega do pedido (sem OS)". Novos diagramas: processos 1–2, processos 3–5 e máquinas de estado (orçamento, pedido, reserva e compra). |
| 8. Casos de uso | Nota sobre o ator (Atendente/Vendedor → Gestor). UC03, UC04, UC06, UC07 e UC08 ajustados. UC09/UC10 (OS) substituídos por **Avançar status do pedido** e **Cancelar pedido e liberar reservas**. Novo diagrama de casos de uso. |
| 9. Sequência | Os 5 diagramas (UC01–UC05) foram redesenhados com o ator Gestor e com as telas, os endpoints e as mensagens reais. O texto de leitura de cada diagrama foi reescrito. |
| 10. Protótipos | Nova **10.9 Telas do sistema implementado**, com 14 capturas do ensaio da apresentação e legendas com RF e UC. Os requisitos citados em 10.1–10.8 agora usam o mesmo texto das seções 4 e 5. Referências "RF 4.1.2.8/4.1.2.9 (novo)" trocadas por RF 4.4.5/4.4.4. Telas da 10.6 e da 10.8 descritas como no sistema real. |
| 11. Testes | Plano executado com os números reais. Cenários BDD-1 a BDD-8 com as mensagens e os botões reais da interface ("Salvar cliente", "Adicione pelo menos um item ao orçamento antes de salvar.", "Pedido gerado com sucesso", "Ver pedido" etc.) e numeração real dos orçamentos (#000123…). BDD-1 com CNPJ válido (…/0001-95). BDD-10 e BDD-11 sem OS. **BDD-12 = baixa no início da produção**. |
| Modelo do professor | Retiradas as instruções do modelo ("Apresente…", "Descreva…", "Primeiramente informe…") nas seções 7, 10, 11, 12, 13, 14 e 15, a imagem de exemplo do plano de testes (BDD do app de água) e a tabela de exemplo do dicionário (cod_matricula). Retiradas também as anotações de revisão "(reescrito)". |
| 12. Componentes | Diagrama e tabelas só com componentes reais (Next.js, ASP.NET Core 8, serviços, EF Core, QuestPDF, MailKit, PostgreSQL 16). Nginx opcional. |
| 13. Classes | Classes de OS removidas. MateriaPrima corrigida. Novas classes Produto e PendenciaFichaTecnicaPedido. Nota informal da V4 trocada por uma "Decisão de modelagem". |
| 14. DER | Os dois DERs da V4 foram substituídos por um DER gerado do `ModelSnapshot` (18 migrations, 24 tabelas), sem tabelas de OS. |
| 15. Dicionário | Tabelas da V4 (com OS) substituídas por **24 tabelas** conferidas nas migrations, agrupadas em Comercial, Produtos e estoque e Configuração e acesso. |
| Sumário | Títulos das seções 6 e 10 atualizados. |

## Números de testes citados na V5

- Backend: 337 testes xUnit com PostgreSQL real; 0 falhas e 0 ignorados.
- Frontend:
  - Vitest: 159/159.
  - Typecheck e build de produção: aprovados.
- Playwright (Edge):
  - Execução completa: 53 testes, dos quais 52 aprovados. O único que falhou (abas do estoque, por tempo de espera) foi aprovado ao ser repetido isoladamente (2/2).
  - Ensaio do roteiro da apresentação: 1/1.

## Decisões registradas

- **PDF.** Exportado pelo Word, porque o LibreOffice não está instalado.
- **Protótipos da V4.** As imagens da seção 10.1–10.8 foram mantidas como registro do planejamento. As telas reais estão na 10.9.
- **Textos-modelo do professor.** Retirados da versão final, a pedido.
- **Versão final para o cliente.** O texto e os diagramas não citam a data de entrega, as versões do documento (V4/V5) nem os ambientes de revisão e apresentação. As linhas V4/V5 do histórico ficaram em branco, como o usuário deixou.
- **Capturas da seção 10.9.** Refeitas pelo ensaio do roteiro, com o relógio do backend, do frontend e do navegador deslocado para 27/11/2026, para não mostrarem a data da entrega. O deslocamento foi aplicado só no ambiente de apresentação, com imagens temporárias (libfaketime), sem alterar o código. Depois, o ambiente foi recriado com o relógio normal. As capturas de `docs/apresentacao/capturas` e o documento das telas principais não foram alterados.
- **Gestão de usuários.** Marcada como **parcial**. Pela API, o Administrador só cria Gestor e lista usuários. A redefinição de senha é feita por ferramenta de linha de comando. Não há tela nem desativação.
- **Ajuste de estoque.** Marcado como parcial: não tem campo de motivo e é registrado como "Ajuste manual do saldo".
- **Complemento automático de reservas.** Marcado como futuro: hoje o Gestor usa "Carregar ficha técnica".
- **NF e consulta de CNPJ.** Tratadas como **extras**, não como requisitos entregues. A NF é apenas registrada (número e data); a consulta de CNPJ usa APIs públicas, não a Receita Federal.

## Não verificado

- O sumário da V5 é texto fixo herdado da V4. Os títulos foram revisados, mas não há números de página.
- A revisão visual foi feita por amostragem de todas as páginas do PDF, em miniatura. Não houve leitura linha a linha de todas as tabelas do dicionário.

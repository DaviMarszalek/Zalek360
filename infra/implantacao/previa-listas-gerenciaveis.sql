-- Zalek360 — prévia SOMENTE LEITURA do mapeamento da migration ListasGerenciaveis (item 9).
-- Não cria, altera nem apaga nada: apenas SELECT. Pode ser rodado no banco principal ANTES da atualização.
-- Mostra, por tipo, cada opção que a migration criará (grafia mais frequente; empate em ordem alfabética COLLATE "C"),
-- as grafias agrupadas nela e quantas linhas de itens (orçamento + pedido) usam cada grafia.
-- Chave de agrupamento = normalização de busca (minúsculas, sem acento, sem espaços nas pontas) com espaços internos colapsados.
BEGIN READ ONLY;

WITH textos AS (
    SELECT 'CorPeca' AS tipo, cor_peca AS texto FROM itens_orcamento
    UNION ALL SELECT 'CorPeca', cor_peca FROM itens_pedido
    UNION ALL SELECT 'CorArte', cores_arte FROM itens_orcamento
    UNION ALL SELECT 'CorArte', cores_arte FROM itens_pedido
    UNION ALL SELECT 'LocalAplicacao', local_aplicacao FROM itens_orcamento
    UNION ALL SELECT 'LocalAplicacao', local_aplicacao FROM itens_pedido),
limpos AS (SELECT tipo, btrim(texto) AS texto, regexp_replace(translate(lower(translate(btrim(texto), 'ÁÀÂÃÄÅÉÈÊËÍÌÎÏÓÒÔÕÖÚÙÛÜÇÑÝ', 'AAAAAAEEEEIIIIOOOOOUUUUCNY')), 'áàâãäåéèêëíìîïóòôõöúùûüçñý', 'aaaaaaeeeeiiiiooooouuuucny'), '\s+', ' ', 'g') AS chave FROM textos WHERE btrim(texto) <> ''),
grafias AS (SELECT tipo, chave, texto, count(*) AS linhas FROM limpos GROUP BY tipo, chave, texto),
escolhidas AS (SELECT DISTINCT ON (tipo, chave) tipo, chave, texto AS opcao FROM grafias ORDER BY tipo, chave, linhas DESC, texto COLLATE "C")
SELECT g.tipo, e.opcao AS opcao_criada, g.texto AS grafia, g.linhas,
       sum(g.linhas) OVER (PARTITION BY g.tipo, g.chave) AS linhas_na_opcao
FROM grafias g JOIN escolhidas e ON e.tipo = g.tipo AND e.chave = g.chave
ORDER BY g.tipo, e.opcao COLLATE "C", g.linhas DESC, g.texto COLLATE "C";

-- Resumo por tipo: quantas opções serão criadas e quantas linhas ficarão associadas.
WITH textos AS (
    SELECT 'CorPeca' AS tipo, cor_peca AS texto FROM itens_orcamento
    UNION ALL SELECT 'CorPeca', cor_peca FROM itens_pedido
    UNION ALL SELECT 'CorArte', cores_arte FROM itens_orcamento
    UNION ALL SELECT 'CorArte', cores_arte FROM itens_pedido
    UNION ALL SELECT 'LocalAplicacao', local_aplicacao FROM itens_orcamento
    UNION ALL SELECT 'LocalAplicacao', local_aplicacao FROM itens_pedido)
SELECT tipo, count(DISTINCT regexp_replace(translate(lower(translate(btrim(texto), 'ÁÀÂÃÄÅÉÈÊËÍÌÎÏÓÒÔÕÖÚÙÛÜÇÑÝ', 'AAAAAAEEEEIIIIOOOOOUUUUCNY')), 'áàâãäåéèêëíìîïóòôõöúùûüçñý', 'aaaaaaeeeeiiiiooooouuuucny'), '\s+', ' ', 'g')) AS opcoes, count(*) AS linhas_associadas
FROM textos WHERE btrim(texto) <> '' GROUP BY tipo ORDER BY tipo;

COMMIT;

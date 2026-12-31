# S9 · Produção (etapa 8, módulo 7)

Rascunho de planejamento, 26/12/2026. Só servidor. Recomendações aceitas pelo usuário: **Definidas em 26/12/2026**.

## 1. Objetivo e escopo

Um pedido vai do aceite à entrega pelo sistema, com fila, ficha e baixa dos insumos.

**Entra:** textos da capa no servidor, fila de produção, baixa dos insumos, ficha de produção em PDF.
**Fora:** arquivo de impressão com sangria (RF32, "Depois", etapa 11), agenda de máquinas, custo de mão de obra, telas.

**Já existe:** `grossura_mm`, `corte_elastico_mm` e `item_consumo` gravados; a rota de situação vem na S5.
**Lacuna (fechada no P1):** o servidor só aceitava `fundos` e `quero_algo_diferente` na personalização; **os textos da capa (Apêndice B) não são guardados**. Sem isso a ficha sai incompleta.

## 2. Itens do documento

- **RF:** 31, 33, 55, 67 (e 15, 16, 37, 38, 40, 42, 43, 46 no P1). **RN:** 03, 07, 11, 17, 22, 24, 25, 27, 28, 41. **UC:** 12, 14. **CA:** 01, 27, 29, 77 (regressão), 17, 22, 24, 89 (textos, a parte do servidor).

Itens novos, **Definidos** em 26/12/2026 e registrados no documento 1.39:

- RN86: a baixa acontece uma vez, ao iniciar a produção, pelo consumo gravado no aceite.
- RN87: diferença entre previsto e gasto é registrada como perda ou sobra (S8), sem mudar o `item_consumo`.
- RN88: a fila ordena por prioridade manual e depois por entrega prevista.
- RN89: a ficha é gerada na hora e não é guardada (privacidade).

## 3. Modelo de dados

Migração `Producao`:

- `movimento_estoque.item_id uuid REFERENCES item_versao`; único parcial `(item_id, insumo_id) WHERE tipo = 'saida_producao' AND estorna_id IS NULL`; CHECK: `saida_producao` exige `item_id`.
- `pedido.prioridade smallint NOT NULL DEFAULT 0`; índice da fila `(status, prioridade DESC, entrega_prevista) WHERE status IN ('sinal_pago','em_producao','pronto')`.
- Textos: mesmo JSONB `personalizacao` (`versao_formato` 1, lista `itens` do Apêndice B). Sem coluna nova.
- Sem tabela de fila nem de ficha.

## 4. Rotas

Papel: papeleiro.

| Método e caminho | Erros |
|---|---|
| PUT `/api/v1/pedidos/{id}/itens` (passa a aceitar `itens` de texto; dono ou papeleiro) | 422 por campo (`itens[0].personalizacao.itens[1].posicao`), 409 |
| GET `/api/v1/producao?status=&pagina=&tamanho=` | 403 |
| PATCH `/api/v1/pedidos/{id}/prioridade` (`versao`) | 404, 409, 422 |
| POST `/api/v1/pedidos/{id}/situacao` (S5; agora grava a baixa) | 409, 422 |
| POST `/api/v1/pedidos/{id}/ficha` (PDF) | 404, 409 pedido não fechado, 503 |

## 5. Pacotes

### P1 · Textos da capa no servidor
**Feito em 31/12/2026** (#71, documento 1.57; só servidor). RN137 a RN139 e CA196 a CA198, propostos. A fonte é o id do cadastro; a caixa de cada texto vem da tela (`caixa {larguraMm, alturaMm}`), porque o servidor não mede texto.

`modulo:producao`, `tipo:historia`. Levar regras de `textos.js` para C# puro: área segura, limite por face, caracteres, fontes e cores permitidas. Pode ser antecipado para antes do editor de textos da sprint Front.

- CA89: Testes: `textos_salvos_voltam_iguais`, `sem_textos_no_put_mantem`.
- CA24: `limite_por_face_422`. CA03: `fora_da_area_segura_422`.
- CA130: `fonte_nao_permitida_422`, `caracteres_acima_422`, `texto_vazio_descartado`, `versao_aceita_imutavel`, `alteracao_repete_textos`.

### P2 · Fila de produção
**Feito em 31/12/2026** (#72, documento 1.58; só servidor). RN140, RN141 e CA199, propostos. A migração `Producao` já traz todo o modelo da seção 3; o CHECK do item vale nos dois sentidos (só a baixa tem `item_id`). Estornar a baixa não libera baixar de novo o mesmo item: tratar no P3.

`modulo:producao`, `tipo:historia`.

- CA131: Dados pedidos com sinal pago, quando se abre a fila, então vêm por prioridade e entrega, com atraso marcado. Testes: `ordem`, `sem_aguardando_sinal`, `atrasado_no_fuso`, `prioridade_409`, `estoque_403`.

### P3 · Baixa dos insumos
**Feito em 31/12/2026** (#73, documento 1.59; só servidor, sem migração). RN142, RN143, CA200 e CA201, propostos. A ratificar: estorno da baixa segue recusado (409); o pedido em produção não volta nem é cancelado; o pedido com baixa em qualquer versão sai da lista de compras; alertas só na resposta que inicia a produção.

`modulo:producao`, `tipo:historia`. Na mesma transação da mudança para "Em produção"; o perfil estoque pode registrar perda e sobra pela S8.

- CA132: Testes: `baixa_igual_ao_consumo`, `repetir_nao_duplica`, `saldo_negativo_avisa_e_segue`, `versao_alterada_usa_a_vigente`, `pedido_sem_ficha_avisa`.
- CA133: necessidade de compra deixa de contar o pedido baixado. Teste: `necessidade_apos_baixa`.
- CA134: fluxo completo do aceite à entrega (pronto da etapa 8). Teste: `fluxo_completo`.

### P4 · Ficha de produção em PDF
**Feito em 31/12/2026** (#74, documento 1.60; só servidor, sem migração). RN144, RN145, CA202 e CA203, propostos. A ratificar: sem nome do cliente; versão = número da versão vigente; reimpressão em pedido entregue; posição automática indicativa. Falta medir o tempo (RNF05). **Sprint 9 concluída no servidor**; telas no marco Front.

`modulo:producao`, `tipo:historia`. QuestPDF: medidas, grossura, wire-o, corte do elástico, adicionais, opções, textos (posição em mm, fonte, cor), miniatura 2D das faces e fotos de tela, número e versão do pedido. O servidor não gera imagem 3D.

- CA01, CA27, CA29: Testes: `ficha_contem_grossura_corte_wireo` (ler o texto do PDF).
- CA135: `ficha_cliente_403`, `ficha_nao_fechado_409`, `ficha_com_foto_apagada_gera_sem_imagem`, `texto_do_cliente_como_texto_puro`, `versao_no_rodape`.

## 6. Integrações

S5 (rota de situação, pagamento), S8 (movimentos), S4 (versões, personalização, solicitação aberta bloqueia), Arquivos (imagem de tela), S6 (anonimizar os textos novos), Cadastros (fontes: os arquivos precisam estar no servidor).

## 7. Telas (marco Front)

Fila, ficha (baixar e imprimir), iniciar, pronto e entregue, prioridade, editor de textos.

## 8. Questões

1. **Em aberto:** o que a ficha precisa mostrar (questão 14). Aceito em 26/12/2026: pedir à papelaria um exemplo do que ela anota hoje.
2. **Definido em 26/12/2026:** ao iniciar. (Pergunta: Baixa ao iniciar ou ao concluir?)
3. **Definido em 26/12/2026:** não; depende das questões 7, 8 e 17. (Pergunta: Arquivo de impressão entra aqui?)
4. **Em aberto:** Quais fontes podem ser usadas e impressas (questão 18)?
5. **Definido em 26/12/2026:** confirmar os termos da licença do QuestPDF (há limite de faturamento) antes de distribuir o ERP.
6. **Definido em 26/12/2026:** na requisição, medindo; a fila só se passar da RNF05. (Pergunta: Gerar PDF na requisição ou em fila (RabbitMQ, na pilha definida)?)

## 9. Riscos

- P1 é o maior pacote: medir texto no servidor sem navegador diverge da tela. Validar por caixa informada em mm, com fontes iguais nos dois lados.
- Foto grande no PDF estoura memória: usar a versão de tela reduzida.
- Baixa duplicada: índice único.

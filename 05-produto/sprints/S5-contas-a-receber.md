# S5 · Contas a receber (etapa 4, módulo 4)

**Sprint terminada em 30/12/2026** (P1 a P5, só servidor); telas no marco Front.

Rascunho de planejamento, 26/12/2026. Só servidor. Recomendações aceitas pelo usuário: **Definidas em 26/12/2026**.

## 1. Objetivo e escopo

Registrar sinal e saldo, levar o pedido a "Sinal pago" e impedir produção sem sinal e entrega sem saldo.

**Entra:** formas de pagamento, recebimento idempotente, estorno, devolução, rota de situação (produção, pronto, entregue), cobranças em aberto, aceite das regras de cancelamento, lembrete de sinal, avisos por e-mail.
**Fora:** Pix automático, nota fiscal, taxa do cartão (S10), caixa (S10), compra e estoque (S7, S8), baixa de insumos e ficha (S9), telas.

**Já existe no código:** `conta_receber` (criada no aceite), `ContaReceber`, `Pedido.EntregaAPartirDe`, tabela 7.2 em `Situacoes` (com `SinalCoberto` e `SaldoPago`), `pedido.entregue_em`, `termos_aceitos_em`, `termos_versao`, `papelaria.versao_termos` e `dias_lembrete_sinal`, outbox `notificacao`.
**Não existe:** `forma_pagamento`, `recebimento`, `devolucao`, `POST /pedidos/{id}/situacao`.

## 2. Itens do documento

- **RF:** 29, 33, 63, 76 (feito no aceite), 77, 78, 79, 80, 81.
- **RN:** 12, 13, 15, 40, 41, 42, 43, 44, 45, 48, 49, 50, 51, 58, 59, 60, 63 (Definida).
- **UC:** 08, 12, 15 (devolução).
- **CA:** 09, 34, 35, 36, 38, 41, 42, 43, 44, 46, 47. CA33 (metade do pagamento), CA08 e CA95 (saldo refeito) entram como regressão.

Itens novos, **Definidos** em 26/12/2026 e registrados no documento 1.39:

- RN69: cobertura é do pedido, não da cobrança. Líquido = recebimentos não estornados − devoluções. Sinal coberto: líquido ≥ sinal. Saldo pago: líquido ≥ total vigente.
- RN70: sem sinal (0%), o aceite leva direto a "Sinal pago". **Defeito latente hoje:** o pedido fica em "Aguardando sinal" sem cobrança de sinal e não há como sair.
- RN71: estorno que descobre o sinal volta a "Aguardando sinal" e limpa entrega prevista e vencimento do saldo (salvo `nova_entrega` aceita). Em produção ou depois, registra o estorno sem mudar a situação.
- RN72: chave de idempotência repetida com corpo diferente responde 409.

## 3. Modelo de dados

Migração `ContasReceber` (conforme `schema.js`, grupo "Contas a receber"):

- Enums `forma_recebimento` e `causa_devolucao` (em SQL na migração, como na `Inicial`).
- `forma_pagamento(forma PK, nome, ativo, maximo_parcelas 1..24)`, com as 6 formas inseridas pela migração. Definido: coluna `xmin` para concorrência; `CHECK (maximo_parcelas = 1 OR forma = 'cartao_credito')`.
- `recebimento(id, conta_id FK, valor numeric(12,2)>0, forma FK, parcelas, recebido_em date, chave_idempotencia UNIQUE, estornado_por, estornado_em, motivo_estorno, criado_em, criado_por)`. CHECKs do schema mais `CHECK (estornado_em IS NULL OR trim(motivo_estorno) <> '')`. Gatilho: sem DELETE; UPDATE só preenche o estorno, uma vez.
- `devolucao(id, pedido_id FK, valor>0, forma FK, devolvido_em, causa, custo_retido>=0, motivo NOT NULL, chave_idempotencia UNIQUE, criado_em, criado_por)`; `CHECK` do custo retido. Somente inclusão.
- Índices: `recebimento(conta_id)`, `devolucao(pedido_id)`, `recebimento(recebido_em)` (para S10).
- Definido em 26/12/2026: `papelaria.texto_termos text NOT NULL DEFAULT ''` (hoje há só a versão). Mudar o texto sobe `versao_termos`.
- Dado existente: pedidos com sinal 0% em "Aguardando sinal" passam a "Sinal pago" na migração, com linha no histórico.

## 4. Rotas

Política nova `papeleiro_ou_financeiro`; usuário `financeiro.dev` no realm.

| Método e caminho | Acesso | Erros |
|---|---|---|
| GET `/api/v1/formas-pagamento` | papeleiro, financeiro | 401, 403 |
| PATCH `/api/v1/formas-pagamento/{forma}` | papeleiro, financeiro | 404, 409, 422 |
| GET `/api/v1/pedidos/{id}/cobrancas` | dono, papeleiro, financeiro | 404 (inclusive de outra pessoa) |
| POST `/api/v1/cobrancas/{id}/recebimentos` (`Idempotency-Key`) | papeleiro, financeiro | 404; 409 chave reusada ou cobrança cancelada; 422 `valor`, `forma`, `parcelas`, `recebidoEm`, `confirmarDiferenca`; 503 |
| POST `/api/v1/recebimentos/{id}/estorno` | papeleiro, financeiro | 404, 422 `motivo`; repetido: 200 sem gravar |
| POST `/api/v1/pedidos/{id}/devolucoes` (`Idempotency-Key`) | papeleiro, financeiro | 404, 409, 422 `valor` (acima do líquido), `causa`, `custoRetido`, `motivo` |
| POST `/api/v1/pedidos/{id}/situacao` (`versao`) | papeleiro | 404, 409 versão, 422 recusa da tabela 7.2 com o que falta |
| GET `/api/v1/cobrancas?situacao=&vencimentoAte=&clienteId=&pagina=&tamanho=` | papeleiro, financeiro | 403, 422 filtro |
| GET `/api/v1/pedidos/{id}/termos`; POST `.../termos/aceite` | dono ou papeleiro | 404; 409 versão dos termos mudou |

## 5. Pacotes

### P1 · Banco e domínio do contas a receber
**Feito em 27/12/2026** (documento 1.40). Desvios, Propostos:
- CHECK do estorno com `coalesce(trim(motivo_estorno), '') <> ''` (o da seção 3 aceitava motivo nulo).
- As 6 formas nascem ativas, com máximo de 1 parcela; o cartão é ajustado por PATCH.
- Na migração, sinal 0% é `percentual_sinal = 0` da versão vigente; sobe também `pedido.versao`.
- Gatilhos também contra TRUNCATE em `recebimento` e `devolucao`.
- `ContaReceber` movido para `Modulos/Receber`; política `papeleiro_ou_financeiro`; usuário de dev `financeiro.dev`.

Etiquetas: `modulo:receber`, `tipo:tarefa`. Tabelas, enums, gatilhos, classes `Recebimento`, `Devolucao`, `FormaPagamento`, cálculo puro `Saldo` (RN15, RN69) em `Modulos/Receber/Dominio`, rotas de formas de pagamento. Mover `ContaReceber` para `Receber` (Proposto).

- CA101: Dado o banco anterior, quando a migração aplica e reverte, então não há erro e as 6 formas existem. Testes: `migracao_aplica_reverte`, `formas_semeadas`.
- CA102: Dado um recebimento gravado, quando se tenta apagar ou mudar o valor, então o banco recusa. Testes: `banco_recusa_delete`, `banco_recusa_alterar_valor`, `banco_aceita_estorno_uma_vez`, `parcelas_no_pix_recusadas`.
- CA103: Dado o papeleiro, quando desativa uma forma ou muda o máximo de parcelas, então vale nos próximos recebimentos. Testes: `patch_forma_200`, `patch_versao_antiga_409`, `parcelas_fora_1_24_422`, `cliente_403`.

### P2 · Registrar recebimento e passar a "Sinal pago"
Etiquetas: `modulo:receber`, `tipo:historia`. **Feito em 30/12/2026** (documento 1.41). Decisões, Propostas (RN95 a RN97, CA144, CA145):
- Confirmação quando o valor difere do que falta na cobrança, limitado ao saldo do pedido.
- Aceite dos termos exigido para todo recebimento em "Aguardando sinal" (sinal 0% não); texto vazio e versão nova não o invalidam.
- Papeleiro não aceita por cliente com conta (409); recebimento repetido responde 201 com o mesmo registro.
- Prazo conta do recebimento mais recente; nova entrega anterior ao pagamento é ignorada; sem limite para data retroativa.
- Questões 36 (aceite no balcão) e 37 (data retroativa). As rotas de termos saíram do P5 para o P2.

Recusa o sinal sem o aceite dos termos (RN63; a coluna já existe no pedido, o texto e a rota de aceite vêm junto). Trava o pedido (`TravarAsync`), grava, recalcula, muda a situação, chama `EntregaAPartirDe` (ou `nova_entrega`), define o vencimento do saldo e grava o aviso, tudo numa transação. Inclui RN70 no aceite e o GET das cobranças do pedido.

- CA36: Dado um recebimento enviado, quando a tela repete com a mesma chave, então há um só registro. Testes: `repetido_mesmo_resultado`, `simultaneo_um_registro`, `chave_com_outro_corpo_409`.
- CA38: Testes: `cartao_3x_um_registro`, `pix_parcelado_422`, `parcelas_acima_do_maximo_422`, `forma_inativa_422`.
- CA33: Dado sinal de R$ 40 e prazo de 10 dias, quando o sinal é pago em 20/01, então entrega e vencimento do saldo são 30/01. Testes: `sinal_pago_define_datas`, `pagamento_parcial_nao_muda_situacao`, `data_no_fuso_da_papelaria`.
- CA104: Dado um valor diferente da cobrança, quando falta `confirmarDiferenca`, então 422; confirmado, grava e o excesso vira excedente. Testes: `diferenca_exige_confirmacao`, `excedente_calculado`.
- CA105: Dado sinal de 0%, quando o papeleiro aceita, então o pedido fica "Sinal pago". Testes: `aceite_sinal_zero`, `aceite_sinal_100_sem_saldo`.
- CA106: Dado um cliente, quando lê as cobranças, então vê só as dos próprios pedidos. Testes: `dono_200`, `outro_404`, `cliente_nao_registra_403`.

### P3 · Estorno e devolução
Etiquetas: `modulo:receber`, `tipo:historia`. **Feito em 30/12/2026** (documento 1.42). Decisões, Propostas (RN98 a RN100, CA146 a CA148):
- Estorno: 409 se o líquido ficaria negativo; repetido responde 200; sem aviso ao cliente. Nova entrega aceita volta a valer, mesmo anterior ao pagamento desfeito (leitura literal da RN71).
- Devolução: desistência só em cancelado; excedente até o excedente; valor mais custo até o líquido; forma desativada e data futura recusadas. Sugestão só para a equipe.
- Fica para pacote próprio, antes da S10: estorno de devolução (questão 39). Questões 38 (aviso) e 40 (desistência em produção).

Estorno, devolução, sugestão de valor no cancelamento e revisão de `AplicarPropostaAsync` e do cancelamento: **o líquido soma recebimentos também de cobranças canceladas**.

- CA107: Dado um sinal pago, quando é estornado, então volta a "Aguardando sinal" (RN71). Testes: `estorno_volta_situacao`, `estorno_em_producao_nao_muda`, `estorno_sem_motivo_422`, `estorno_repetido`.
- CA41: Dado desistência antes da compra com R$ 40 pagos, então a devolução é R$ 40. Teste: `devolucao_sinal_inteiro`.
- CA42: depois da compra, custo de R$ 15, devolve R$ 25. Testes: `devolucao_com_custo_retido`, `custo_em_outra_causa_422`, `valor_acima_do_liquido_422`.
- CA43: Testes: `excedente_so_por_devolucao`, `devolucao_sem_motivo_422`, `devolucao_idempotente`.
- CA108: Dado um saldo já pago e uma alteração aceita que muda o total, então o saldo a pagar e o excedente saem certos. Testes: `alteracao_aumenta_apos_quitado`, `alteracao_reduz_gera_excedente`, `cancelado_mantem_recebimentos`.

### P4 · Produção, pronto e entrega
Etiquetas: `modulo:receber`, `tipo:historia`. **Feito em 30/12/2026** (documento 1.43). Decisões, Propostas (RN101, RN102, CA149, CA150):
- Só `em_producao`, `pronto` e `entregue`; recusa 422 em `situacao` com o que falta; repetir responde 200.
- Solicitação aberta: pendente ou aguardando cliente. Estorno em produção não impede "pronto"; a entrega exige o saldo pago.

Rota de situação sobre `Situacoes`; avisos `pedido_em_producao`, `pedido_pronto`, `pedido_entregue`. S9 acrescenta a baixa depois.

- CA09 e CA34: Testes: `producao_sem_sinal_422`, `producao_sinal_parcial_422`, `producao_com_sinal_200`, `producao_com_solicitacao_aberta_422`.
- CA35: Testes: `entrega_com_saldo_422_mostra_falta`, `entrega_paga_grava_entregue_em`, `salto_de_situacao_422` (CA83), `versao_antiga_409`, `repetir_situacao_nao_duplica_historico`.

### P5 · Cobranças em aberto, termos e lembrete
Etiquetas: `modulo:receber`, `tipo:historia`. **Feito em 30/12/2026** (documento 1.44). Decisões, Propostas (RN103 a RN105, CA151 a CA153):
- `textoTermos` no GET/PATCH da papelaria; texto diferente sobe a versão.
- Lembrete a cada papeleiro ativo, uma vez por pedido (mesmo que volte a "Aguardando sinal"), com o modelo de e-mail dos avisos, sem texto próprio.
- Lista: falta pelo líquido do pedido; sem vencimento no fim; sem filtro vêm todas. Questão 41 (forma de pagamento na lista).

Lista paginada (situação calculada: aberta, vencida, paga, cancelada), termos e serviço diário do lembrete (mesmo padrão de `EnvioDeAvisos`; uma linha `lembrete_sinal` por pedido).

- CA109: Testes: `lista_abertas`, `lista_vencidas`, `paginacao_maximo_100`, `cliente_403`.
- CA44 (RN63): Dado um cliente antes do sinal, quando aceita os termos, então ficam data, hora e versão; sem o aceite, o recebimento do sinal é recusado (422). Sem conta, o papeleiro registra o aceite. Testes: `aceite_grava_versao`, `versao_mudou_409`, `recebimento_sem_termos_422`, `papeleiro_aceita_por_cliente_sem_conta`.
- CA47: Testes: `lembrete_apos_N_dias`, `lembrete_nao_repete`, `sem_lembrete_se_pago_ou_cancelado`.

## 6. Integrações

Pedidos: aceite (cobranças), proposta aceita (`AplicarPropostaAsync`), cancelamento (CA96), `Situacoes`, `Dono.cs`, `ModeloDeEmail`. Usuários: `Papelaria` (sinal, fuso, termos, lembrete), auditoria. S7 passa a informar se houve compra (causa da devolução); S10 lê `recebimento` e `devolucao` no caixa; S6 usa `entregue_em`.

## 7. Telas (marco Front)

Cobranças em aberto; cobranças do pedido com registro, estorno e devolução; mudança de situação; aceite dos termos pelo cliente; formas de pagamento e texto dos termos nas configurações.

## 8. Questões

1. **Definido em 26/12/2026:** o sinal só pode ser registrado com o aceite das regras de cancelamento; sem conta, o papeleiro registra o aceite (RN63).
2. **Em aberto:** texto das regras de cancelamento, que vem da papelaria (questão 34; pedir orientação jurídica, 13.3).
3. **Definido em 26/12/2026:** o valor pago a mais é devolvido (RN44). O crédito para o cliente fica para depois; não há tabela de crédito nesta sprint.
4. **Definido em 26/12/2026:** sim (RN69). (Pergunta: Pagou tudo de uma vez, aceitar num só registro na cobrança do sinal?)
5. **Definido em 26/12/2026:** não (RN41). (Pergunta: A papelaria pode liberar produção ou entrega sem pagamento (cliente de confiança)?)

## 9. Riscos

- Dinheiro em dobro: índice único da chave e trava do pedido; testar concorrência.
- Saldo errado após alteração ou cancelamento (cobrança cancelada com recebimento): P3.
- Usar `decimal`; comparar em centavos.
- `recebido_em` é data do fuso da papelaria; data futura responde 422.

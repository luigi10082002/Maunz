# Andamento das sprints

Desde 30/12/2026 (ordem do usuário): as sprints seguem sem parar, com commit, push e PR por pacote; merge com o GitHub Actions verde e o QA de acordo. Dúvidas sem recomendação do arquiteto vão para [duvidas.md](duvidas.md). A revisão de cada sprint com o usuário fica anotada aqui, sem parar o trabalho.

## Revisões de sprint pendentes
Desde 31/12/2026 a etiqueta e o fechamento do milestone saem junto com o último pacote (CI verde e QA de acordo); a revisão com o usuário fica anotada aqui e vem depois.

- **S11 · Painel e relatórios:** servidor pronto em 31/12/2026 (P1 a P3, documento 1.64 a 1.66); etiqueta `marco-2026-12-31-s11` e milestone fechado. Falta a revisão com o usuário. Próximo: marco Front (milestone 10).
- **S12 · Front (tema da papelaria):** pronta em 02/01/2027 (P1 a P22 e P18b, PRs #115 a #138, documento 1.67 a 1.91); etiqueta `marco-2027-01-02` e milestone 10 fechado. As capturas do documento são do protótipo, que não mudou, então não foram refeitas. Falta a revisão com o usuário. Próximo: correção dos defeitos, só depois da permissão do usuário (estimativa em `estimativa-bugs.md`).
- **S10 · Contas a pagar e caixa:** servidor pronto em 31/12/2026 (P1 a P3, documento 1.61 a 1.63); etiqueta `marco-2026-12-31-s10` e milestone fechado; P4 (taxa do cartão) no Backlog até a questão 29. Falta a revisão com o usuário.
- **S9 · Produção:** servidor pronto em 31/12/2026 (P1 a P4, documento 1.57 a 1.60); etiqueta `marco-2026-12-31-s9` e milestone fechado. Falta a revisão com o usuário.
- **S8 · Estoque:** servidor pronto em 31/12/2026 (P1 a P3, documento 1.54 a 1.56); etiqueta `marco-2026-12-31-s8` e milestone fechado. Falta a revisão com o usuário.
- **S7 · Compras:** servidor pronto em 31/12/2026 (P1 a P4, documento 1.50 a 1.53); etiqueta `marco-2026-12-31-s7` (sufixo porque a S6 fechou no mesmo dia) e milestone fechado. Falta a revisão com o usuário.
- **S6 · Privacidade:** servidor pronto em 31/12/2026 (P1 a P5, documento 1.45 a 1.49); etiqueta `marco-2026-12-31` e milestone fechado. Falta a revisão com o usuário.
- **S5 · Contas a receber:** revisada e aprovada pelo usuário em 30/12/2026; etiqueta `marco-2026-12-30` e milestone fechado.

## Depois da correção dos defeitos

- **Agente de UI/UX (pedido do usuário em 02/01/2027):** só depois de corrigir todos os defeitos abertos, criar com o Opus um subagente novo, focado na estilização do sistema como um todo (visual, consistência, conforto de uso), que rode no Sonnet e tenha as skills, plugins e ferramentas que ajudam nesse trabalho. Seguir o tema neutro no repositório (nome, logo e cores da papelaria fora do git). Base visual definida pelo usuário em 02/01/2027: o material de identidade visual da papelaria (`05-produto/identidade-visual/`: `tema.json`, `tema.css`, `guia.html`, fontes, tirado do Instagram da papelaria) e o logo fornecido (`Logos/`). As duas pastas estão no `.gitignore`: o tema da papelaria entra pela configuração do tema (ADR S12-1, no banco), nunca no código. Escopo reforçado pelo usuário em 02/01/2027: o agente é independente (trabalha sozinho, sem depender do arquiteto nem do dev para decidir o visual) e melhora o estilo do site como um todo; refazer o estilo do site do zero só em último caso, quando melhorar o que existe não bastar.
  - **Fluxo do agente de UI/UX (Definido pelo usuário em 02/01/2027):**
    0. *Criação:* a sessão principal desenha o agente com o Opus (roda no Sonnet), escolhe as skills, plugins e ferramentas (design, verificação visual por captura, acessibilidade e contraste) e o usuário aprova a definição.
    1. *Diagnóstico (sozinho):* percorre todas as telas a 360 e 1280 px com cada papel (cliente, papeleiro, estoque, financeiro, admin) e entrega relatório com capturas: consistência, espaçamento, hierarquia, tipografia, estados vazios e de erro, conforto no celular; diz se basta melhorar ou se é o último caso (refazer), e por quê.
    2. *Aprovação:* o usuário vê o diagnóstico e escolhe as prioridades; refazer do zero só com o ok explícito dele.
    3. *Pacotes de estilo:* uma sprint nova (milestone, uma issue por pacote). Por pacote: UI/UX implementa e tira capturas de antes e depois → QA (Sonnet) roda Vitest, axe e Playwright nos dois projetos → arquiteto (Opus) só documenta (cap. 12, CHANGELOG) e avisa se tocar regra → sessão principal faz commit, PR, merge com CI verde e limpeza do Docker. O dev só entra se o pacote mudar comportamento.
    4. *Revisão:* no fim da sprint, a sessão principal sobe o ambiente para o usuário ver o antes e o depois; ajustes pedidos viram pacotes novos.
    - *Regras:* o código recebe as melhorias com o tema neutro; o tema da papelaria entra só pela configuração no banco, no ambiente local, e o agente confere o visual com os dois temas. Contraste mínimo, alvos de 44 px, sem rolagem lateral a 360 px. Manter os rótulos e ids usados pelos e2e ou atualizar os e2e no mesmo pacote. O protótipo (`05-produto/prototipo`) fica como está.

## Para a sprint de front

- S12 P22: com a conta de login "pendente", falta na `/lgpd` o botão "Conferir a conta de login" (RN115; `POST /clientes/{id}/anonimizacao` com `confirmacao: true`); a anonimização apaga o login do cliente.dev no Keycloak da cópia, então o roteiro da fila precisa de cliente novo; limite de 5 pedidos de dados por hora em memória estoura em testes repetidos; teclado das telas novas não testado; Vitest instável sob carga (3 testes passam sozinhos). BUG33 registrado (fuso do aparelho).
- S12 P21: o mês de teste não tinha venda, então totais e CSV de vendas foram conferidos só com zero (falta teste com dados); teclado e o corte exato de 900 px não testados; `textos.spec` falhou de novo no computador e passou ao repetir (BUG31).
- S12 P20: banco de teste vazio, então o total de cada lista só foi conferido pelo e2e `painel_leva_a_lista`; não há usuário admin no realm de dev; axe do painel não rodou a 1280 px; ligar as vendas do financeiro ao relatório fica para o P21. Dois testes Vitest (`envio_preco_mudou`, `aceite_409`) falharam só com o .NET rodando junto (carga).
- S12 P19: fluxo previsto testado só vazio (sem cobranças e contas); teclado não rodado; no 409 não se confirmou a recarga dos dados; na cópia de QA falharam também `aparencia` (tema na entrada) e os dois testes de foto, que falham igual no HEAD e passam no CI (ambiente local: tema e MinIO da cópia).
- S12 P18b: a conta de compra (aviso de vencimento sugerido, fornecedor oculto) não foi testada no navegador por falta de conta de compra no banco de teste; o 422 do servidor não foi alcançado pela tela; depois de salvar, o foco vai para o body; no 409 o formulário fecha e o digitado se perde (por desenho). BUG32 registrado (servidor troca o fornecedor de conta de compra).
- S12 P18: nova despesa sem `Idempotency-Key` (dívida, 10.6: a tela relê e avisa; a duplicada se cancela antes de paga); editar conta e categoria foi para o P18b (#132); QA não testou os filtros de vencimento de/até nem mediu alvos fora da lista.
- S12 P17: a chave do lançamento vale só com o formulário aberto (se a resposta se perder e a pessoa voltar, conferir o extrato antes de relançar); estorno sem `Idempotency-Key` (a rota não aceita); chunk do build acima de 500 kB; sem teste de teclado nem medição do RNF03; CA78 no celular teve um timeout no login uma vez (instabilidade).
- S12 P16: o andamento da "compra já recebida" fica no `localStorage` sem o usuário (outro login no mesmo aparelho vê o aviso); a busca da compra perdida olha só as 20 mais recentes do fornecedor. BUG31 registrado (`textos.spec` local).
- S12 P15: falta um e2e próprio de cobranças no repositório (o roteiro do QA ficou fora); nenhuma forma do seed tem parcelas > 1; Esc do diálogo de estorno não conferido no navegador; `textos.spec` falhou uma vez por 429 do limite de pedidos do papeleiro (instabilidade de ambiente).
- S12 P14: RNF03 não medido na produção; o cliente vendo a data remarcada não foi testado no navegador (o pedido de teste não tinha conta ligada); Tab e foco não testados; iniciar, pronto e entregue cobertos só pelo e2e. Sobraram no dev os pedidos 798 a 801 "QA Prod".
- S12 P13: BUG30 corrigido. No navegador, a troca de texto e de capa numa alteração não foi conferida (o modelo de teste não tem texto na frente nem foto); o consumo novo está coberto só pelo xUnit `proposta_com_itens_novos_muda_ficha_e_consumo`.
- S12 P12: remarcar a entrega à mão (papeleiro) entra no P14, com `PATCH /pedidos/{id}/entrega-prevista`, RN e CA novos.
- S12 P11: BUG01 corrigido (409 sem vínculo); se a conta antiga sumir do Keycloak, a pessoa fica no 409 até acertar `keycloak_sub`. Tela "Confirme seu e-mail" não conferida (o Keycloak bloqueia antes; a tela de verificação dele tem rolagem lateral a 360 px). Sobrou no dev o cliente "Excl QA" com pedido recusado.
- S12 P10: BUG30 (alteração aceita não muda itens nem ficha) entra no P13. O 422 "Falta o aceite" visto pelo QA não se reproduziu; o fluxo ficou coberto por `aceite_do_cliente_libera_o_sinal` e pelo e2e `cliente_aceita_termos`. Corrigido o 409 ao alterar ou cancelar logo depois do aceite. Tela "Fale com a papelaria" em produção testada com resposta simulada; 409 da alteração sem asserção do status.
- S12 P9: BUG28 (3D de pedido antigo pelo catálogo atual) e BUG29 (aceite de termos vazios) em bugs.md; CA237 alinhado à RN39 (sinal sem vencimento); pixels do 3D com textos e foto no pedido enviado não conferidos; sobraram no banco de dev os pedidos 450 a 458 "QA P9 Caderno" e um texto de termos de dev.
- S12 P8: link "Meus pedidos" dentro da frase de `ResumoEnvio.tsx` tem menos de 44 px; aceito como exceção de link dentro de texto (WCAG 2.5.8). Pedido de outro cliente só testado no navegador com id inexistente; o cruzamento fica com o xUnit.
- S12 P8 → P9: o rascunho devolvido não mostra o comentário da devolução e ainda diz "Confira o resumo e envie"; "Apagar" só falha depois de confirmar. Propor `devolvido` em `PedidoResumo` (arquiteto).
- S12 P7: preço da estampa e da cor com foto nas duas faces segue cobrado até a questão 48; BUG27 (500 sem papelaria em `GET /papelaria/fotos`); sobraram no banco de dev pedidos de teste enviados e modelo/papel "QA F…".
- S12 P6: o editor não tem escrita direto na peça (escreve-se no campo), duplicar, camadas nem guias. Fontes propostas até a questão 18.
- S12 P6: escrever o texto direto na peça 3D (parte do RF36) ficou para depois; 9 fontes da capa Propostas até a questão 18; sobra no banco de dev o modelo "E2E P6 Caderno".
- S12 P5: RNF03 com 4G e CPU 4x: interface pronta em 2,1 s, 3D em 4,8 s (meta de 3 s atingida só na interface; medir em celular real). O 3D carrega na abertura da montagem, porque a prévia fica no topo. Rascunho duplicado se a rede cair depois do POST: tolerado, rever no P8. `<input type=radio>` de 24 px em `Opcoes.tsx` (o rótulo é o alvo; conferir). Aviso do jsdom sobre `getContext` nos testes Vitest. O QA corrigiu `aparencia.spec.ts` (o "Entrar" da entrada virou botão secundário).
- S12 P4: o QA no navegador rodou antes dos dois ajustes dos termos (409 com texto alheio e termos em branco); depois deles, Vitest 116/116, e o CI roda os e2e com banco vazio. O e2e de configurações sobe a versão dos termos no banco de dev a cada rodada. PATCH de configuração sem Idempotency-Key (a regra só exige em dinheiro e estoque). "pedidos lança um rascunho" falhou uma vez no celular por tempo e passou isolado (instável). `npm run lint` aparece como falha só pelo filtro de saída do terminal; o oxlint passa.
- S12 P3: `aparencia.spec.ts` cobre só o caminho feliz (422, contraste e estoque ficaram no roteiro manual do QA); o teste do logotipo confere EXIF, não blocos de texto/XMP do PNG; `TemaRotas.cs` grava o logotipo no armazenamento antes do commit (falha do banco deixa arquivo órfão); não dá para tirar só o logotipo, só restaurar tudo.
- S12 P2: o job de e2e do CI depende do Chrome já instalado no `ubuntu-latest`; 429 testado só no celular e 503 só no Vitest; aviso de bloco JS acima de 500 kB no build; RNF03 não medido; `theme_color` do manifesto fixo (rever no P3); CSP com fotos no P7.
- S12 P1: `e2e/tema.spec.ts` (CA225 no navegador) foi criado depois da rodada do QA e ainda não rodou verde; roda no job de Playwright do CI (P2). 3D e diálogo de excluir não testados no navegador nesta rodada. A conferir: Tab em /modelos e /papeis a 360 px cai num elemento que engloba o menu. O BUG01 apareceu no ambiente de dev (Keycloak reimportado) e foi contornado no banco de dev; a correção fica no P11.
- S11 P3: CSV sem teste do prefixo de tab e CR nem de margem negativa; `csv_sem_dado_pessoal` só procura nome e telefone. No consumo, o estorno de uma perda a tira do período original. `painel_volume` falhou na máquina local (mediana 644 a 1007 ms, também no código já em `main`): lentidão do WSL, o CI decide. A suíte completa leva cerca de 55 min aqui.
- S11 P3: o % no prazo ignora o atrasado ainda não entregue (tende a otimista); estornar uma perda muda um período já visto.
- S11 P2: o custo de cada item é arredondado em centavos antes de somar (decisão do dev ratificada pelo arquiteto, para as linhas fecharem com o total); o QA apontou perda de sub-centavos frente ao `custo_unitario` numeric(12,4). Mantido; rever se a papelaria comparar com o consumo. Faltam testes de custo fracionário, de `agrupar=semana` começando no domingo, de `de`=`ate` e de `agrupar=modelo` com cancelado.
- S11 P1: migração `Painel` sem teste de reversão; `painel_volume` não imprime a mediana medida; p95 do RNF05 não medido (só a mediana de 5).
- S10 P3: falta teste do fluxo com cobrança vencida contando hoje e do período de 366 dias aceito.
- S10 P3: o estorno de lançamento avulso leva a data do original, então muda o saldo de um mês já conferido; o lançamento estornado some da API e o motivo fica só no banco. Rever com a papelaria quando houver fechamento de mês.
- S10 P2: auditoria de pagamento e estorno sem teste; sem teste de estorno em conta cancelada nem de repetição com chave em conta cancelada. "Vencida" sai como `vencida: true` ao lado da situação (o filtro `?situacao=vencida` existe); conferir no front. A suíte do QA (614/614) rodou antes do ajuste do estorno repetido (200); depois dele, Pagar 15/15.
- S10 P1: paginação e filtro `fornecedorId` de `/contas-pagar` sem teste; UPDATE em `lancamento_caixa` sem teste (só DELETE). Conta gerada pela compra pode ser editada por PATCH (vencimento e valor), como o arquiteto ratificou.
- S9 P4: a miniatura só é conferida pela contagem de imagens; sem teste de 404 em pedido inexistente nem de fonte não cadastrada; tempo da ficha com fotos (RNF05) não medido. Licença do QuestPDF a confirmar antes de distribuir (questão 5 da S9).
- S9 P3: sem teste de concorrência real da trava dos insumos na baixa; repetir a mudança para "Em produção" responde antes de conferir a versão (vem da S5).
- S9 P2: sem teste no banco do CHECK de prioridade (10), do único `movimento_estoque_baixa_unica` e do CHECK inverso (item sem `saida_producao`); sem teste de ordem com entrega prevista nula nem de paginação inválida. Cobrir no P3.
- S9 P1: sem teste de `caixa` ausente e de giro, opacidade e espaçamentos fora da faixa; as faixas de opacidade (0,1 a 1), espaço entre letras (-0,05 a 0,6) e entre linhas (0,8 a 2,4) não vêm do protótipo: conferir na sprint de front com o editor de textos.
- S8 P3: sem teste de chave ausente (422) e de insumo excluído contado. A trava de insumos no recebimento de compra ficou explícita (`ORDER BY id FOR UPDATE`); a corrida apontada pelo QA não foi reproduzida.
- S8 P2: 503 só declarado na rota de movimento, sem caminho nem teste; Up da migração sem teste com `saida_manual` antiga sem observação (nenhuma rota a criava). Repetir a mesma Idempotency-Key devolve 201 de novo.
- S8 P1: sem teste dos únicos de `estorna_id`, `chave_idempotencia` e `inventario.chave`, do `contado >= 0` e do Down com movimento de tipo novo (cobrir no P2/P3). Extrato sem papelaria cadastrada dá 500.
- S11 P3: a data prometida original não se guarda (Definido pelo usuário em 31/12/2026): a entrega prevista se remarca conforme o sinal, o tempo do papeleiro e a compra dos insumos, e o prazo cumprido mede contra ela.
- S7 P4: o atalho "compra já recebida" (RN81) não tem rota própria; a tela encadeia criar, enviar e receber.

## Dívidas de teste

Lacunas apontadas pelo QA que não bloquearam o pacote:

- S7 P4: sem teste de 503 no recebimento nem de centavos no rateio entre 3 pedidos. Os números da suíte completa do QA vieram de uma execução cujos logs foram sobrescritos; o CI é a conferência.
- S7 P3: sem teste da corrida entre montar a compra e cancelar o pedido (o código trava o pedido com `FOR SHARE`); cancelamento parcial e "recebida = 409" dependem do P4.
- S7 P2: sem teste de compra "enviada" descontando (só a parcial), de `itensSemConsumo` preenchido e de insumo/fornecedor excluído; a resposta mostra o estoque mínimo mesmo sem `incluirMinimo`.
- S7 P1: sem teste dos CHECKs de `compra_item`, `movimento_estoque` e do único de `compra_recebimento.chave_idempotencia`; `migracao_aplica_reverte` confere só a existência das tabelas.
- S6 P5: reaplicar exclusão e anonimização após restaurar é passo manual; falha no meio da restauração exige limpar o banco à mão; o rclone copia o bucket inteiro para o /tmp do contêiner (espaço em disco). Risco: cópias na mesma máquina até decidir a questão 44.

- S6 P4: paginação de `/usuarios` sem teste (valores fora da faixa são ajustados em silêncio, sem 422); `no-store` e cabeçalhos em respostas 429 não testados; `BeginScope` do log não redige escopos. Login real com o mapeador de audiência no realm de dev não conferido (recriar o contêiner do Keycloak).
- S6 P3: sem teste do Down da migração com cliente anonimizado (CHECK recriado como NOT VALID; um UPDATE futuro nessa linha voltaria a ser checado), dos bytes no MinIO e de FotosNaoApagadas. `keycloak_sub` fica após anonimizar (pseudônimo). `maunz.anonimizacao` pode ser ligado por qualquer código na transação.
- S6 P2: foto enviada por conta da equipe e ainda não ligada a pedido entra na cópia dessa conta (não há como saber de quem é). Download repetido não auditado e POST sem limite: tratar no P4.
- S6 P1: a rotina apaga do armazenamento antes de gravar no banco; se o banco falhar logo depois, a foto fica como "viva" até a rodada seguinte (imagem quebrada nesse intervalo) e a falha só vai para o log, sem `erro_exclusao`. Sem teste do agendamento (`ExclusaoDiaria`) nem de a rotina pular a foto que está sendo anexada a uma solicitação.
- S5 P5: pedido sem linha no histórico nunca recebe lembrete (sem teste; na prática o aceite sempre grava histórico).
- S5 P4: concorrência na rota de situação (duas mudanças simultâneas) e teste de 503 nela.
- S5 P3: duas devoluções com chaves diferentes que somam exatamente o líquido.

## Defeitos achados de passagem

A lista completa e detalhada dos defeitos, com códigos BUG01 em diante, fica em [bugs.md](bugs.md).

- Dois logins diferentes (contas Keycloak distintas) com o mesmo e-mail dão erro 500 no vínculo da conta (visto pelo dev no S6 P1; não corrigido). Deve virar 409 ou um aviso claro.

## Pacotes

| Sprint | Pacote | Issue | Situação | Commit |
|---|---|---|---|---|
| S5 | P1 · Banco e domínio | #37 | Pronto (merge em main, PR #42) | 06d3fbe |
| S5 | P2 · Recebimento e "Sinal pago" | #38 | Pronto (PR #43) | f3176e3 |
| S5 | P3 · Estorno e devolução | #39 | Pronto (PR #44) | c87d38c |
| S5 | P4 · Produção, pronto e entrega | #40 | Pronto (PR #45) | 160e3b5 |
| S5 | P5 · Cobranças, termos e lembrete | #41 | Pronto (PR #51) | 3a0e855 |
| S6 | P1 · Rotina de exclusão das fotos | #46 | Pronto (PR #52) | 725156c |
| S6 | P2 · Cópia dos dados do titular | #47 | Pronto (PR #53) | ccc0dfd |
| S6 | P3 · Exclusão e anonimização | #48 | Pronto (PR #54) | 74ca037 |
| S6 | P4 · Revisão de segurança e auditoria | #49 | Pronto (PR #55) | b976039 |
| S6 | P5 · Cópia de segurança e restauração | #50 | Pronto (PR #56) | 588a575 |
| S7 | P1 · Banco, domínio e embalagem | #57 | Pronto (PR #61) | e8d3f6a |
| S7 | P2 · Lista de compras | #58 | Pronto (PR #62) | db3f997 |
| S7 | P3 · Pedido ao fornecedor | #59 | Pronto (PR #63) | 2b3433a |
| S7 | P4 · Recebimento e entrada no estoque | #60 | Pronto (PR #64) | f498c43 |
| S8 | P1 · Saldo, extrato e estoque baixo | #65 | Pronto (PR #68) | 9e9eb73 |
| S8 | P2 · Saídas, perdas, sobras e estorno | #66 | Pronto (PR #69) | 279af3f |
| S8 | P3 · Inventário | #67 | Pronto (PR #70) | f2782ee |
| S9 | P1 · Textos da capa no servidor | #71 | Pronto (PR #75) | c0da0ba |
| S9 | P2 · Fila de produção | #72 | Pronto (PR #76) | 5e545d8 |
| S9 | P3 · Baixa dos insumos | #73 | Pronto (PR #77) | a6e9fa7 |
| S9 | P4 · Ficha de produção em PDF | #74 | Pronto (PR #78) | 6e4835d |
| S10 | P1 · Contas a pagar e despesas | #79 | Pronto (PR #83) | 183d70c |
| S10 | P2 · Pagamento e estorno | #80 | Pronto (PR #84) | 1776c3b |
| S10 | P3 · Caixa e fluxo | #81 | Pronto (PR #85) | 1db1f73 |
| S10 | P4 · Taxa do cartão (só se a questão 1 for "sim") | #82 | Cancelado em 01/01/2027 (a taxa entra no preço do produto; questão 29) | |
| S11 | P1 · Painel | #86 | Pronto (PR #89) | 412d2fa |
| S11 | P2 · Vendas, custo e margem | #87 | Pronto (PR #90) | 42d1f7e |
| S11 | P3 · Relatórios de pedidos e consumo, CSV e indicadores | #88 | Pronto (PR #91) | d2d5c37 |
| S12 | P1 | #93 | Pronto (PR #115) | ce5c03e |
| S12 | P2 | #94 | Pronto (PR #116) | 7d6c4db |
| S12 | P3 | #95 | Pronto (PR #117) | 59f6736 |
| S12 | P4 | #96 | Pronto (PR #118) | 4bdabca |
| S12 | P5 | #97 | Pronto (PR #119) | ae9a5d3 |
| S12 | P6 | #98 | Pronto (PR #120) | e47d6b9 |
| S12 | P7 | #99 | Pronto (PR #121) | 516d7fa |
| S12 | P8 | #100 | Pronto (PR #122) | 14f019a |
| S12 | P9 | #101 | Pronto (PR #123) | b14d4d6 |
| S12 | P10 | #102 | Pronto (PR #124) | 033aaba |
| S12 | P11 | #103 | Pronto (PR #125) | 6da84db |
| S12 | P12 | #104 | Pronto (PR #126) | efbcf50 |
| S12 | P13 | #105 | Pronto (PR #127) | 3f3ceff |
| S12 | P14 | #106 | Pronto (PR #128) | 8d31356 |
| S12 | P15 | #107 | Pronto (PR #129) | 0250f6a |
| S12 | P16 | #108 | Pronto (PR #130) | 6483e9d |
| S12 | P17 | #109 | Pronto (PR #131) | ce296c6 |
| S12 | P18 | #110 | Pronto (PR #133) | 224ea99 |
| S12 | P18b | #132 | Pronto (PR #134) | 4313b00 |
| S12 | P19 | #111 | Pronto (PR #135) | 14e3ea7 |
| S12 | P20 | #112 | Pronto (PR #136) | 5e780b4 |
| S12 | P21 | #113 | Pronto (PR #137) | cabc2a2 + eaed057 |
| S12 | P22 | #114 | Pronto (PR #138) | 43faf90 |

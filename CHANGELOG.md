# Registro de mudanças

Cada pacote de alterações entra aqui, do mais novo para o mais antigo, com a sprint, as tarefas (#issue) e a versão do documento. Os marcos (`marco-AAAA-MM-DD`) fecham as sprints.

## Não lançado

- Documento 1.37: Sprint 4 encerrada.
- Documento 1.38: planejamento das sprints 5 a 11 (`05-produto/sprints/`) e decisões do usuário (RN63 a RN68; questões 34 e 35).
- Documento 1.39: todas as recomendações do planejamento das sprints 5 a 11 aceitas pelo usuário (RN69 a RN94, UC19 a UC24, CA101 a CA143).
- S5 P1 (#37): banco e domínio do contas a receber: tabelas de formas, recebimentos e devoluções, cálculo do saldo, rotas das formas de pagamento e sinal de 0% levado a "Sinal pago" na migração.
- Documento 1.40: Sprint 5, P1.
- S5 P2 (#38): registro do recebimento (com chave de idempotência), passagem a "Sinal pago" com entrega e vencimento do saldo, cobranças do pedido, aceite dos termos (RN63) e sinal de 0% no aceite (RN70).
- Documento 1.41: Sprint 5, P2.
- S5 P3 (#39): estorno de recebimento (com volta a "Aguardando sinal" quando o sinal fica descoberto), devolução idempotente com custo retido e sugestão de valor no cancelamento.
- Documento 1.42: Sprint 5, P3.
- S5 P4 (#40): rota de situação do pedido (produção, pronto, entregue), com recusa sem sinal ou sem saldo dizendo o que falta, data de entrega gravada e avisos ao cliente com conta.
- Documento 1.43: Sprint 5, P4.
- S5 P5 (#41): lista paginada das cobranças com situação calculada (aberta, vencida, paga, cancelada), edição do texto dos termos pela papelaria (texto novo sobe a versão) e lembrete diário do sinal em aberto ao papeleiro.
- Documento 1.44: Sprint 5, P5.
- S6 P1 (#46): rotina diária que apaga as fotos vencidas (versões de tela e de impressão) quando todos os pedidos que as usam venceram; prazo padrão de 90 dias; começa em modo de simulação (`Fotos:SimularExclusao`). Foto já apagada não pode ser ligada a pedido (422) e o pedido informa as removidas (`fotosRemovidas`).
- Documento 1.45: Sprint 6, P1.
- S6 P2 (#47): cópia dos dados do titular em ZIP (JSON e fotos ainda guardadas), pedida pelo cliente (`/api/v1/eu/dados`) ou gerada pela papelaria (`/api/v1/clientes/{id}/copia`), sem anotação interna, custos nem nomes da equipe.
- Documento 1.46: Sprint 6, P2.
- S6 P3 (#48): exclusão e anonimização no servidor: pedido de exclusão pendente pelo cliente, fila e recusa, anonimização pela papelaria (cadastro, textos e fotos; pedidos e valores ficam) e remoção da conta no Keycloak por conta de serviço. Recriar o contêiner do Keycloak em desenvolvimento.
- Documento 1.47: Sprint 6, P3.
- S6 P4 (#49): segurança e auditoria no servidor: rotas do admin (`/api/v1/usuarios` e `/api/v1/auditoria`), limites por pessoa com 429 e `Retry-After` (seção `Limites`), auditoria de cada download da cópia, cabeçalhos de segurança, log sem e-mail, CPF e telefone, e matriz de acesso testada. Fora de desenvolvimento, a API não sobe sem `Autenticacao:ExigirHttps` e `Autenticacao:Audiencia`.
- Documento 1.48: Sprint 6, P4.
- S6 P5 (#50): cópia diária cifrada do banco, do banco do Keycloak (que saiu do H2 para o PostgreSQL) e das fotos (serviço `copias`, perfil do Compose), guarda de até 30 dias, restauração em destino vazio e comando `apagar-fotos-vencidas`. Sprint 6 concluída no servidor.
- Documento 1.49: Sprint 6, P5.
- S7 P1 (#57): banco e domínio de Compras (compra, itens, pedidos atendidos, recebimento e livro do estoque, só inclusão) e embalagem por fornecedor no `PUT`/`GET` `/insumos/{id}/fornecedores`. Sem rotas de compra.
- Documento 1.50: Sprint 7, P1.
- S7 P2 (#58): lista de compras no servidor (`GET /api/v1/compras/necessidades`): consumo dos pedidos com sinal pago e em produção menos saldo e compras enviadas, arredondado em embalagens, por fornecedor preferido, com previsão dos que aguardam sinal e itens sem consumo à parte.
- Documento 1.51: Sprint 7, P2.
- S7 P3 (#59): pedido ao fornecedor no servidor (`/api/v1/compras`): rascunho, edição, envio, cancelamento e exclusão.
- Documento 1.52: Sprint 7, P3.
- S7 P4 (#60): recebimento total ou parcial (`POST /compras/{id}/recebimentos`, com Idempotency-Key), entrada no estoque, último custo, alerta de compra na solicitação, devolução sugerida e unidade bloqueada no insumo com compra. Sprint 7 concluída no servidor.
- Documento 1.53: Sprint 7, P4.
- S8 P1 (#65): saldo por insumo com estoque baixo (`GET /api/v1/estoque`) e extrato (`GET /api/v1/estoque/{insumoId}/movimentos`) no servidor. A migração `Estoque` já traz o modelo da sprint (tipos de movimento, estorno, chave e inventário).
- Documento 1.54: Sprint 8, P1.
- S11 P3 (#88): relatórios de pedidos do período (alterações e prazo) e de consumo de insumos, e exportação em CSV dos três relatórios (situação em português). Sprint 11 concluída no servidor.
- Documento 1.66: Sprint 11, P3.
- Documento 1.67: decisão do usuário sobre o prazo cumprido (RN165): mede contra a entrega prevista vigente; a data prometida original não se guarda.
- Documento 1.68: planejamento da sprint Front · Tema da papelaria (`05-produto/sprints/S12-front.md`): 22 pacotes, CA224 a CA250 reservados (propostos).
- S12 P1 (#93): base das telas, tema neutro "Maunz" com fontes Fraunces e Nunito, menu e rotas por papel, componentes comuns, e lint, Vitest, Testing Library e axe-core no CI.
- Documento 1.69: Sprint 12, P1.
- S12 P2 (#94): CSP do site, aviso de espera no 429 e no 503, manifesto do site, BUG24 corrigido e testes de fluxo no GitHub Actions.
- Documento 1.70: Sprint 12, P2.
- S12 P3 (#95): tema configurável da papelaria: colunas `papelaria.tema` e `logo_chave` (migração `TemaDaPapelaria`), rotas `/api/v1/tema` e `/api/v1/tema/logo`, tela Aparência com importação, prévia, avisos de contraste e restaurar; CSP com a API em `img-src`.
- Documento 1.71: Sprint 12, P3.
- S12 P4 (#96): tela Configurações do papeleiro (dados, sinal, prazos, texto de confirmação, regras de cancelamento, formas de pagamento e parcelas), sem mudança no servidor.
- Documento 1.72: Sprint 12, P4.
- S12 P5 (#97): catálogo `/catalogo` e personalizador do cliente, sem login até salvar; `GET /api/v1/modelos/{id}` traz `papel` e `fontes`.
- Documento 1.73: Sprint 12, P5.
- S12 P6 (#98, #20, #29): editor de textos na capa (catálogo e item do pedido), nove fontes no sistema (`FontesDaCapa`), `url` nas fontes e centro do texto usado na ficha.
- Documento 1.74: Sprint 12, P6.
- S12 P7 (#99, #34): foto de fundo no catálogo e no item do pedido, com envio, recorte, prazo de guarda e aviso de dpi; rota pública `GET /api/v1/papelaria/fotos`.
- Documento 1.75: Sprint 12, P7.
- S12 P8 (#100): resumo do pedido, envio e Meus pedidos do cliente, com filtro `?situacao=` em `GET /pedidos` (CA236).
- Documento 1.76: Sprint 12, P8.
- S12 P9 (#101): o cliente acompanha o pedido, vê valores e formas aceitas, aceita as regras e comenta (UC25, CA237); rota `GET /formas-pagamento/aceitas` e campo `devolucao`.
- Documento 1.77: Sprint 12, P9.
- S12 P10 (#102): o cliente pede alteração (personalizador ou texto), retira, confirma ou recusa a proposta com antes e depois e cancela com motivo; `itensPropostos` na solicitação; BUG30 registrado.
- Documento 1.78: Sprint 12, P10.

## marco-2026-12-25 · Sprint 4, Pedidos

- S4 · P7 (#26): servidor das fotos: envio privado, cópia sem localização, link temporário, acesso só do dono e recusa de foto abaixo de 200 dpi no envio.
- S4 · P6 (#24, #25): servidor da conta do cliente e dos avisos: cadastro pelo Keycloak, cliente só nos próprios pedidos e e-mails enviados pela fila com novas tentativas.
- S4 · P5 (#23): servidor de alteração e cancelamento: solicitações com uma aberta por vez, novo preço só depois da confirmação, cancelamento que cancela as cobranças, e comentários.
- S4 · P4 (#21, #22): servidor do envio e da avaliação: configurações da papelaria, resumo com sinal, envio com conferência, devolução com comentário e aceite que grava o consumo e cria as cobranças, sem duplicar.
- S4 · P3a (#19): personalizador no sistema: opções do catálogo, preço com desconto, incompatibilidades e o 3D do caderno.
- S4 · P2 (#18): pedido lançado pelo papeleiro: lista de pedidos, rascunho com itens e preço calculado pelo sistema, e apagar só rascunho.
- S4 · P1 (#17): tabelas do pedido e regras no servidor: situações permitidas, preço calculado pelo sistema (com desconto em opção, nunca negativo) e cópia congelada das escolhas.
- Documento 1.29: Sprint 3 encerrada; início da Sprint 4.
- Documento 1.30: S4 · P1.
- Documento 1.31: S4 · P2.
- Documento 1.32: S4 · P3a.
- Documento 1.33: S4 · P4.
- Documento 1.34: S4 · P5.
- Documento 1.35: S4 · P6.
- Documento 1.36: S4 · P7.

## marco-2026-12-24 · Sprint 3, Cadastros

- S3 · P8, parte 1 (#7): telas de clientes e fornecedores, no celular e no computador; menu conforme o papel. Trocar os fornecedores de um insumo passa a exigir a versão. Documento 1.27.
- S3 · P8, parte 2 (#7): telas de insumos, modelos e ficha técnica; cadastro dos papéis do miolo e consulta de fontes; a sessão se renova sozinha. Documento 1.28.
- S3 · P1 (#1): tabelas de clientes, fornecedores, insumos e fornecedores de cada insumo, com testes do banco; textos obrigatórios não aceitam só espaços, contato e CPF vazios são recusados (CPF só com 11 números). Documento 1.20: plano da S3 (CA48 a CA82, RN53 a RN55).
- S3 · P2 (#1): tabelas do catálogo de modelos e da ficha técnica, com testes do banco.
- S3 · P3 (#2): API de clientes (listar, buscar, cadastrar, editar com controle de versão e excluir sem apagar), molde dos cadastros.
- S3 · P4 (#3): API de fornecedores, no molde dos cadastros.
- S3 · P5 (#4): API de insumos, com a lista de fornecedores de cada insumo e o principal.
- S3 · P6 (#5): API de modelos do catálogo, com partes, opções, áreas, combinações proibidas e dependências; a lista pública mostra só os publicados. Pedidos malformados, itens vazios em listas e páginas fora do alcance deixam de dar erro interno em todos os cadastros. Documento 1.25.
- S3 · P7 (#6): API de ficha técnica, com versões, uma vigente por modelo e a fórmula do corte do elástico igual à do protótipo. Testes do servidor mais rápidos, com um banco modelo. Documento 1.26.

## 2026-12-20 · Processo de sprints
- Uma sprint por módulo, com Scrum e quadro Kanban no GitHub: milestones S3 a S11, etiquetas `modulo:*` e `tipo:*`, modelos de issue e de pull request, este registro de mudanças e as tarefas da S3 (#1 a #7). Documento 1.19.

## 2026-12-20 · S2 · Base técnica
- Base do sistema em `07-sistema/`: API em ASP.NET Core (.NET 10), migração do módulo 1, login pelo Keycloak, `GET /api/v1/eu`, front em React, docker-compose e GitHub Actions. Documento 1.18.
- Auditoria protegida também contra `TRUNCATE`.

## 2026-12-20 · Modelagem dos módulos 1 a 4
- Pilha definida (1.14), módulos do ERP e ordem (1.15), modelagem (1.16) e regras de sinal, cancelamento, retenção e ligação de contas (1.17). Marco `marco-2026-12-20`.

## 2026-12-18 · S1 · Protótipo e validação
- Protótipo do caderno wire-o em 3D aprovado pela papelaria. Marco `marco-2026-12-18`.
- S8 P2 (#66): saída, perda, sobra (com chave de idempotência) e estorno de movimento no servidor; o saldo não fica negativo e o banco exige motivo na saída manual e o movimento de origem no estorno.
- Documento 1.55: Sprint 8, P2.
- S8 P3 (#67): inventário no servidor (`POST` e `GET /api/v1/estoque/inventarios`): a contagem ajusta só as diferenças e é recusada inteira (409) se o saldo mudou. Sprint 8 concluída no servidor.
- Documento 1.56: Sprint 8, P3.
- S9 P1 (#71): textos da capa guardados e conferidos no servidor (`PUT /api/v1/pedidos/{id}/itens`): área segura, limites, fontes e cores; sem a lista os textos ficam, e lista vazia apaga. Sem mudança de tabela.
- Documento 1.57: Sprint 9, P1.
- S9 P2 (#72): fila de produção (`GET /api/v1/producao`) e prioridade manual (`PATCH /api/v1/pedidos/{id}/prioridade`), só para o papeleiro. A migração `Producao` já traz o modelo da sprint (prioridade, índice da fila e `item_id` da baixa).
- Documento 1.58: Sprint 9, P2.
- S9 P3 (#73): ao iniciar a produção, baixa dos insumos (uma saída por item e insumo, ao custo atual) na mesma transação, com alertas de saldo negativo e item sem consumo; o pedido baixado sai da lista de compras. Sem migração. Pedidos já em produção ou prontos na implantação se acertam por inventário.
- Documento 1.59: Sprint 9, P3.
- S9 P4 (#74): ficha de produção em PDF (`POST /api/v1/pedidos/{id}/ficha`, só papeleiro), com QuestPDF 2026.9.2 (licença Community); gerada na hora e não guardada. Sprint 9 concluída no servidor.
- Documento 1.60: Sprint 9, P4.
- S10 P1 (#79): contas a pagar e despesas no servidor: categorias, despesas parceladas, edição e cancelamento, conta gerada pela compra recebida; compra cancelada deixa a conta sem pagamento com o valor recebido (nada recebido, cancela). A migração já cria pagamento e lançamento de caixa. Etapa 9 iniciada.
- Documento 1.61: Sprint 10, P1.
- S10 P2 (#80): pagamento (total ou parcial, com chave de idempotência) e estorno das contas a pagar no servidor. A conta traz os pagamentos. Sem pagamento ativo, volta a aceitar edição e cancelamento. Sem migração nova.
- Documento 1.62: Sprint 10, P2.
- S10 P3 (#81): caixa calculado na hora (recebimentos, devoluções, pagamentos e lançamentos avulsos), lançamento e estorno avulso idempotentes e fluxo previsto por dia. SQL pelo EF Core, sem Dapper e sem migração. Sprint 10 concluída no servidor com P1 a P3; a taxa do cartão (P4) segue no Backlog.
- Documento 1.63: Sprint 10, P3.
- S11 P1 (#86): painel no servidor (`GET /api/v1/painel`, blocos por papel), reaproveitando os cálculos dos módulos; índice `conta_receber(pedido_id)` (migração `Painel`). Etapa 10 iniciada.
- Documento 1.64: Sprint 11, P1.
- S11 P2 (#87): relatório de vendas, custo e margem no servidor (`GET /api/v1/relatorios/vendas`, por dia, semana, mês ou modelo), com a mesma conta de vendas do painel.
- Documento 1.65: Sprint 11, P2.
- S12 P11 (#103): tela Minha conta (cópia, exclusão e política de privacidade), `GET /api/v1/eu/dados`, `GET /api/v1/papelaria/privacidade`, coluna `texto_privacidade` e correção do BUG01 (409 no e-mail já usado).
- Documento 1.79: Sprint 12, P11.
- S12 P12 (#104): telas Pedidos e Avaliar pedido da equipe (filtros, 3D, qualidade das fotos, aceitar, devolver, cancelar, comentários e envio do rascunho de balcão ou WhatsApp) e `de`/`ate` em `GET /api/v1/pedidos`.
- Documento 1.80: Sprint 12, P12.
- S12 P13 (#105): avaliação da solicitação de alteração pela papelaria, `itens` na solicitação e na resposta (migração `ItensDaSolicitacao`), antes e depois para o cliente e correção do BUG30.
- Documento 1.81: Sprint 12, P13.
- S12 P14 (#106): tela Produção do papeleiro (fila, prioridade, ficha, situação) e remarcação da entrega (`PATCH /api/v1/pedidos/{id}/entrega-prevista`), com aviso por e-mail e vencimento do saldo atualizado.
- Documento 1.82: Sprint 12, P14.
- S12 P15 (#107): telas de cobranças e recebimentos na web (`/cobrancas`), para papeleiro e financeiro: em aberto, recebimento com forma e parcelas, estorno e devolução.
- Documento 1.83: Sprint 12, P15.
- S12 P16 (#108): telas de compras na web (`/compras`) para papeleiro e estoque (o que comprar, montar, enviar, texto para o WhatsApp, receber e "compra já recebida") e quantidade por embalagem no insumo.
- Documento 1.84: Sprint 12, P16.
- S12 P17 (#109): telas de estoque na web (`/estoque`, `/estoque/:id` e `/estoque/contagem`) para papeleiro e estoque: saldo, extrato, saída, perda, sobra, estorno e contagem guardada no aparelho.
- Documento 1.85: Sprint 12, P17.
- S12 P18 (#110): telas de contas a pagar na web (`/contas-pagar` e `/contas-pagar/categorias`) para papeleiro e financeiro: lista, despesa com parcelas, pagamento, estorno, cancelamento e categorias.
- Documento 1.86: Sprint 12, P18.
- S12 P18b (#132): na web, editar a conta a pagar sem pagamento e renomear, desativar ou reativar a categoria de despesa.
- Documento 1.87: Sprint 12, P18b.
- S12 P19 (#111): na web, caixa do mês por semana, lançamento avulso e estorno, e fluxo previsto.
- Documento 1.88: Sprint 12, P19.
- S12 P20 (#112): painel como início de papeleiro, financeiro e estoque, cada número levando à lista filtrada; `recorte` em `GET /api/v1/pedidos`.
- Documento 1.89: Sprint 12, P20.
- S12 P21 (#113): na web, relatórios de vendas, pedidos e consumo com período e CSV, e link do painel para o relatório de vendas do mês.
- Documento 1.90: Sprint 12, P21.
- S12 P22 (#114): na web, usuários e auditoria (admin), fila de pedidos de dados e cópia e anonimização no cadastro do cliente; filtros `usuarioId` e `acao` em `GET /api/v1/auditoria`; `admin.dev` no realm de desenvolvimento. Front concluído.
- Documento 1.91: Sprint 12, P22.
- PB19 (#140), BUG25: suíte .NET com um PostgreSQL por execução e classes em paralelo (4), de 24 min 8 s para 17 min 56 s no local; `painel_volume` na categoria Desempenho, com 20 amostras, mediana e p95 impressos, num passo próprio do CI.
- Documento 1.92: correção do BUG25.
- PB01 (#142), BUG02: o filtro de log redige também os escopos (`BeginScope`), no `ToString()` e nos valores dos pares, só quando algum destino os lê; testes em `LogSemDadoPessoalTestes.cs`.
- Documento 1.93: correção do BUG02.
- PB15 (#143), BUG32 e BUG19: `PATCH /contas-pagar/{id}` responde 422 em `fornecedorId` quando a conta de compra recebe outro fornecedor ou nenhum; `situacao` e `vencida` descritas no OpenAPI (`vencida` no filtro é atalho para aberta ou parcial vencida, pela recomendação, com a dúvida 26 sem resposta); `esquema.d.ts` só muda nos comentários.
- Documento 1.94: correção do BUG32 e do BUG19.
- PB25 (#145), BUG35: `PagarTestes` com relógio fixo em 20/01/2027, como `CaixaTestes` e `PainelTestes`, e `pagamento_parcial_e_total` confere que a conta com `Vence` não está vencida; só testes (correção preventiva, a falha não se reproduzia).
- Documento 1.95: correção do BUG35.
- PB08 (#147), BUG10: a compra recebida gera uma conta por prazo da condição do fornecedor (`ContaPagar.Prazos`, "30/60" dá duas, centavos na última); no cancelamento, as parcelas sem pagamento são cortadas da última para a primeira (Proposto, dúvida 27); dica do campo em Fornecedores. Sem mudança de banco nem contrato.
- Documento 1.96: correção do BUG10.
- PB21 (#150), BUG28: coluna `item_opcao.valor` (jsonb, nula, sem CHECK) com a cópia da aparência da opção; a API devolve `valor` nas escolhas e `medidas`/`espessuraFolhaMm` da cópia no item; a prévia 3D do pedido usa a cópia (`doPedido.ts`). Pedidos antigos sem preenchimento, com aviso (Proposto, dúvida 28); áreas e fontes fora da cópia (Proposto, dúvida 29). Migração `20270102120000_AparenciaDaOpcaoNoItem`.
- Documento 1.97: correção do BUG28.
- PB03 (#151), BUG04: migração `FuncaoDaAnonimizacao` com o papel `maunz_anonimizacao` (sem login) e a função `anonimizar_textos_protegidos` (`SECURITY DEFINER`, só para cliente já anonimizado); os quatro gatilhos liberam a limpeza só para esse papel, sem a variável `maunz.anonimizacao`. Proposto, dúvida 30 da planilha: a API ainda conecta como superusuário.
- Documento 1.98: correção do BUG04 e confirmações do usuário de 02/01/2027 (EF Core sem Dapper, QuestPDF Community, ADR S12-1, tema, RF63, questão 37, Pix, contrato de vencida, fotos de crianças e cópia às 3 h) passadas a Definido.
- PB02 (#155), BUG03: migração `20270102200000_ObjetoApagado` com `arquivo.objeto_apagado_em` (CHECK e índice parcial das pendentes; fotos já apagadas nascem confirmadas). `ExclusaoDeFotos` registra a exclusão e a auditoria no banco, depois apaga as duas chaves e confirma; falha do armazenamento grava `erro_exclusao` e repete na rodada seguinte. As pendentes saem mesmo sem prazo e com a simulação ligada (RN114).
- Documento 1.99: correção do BUG03.

# Defeitos conhecidos do Maunz

Lista para corrigir ao final do desenvolvimento, um por um. Cada defeito tem um código permanente (`BUG01`, `BUG02`...): um item novo recebe o próximo número, e um item corrigido continua na lista, com a data e o commit em que foi corrigido. Fontes: relatórios do QA e do arquiteto em cada pacote, e o registro em `andamento.md`.

**Como corrigir cada um:** abrir uma *issue* `tipo:bug` com o código no título, escrever primeiro o teste que reproduz o defeito (ele deve falhar), corrigir, rodar a suíte inteira e registrar no `CHANGELOG.md` e numa nova versão do documento.

**Quando (Definido pelo usuário em 01/01/2027):** logo depois do último pacote da sprint de front (S12 P22), um defeito de cada vez: uma *issue*, uma branch, um PR e a validação do QA por defeito, na ordem de prioridade (alta, média, baixa). **Atualizado pelo usuário em 01/01/2027:** ao fim do front, primeiro entregar uma estimativa de tempo das correções; as correções só começam depois que o usuário permitir. **Regras da correção (Definido pelo usuário em 02/01/2027):** (1) modelos dos subagentes: arquiteto no Opus, dev e QA no Sonnet; (2) defeitos que mexem no mesmo arquivo entram juntos, numa issue, numa branch e num PR só (a lista dos grupos fica em `estimativa-bugs.md`). (3) **Fluxo por pacote:** 1. arquiteto (Opus) confirma cada defeito no código e entrega a ficha de correção: como reproduzir (passos ou chamada exata, esperado x atual), causa raiz (arquivo e linha), correção mínima (o que mudar e o que não mexer), testes (nomes e o que provam: um reproduz a falha, outro protege o caso certo), impacto (RN, telas, contrato, dados, risco) e decisão pendente (se houver, o pacote para e a dúvida vai ao usuário ou à papelaria); 2. QA (Sonnet) escreve os testes da ficha e confirma que falham no código atual; 3. dev (Sonnet) corrige seguindo a ficha, com a menor mudança, até os testes passarem; se achar a ficha errada, para e avisa; 4. QA roda a suíte do que foi tocado (servidor, web, navegador) e refaz a reprodução; 5. arquiteto confere se o diff bate com a ficha, marca o defeito como corrigido em `bugs.md`, atualiza o documento (RN/CA se mudarem), versão e CHANGELOG; 6. sessão principal faz commit, PR com `Closes #n`, merge com CI verde e limpeza do Docker, e segue ao próximo pacote. (4) **Dúvidas não param a fila (usuário, 02/01/2027):** se um pacote tiver dúvida ou decisão pendente, anotar em `duvidas.md` e seguir para o próximo pacote, sem esperar; ao final sobram só os pacotes com pendência, que esperam a resposta do usuário ou da papelaria.

**Prioridade**
- **Alta:** dado errado, dado pessoal exposto ou erro 500 que a pessoa encontra no uso normal.
- **Média:** comportamento inconsistente ou falha em situação rara, com contorno.
- **Baixa:** acabamento, desempenho ou processo.

Situação em 02/01/2027: corrigidos o BUG01, o BUG02, o BUG03, o BUG04, o BUG10, o BUG19, o BUG24, o BUG25, o BUG28, o BUG30, o BUG32 e o BUG35; os demais continuam abertos.

## Resumo

| Código | Prioridade | Módulo | Defeito |
|---|---|---|---|
| BUG01 | Alta | Usuários | Dois logins com o mesmo e-mail dão erro 500 (corrigido no S12 P11, commit 6da84db) |
| BUG02 | Alta | Segurança | O filtro de log não redige os escopos (`BeginScope`) (corrigido em 02/01/2027, PB01, #142) |
| BUG03 | Média | Arquivos | A rotina apaga a foto do armazenamento antes de gravar no banco |
| BUG04 | Média | Privacidade | Qualquer código na mesma transação pode ligar `maunz.anonimizacao` |
| BUG05 | Média | Pedidos | Repetir a mudança para "Em produção" não confere a versão |
| BUG06 | Média | Caixa | O estorno de lançamento muda o saldo de um mês já conferido |
| BUG07 | Média | Relatórios | O estorno de uma perda muda o consumo de um período já visto |
| BUG08 | Média | Relatórios | O custo das vendas perde frações de centavo |
| BUG09 | Média | Relatórios | O percentual no prazo ignora o pedido atrasado ainda não entregue |
| BUG10 | Média | Contas a pagar | A condição "30/60" gera uma conta só, a 30 dias (corrigido em 02/01/2027, PB08, #147) |
| BUG11 | Média | Estoque, Caixa | A repetição com a mesma `Idempotency-Key` devolve 201 de novo |
| BUG12 | Média | Cópias | A cópia do armazenamento passa inteira pelo `/tmp` do contêiner |
| BUG13 | Média | Cópias | A restauração exige passos manuais e, se falha no meio, limpeza à mão |
| BUG14 | Média | Pedidos | Não há caminho para o cliente que desiste com o pedido em produção |
| BUG15 | Baixa | Estoque | O extrato de insumo sem papelaria cadastrada dava erro 500 |
| BUG16 | Baixa | Usuários | A paginação de `/usuarios` ajusta valores fora da faixa em silêncio |
| BUG17 | Baixa | Estoque | O erro 503 está declarado na rota de movimento, mas nunca acontece |
| BUG18 | Baixa | Compras | `/compras/necessidades` mostra o estoque mínimo sem `incluirMinimo` |
| BUG19 | Baixa | Contas a pagar | "Vencida" não é um valor de `situacao` (corrigido em 02/01/2027, PB15, #143) |
| BUG20 | Baixa | Caixa | O lançamento estornado some da API e o motivo fica só no banco |
| BUG21 | Baixa | Privacidade | O Down da migração Anonimização deixa o CHECK como NOT VALID |
| BUG22 | Baixa | Privacidade | A foto enviada pela equipe e ainda sem pedido entra na cópia da conta da equipe |
| BUG23 | Baixa | Pedidos | Pedido sem linha no histórico nunca recebe lembrete |
| BUG24 | Baixa | Processo | Os tipos gerados da web trazem a rota de teste `/teste/papeleiro` (corrigido) |
| BUG25 | Baixa | Processo | `painel_volume` depende da máquina, e a suíte leva cerca de 55 min no WSL (corrigido em 02/01/2027, PB19, #140) |
| BUG26 | Baixa | Usuários | A API aceita apagar os termos já salvos (só a tela recusa) |
| BUG27 | Baixa | Privacidade | `GET /papelaria/fotos` dá 500 sem papelaria cadastrada |
| BUG28 | Média | Pedidos | O 3D de um pedido antigo muda quando o cadastro da opção muda (corrigido em 02/01/2027, PB21, #150) |
| BUG29 | Média | Receber | O cliente aceita termos vazios |
| BUG34 | Baixa | Servidor | Auditoria e pedidos dão 500 sem a papelaria cadastrada |
| BUG33 | Baixa | Web | Data de hoje da tela no fuso do aparelho, não no da papelaria |
| BUG32 | Média | Servidor | Servidor deixa trocar o fornecedor de uma conta de compra (corrigido em 02/01/2027, PB15, #143) |
| BUG31 | Baixa | Processo | `textos.spec` falha no ambiente local depois da suíte inteira |
| BUG30 | Alta | Pedidos | A alteração aceita não muda os itens nem a ficha (corrigido no S12 P13, commit 3f3ceffrar) |
| BUG35 | Baixa | Processo | Testes de contas a pagar com data fixa que vai vencer (prazo: 31/01/2027) |

---

## Alta

### BUG01 · Dois logins com o mesmo e-mail dão erro 500

- **Onde:** `07-sistema/servidor/Maunz.Api/Modulos/Usuarios/Aplicacao/ProvisionadorDeUsuario.cs` (`SincronizarAsync`); o índice único de e-mail fica em `Infra/Banco/MaunzDbContext.cs`.
- **Achado:** pelo dev, no S6 P1.
- **Sintoma:** uma pessoa entra com uma conta do Keycloak, e depois outra conta, com outro `sub` e o mesmo e-mail, entra também. A segunda entrada dá erro 500 e não abre o sistema.
- **Causa provável:** o provisionador procura o usuário pelo `sub`; não acha, tenta criar outro com o mesmo e-mail, e o índice único do banco recusa. A exceção não é tratada.
- **Visto de novo em 31/12/2026** no ambiente de dev, depois de reimportar o realm do Keycloak: os usuários de dev ganharam `sub` novo e os e2e caíram com 500 no `usuario_email_unico`. Contornado com um UPDATE de `keycloak_sub` no banco de dev. A correção está prevista no S12 P11.
- **Como reproduzir:** criar duas contas no realm de dev com o mesmo e-mail (por exemplo, uma pelo Google e outra por senha) e entrar com as duas.
- **Impacto:** a segunda conta fica sem acesso e sem explicação. Acontece de verdade quando o cliente troca a forma de entrar.
- **Correção recomendada:** decidir com a papelaria entre duas saídas.
  - Vincular o novo `sub` ao usuário existente, mas só se o e-mail vier verificado (`email_verified`).
  - Ou responder 409 com uma mensagem clara ("Já existe uma conta com este e-mail; entre pela forma que usou antes").

  Nas duas, capturar a violação do índice único em vez de deixar virar 500.
- **Teste a acrescentar:** `mesmo_email_outro_sub_nao_da_500`.
- **Corrigido em 01/01/2027, S12 P11 (commit 3f3ceff):** o e-mail de outra conta responde 409 com a explicação, sem vincular; teste `mesmo_email_outro_sub_nao_da_500`. Se a conta antiga não existir mais no Keycloak, o vínculo continua exigindo acerto no banco.

### BUG02 · O filtro de log não redige os escopos

- **Onde:** `07-sistema/servidor/Maunz.Api/Infra/Seguranca/LogSemDadoPessoal.cs`, classe `Filtro`, linha 42: o `BeginScope` repassa o estado sem redigir.
- **Achado:** pelo QA, no S6 P4.
- **Sintoma:** as mensagens de log têm e-mail, CPF e telefone redigidos. Mas o que entra num escopo (`logger.BeginScope(new { Email = ... })`, ou escopos do próprio ASP.NET com dados da requisição) sai como veio.
- **Impacto:** dado pessoal pode chegar ao log, o que contraria a LGPD e a regra de logs sem dado pessoal. Hoje o código não põe dado pessoal em escopo, mas nada impede.
- **Correção recomendada:** no `BeginScope`, envolver o estado num objeto que aplique a mesma redação ao formatar (`ToString` e pares chave/valor). Conferir também os escopos do ASP.NET (`RequestPath` com e-mail na consulta).
- **Teste a acrescentar:** `escopo_com_email_sai_redigido`.
- **Corrigido em 02/01/2027, PB01 (#142):** o `BeginScope` do filtro passa a envolver o estado em `EscopoRedigido`, que redige o `ToString()` e os valores dos pares chave/valor (as chaves e os valores sem dado pessoal seguem como vieram), só quando algum destino lê o escopo. Testes novos em `LogSemDadoPessoalTestes.cs`: `escopo_com_email_sai_redigido` e `escopo_sem_dado_pessoal_segue_igual`. Suíte: 703 testes, 0 falhas. `IncludeScopes` continua desligado; conferir de novo quando entrar o OpenTelemetry.

## Média

### BUG03 · A rotina apaga a foto do armazenamento antes de gravar no banco

- **Onde:** `07-sistema/servidor/Maunz.Api/Modulos/Arquivos/Aplicacao/ExclusaoDiaria.cs`.
- **Achado:** pelo QA, no S6 P1.
- **Sintoma:** a rotina diária apaga o objeto no MinIO e só depois marca a foto como apagada no banco. Se o banco falhar entre os dois passos, a foto continua "viva" no banco, sem o arquivo, até a rodada seguinte. Nesse intervalo, a tela mostra uma imagem quebrada. A falha vai só para o log, sem preencher `erro_exclusao`.
- **Impacto:** imagem quebrada por até um dia, e a falha não aparece para ninguém.
- **Correção recomendada:** inverter a ordem. Primeiro marcar no banco como "apagando", depois apagar o objeto, depois confirmar. Se o armazenamento falhar, gravar `erro_exclusao` e tentar de novo na rodada seguinte. A tela trata "apagando" como apagada.
- **Testes a acrescentar:** `falha_do_banco_apos_apagar_nao_deixa_foto_viva`, `rotina_pula_foto_sendo_anexada` e um teste do agendamento da `ExclusaoDiaria`.
- **Situação:** corrigido em 02/01/2027, no PB02 (#155). O defeito estava em `ExclusaoDeFotos.cs`, não na `ExclusaoDiaria.cs`, que só agenda. A migração `ObjetoApagado` cria `arquivo.objeto_apagado_em`, com `CHECK` e índice das pendentes. A rotina primeiro registra no banco (`excluido_em` e auditoria), depois apaga as duas chaves e, por fim, confirma. Se o armazenamento falhar, grava `erro_exclusao` e tenta de novo na rodada seguinte. As pendentes saem mesmo sem prazo e com a simulação ligada (RN114). UC16 e CA259. Testes `falha_do_banco_apos_apagar_nao_deixa_foto_viva`, `falha_do_armazenamento_deixa_pendente_e_repete`, `pendente_sem_erro_e_apagado_na_rodada_seguinte`, `pendente_sai_sem_prazo_e_na_simulacao`, `migracao_objeto_apagado_preenche_e_reverte`, `exclusao_diaria_roda_ao_subir` e dois casos no `testa-banco.mjs`. Ficha em `fichas/PB02.md`.

### BUG04 · Qualquer código na mesma transação pode ligar `maunz.anonimizacao`

- **Onde:** `07-sistema/servidor/Maunz.Api/Modulos/Privacidade/Aplicacao/Anonimizacao.cs`, linhas 140 e 154 (`SET LOCAL maunz.anonimizacao`), e os gatilhos da migração `Anonimizacao`, que liberam a alteração quando a variável está ligada.
- **Achado:** pelo QA, no S6 P3.
- **Sintoma:** o gatilho que protege os dados do cliente confia numa variável de sessão. Qualquer SQL na mesma conexão pode ligá-la e contornar a proteção.
- **Impacto:** baixo hoje, porque só a anonimização liga a variável. Mas a proteção depende de disciplina, não do banco.
- **Correção recomendada:** mover a anonimização para uma função `SECURITY DEFINER` no banco, dona de um papel próprio, e fazer o gatilho aceitar a alteração só quando ela vem dessa função (`current_user`, ou um papel dedicado). A API passa a chamar a função em vez de ligar a variável.
- **Teste a acrescentar:** `ligar_variavel_fora_da_funcao_nao_libera`.
- **Situação:** corrigido em 02/01/2027, no PB03 (#151): a migração `FuncaoDaAnonimizacao` cria o papel `maunz_anonimizacao` (sem login) e a função `anonimizar_textos_protegidos`, `SECURITY DEFINER`, dona desse papel, que só limpa os textos de cliente já anonimizado. Os quatro gatilhos liberam a limpeza só com `current_user = 'maunz_anonimizacao'`; a variável saiu (RN74, CA258). Testes `ligar_variavel_fora_da_funcao_nao_libera`, `funcao_recusa_cliente_nao_anonimizado` e dois casos no `testa-banco.mjs`. Fica **Proposto**, na dúvida 30 da planilha: a API conecta como superusuário e dono das tabelas, e um superusuário ainda pode assumir o papel ou desligar gatilhos; fechar esse caminho exige um papel da API sem superusuário, separado do das migrações. Ficha em `fichas/PB03.md`.

### BUG05 · Repetir a mudança para "Em produção" não confere a versão

- **Onde:** `07-sistema/servidor/Maunz.Api/Modulos/Pedidos/Entrega/PedidoFluxoRotas.cs`, `MudarSituacao`: quando o pedido já está na situação pedida, a rota responde antes de conferir o `If-Match`.
- **Achado:** pelo QA, no S9 P3; o comportamento vem da S5.
- **Sintoma:** um pedido de mudança repetido com versão antiga recebe 200 em vez de 409.
- **Impacto:** pequeno, porque a repetição não grava nada. Mas uma tela com dado velho não fica sabendo que está desatualizada.
- **Correção recomendada:** conferir a versão antes da saída de repetição, ou decidir e documentar que a repetição é idempotente sem versão. A decisão vale também para as outras situações.
- **Teste a acrescentar:** `repetir_situacao_com_versao_antiga_409` (ou o contrário, se a decisão for manter).

### BUG06 · O estorno de lançamento muda o saldo de um mês já conferido

- **Onde:** `07-sistema/servidor/Maunz.Api/Modulos/Pagar/Entrega/CaixaRotas.cs`: o estorno herda a data do lançamento original.
- **Achado:** pelo arquiteto, no S10 P3.
- **Sintoma:** a papelaria confere o caixa de novembro em dezembro e estorna um aporte de novembro. O saldo de novembro muda depois de conferido.
- **Impacto:** o caixa de um mês fechado deixa de bater com o banco.
- **Correção recomendada:** o estorno leva a data do dia em que é feito, e o caixa mostra o estorno no mês corrente com a referência ao original. Se houver fechamento de mês, bloquear lançamentos e estornos com data num mês fechado. Decidir com a papelaria.
- **Testes a acrescentar:** `estorno_entra_na_data_do_estorno` e, se houver fechamento, `mes_fechado_recusa_lancamento`.

### BUG07 · O estorno de uma perda muda o consumo de um período já visto

- **Onde:** `07-sistema/servidor/Maunz.Api/Modulos/Relatorios/Entrega/ConsumoRotas.cs`: o filtro por `EstornaId` tira a perda estornada do período original.
- **Achado:** pelo arquiteto e pelo QA, no S11 P3.
- **Sintoma:** o relatório de consumo de um mês muda quando uma perda daquele mês é estornada depois.
- **Impacto:** é o mesmo problema do BUG06; os relatórios de meses passados não ficam estáveis.
- **Correção recomendada:** a mesma regra do BUG06. O estorno entra no período em que foi feito, com valor negativo, e o período original fica como estava. Corrigir os dois juntos, com uma só regra.
- **Teste a acrescentar:** `estorno_de_perda_entra_no_periodo_do_estorno`.

### BUG08 · O custo das vendas perde frações de centavo

- **Onde:** `07-sistema/servidor/Maunz.Api/Modulos/Relatorios/Entrega/VendasRotas.cs`: o custo de cada item é arredondado com `Precos.Centavos` antes da soma; `item_consumo.custo_unitario` é numeric(12,4).
- **Achado:** pelo QA, no S11 P2. O arquiteto ratificou o arredondamento por item, para as linhas fecharem com o total.
- **Sintoma:** com muitos itens de custo fracionário, o custo do relatório pode diferir em alguns centavos da soma exata do consumo.
- **Impacto:** a margem fica alguns centavos diferente da conta feita à mão.
- **Correção recomendada:** somar sem arredondar e arredondar só cada linha da resposta e o total. Ajustar a diferença de arredondamento na última linha, como já se faz nas parcelas.
- **Teste a acrescentar:** `custo_fracionario_soma_exata`.

### BUG09 · O percentual no prazo ignora o pedido atrasado ainda não entregue

- **Onde:** `07-sistema/servidor/Maunz.Api/Modulos/Relatorios/Entrega/PedidosDoPeriodoRotas.cs`.
- **Achado:** pelo arquiteto, no S11 P3.
- **Sintoma:** o percentual no prazo conta só os pedidos entregues. Um pedido com a entrega prevista já vencida e ainda não entregue não entra na conta.
- **Impacto:** o indicador tende a parecer melhor do que é. Os atrasados só aparecem no painel.
- **Correção recomendada:** contar como fora do prazo também o pedido não entregue cuja entrega prevista já passou, ou mostrar esse número ao lado do percentual. O prazo continua medido contra a entrega prevista vigente (Definido pelo usuário em 31/12/2026).
- **Teste a acrescentar:** `atrasado_nao_entregue_conta_fora_do_prazo`.

### BUG10 · A condição "30/60" gera uma conta só, a 30 dias

- **Onde:** `07-sistema/servidor/Maunz.Api/Modulos/Pagar/Aplicacao/ContasDeCompra.cs`: o vencimento usa só o primeiro prazo da condição do fornecedor.
- **Achado:** pelo arquiteto, no S10 P1.
- **Sintoma:** uma compra com condição "30/60" gera uma conta com o valor inteiro a 30 dias. Para dividir, é preciso cancelar a conta e lançar as parcelas à mão, e elas perdem o vínculo com a compra, porque o POST de contas não aceita `compraId`.
- **Impacto:** retrabalho manual em toda compra parcelada.
- **Correção recomendada:** gerar uma parcela por prazo da condição, com os centavos na última, todas ligadas à compra. O único `(compra_id, parcela)` já permite isso.
- **Teste a acrescentar:** `condicao_30_60_gera_duas_parcelas`.
- **Situação:** corrigido em 02/01/2027, no PB08 (#147): `ContaPagar.Prazos` lê a lista crescente de prazos e `ContasDeCompra.GerarAsync` gera uma conta por prazo (RN90, CA256). No cancelamento, as parcelas sem pagamento são cortadas da última para a primeira: é **Proposto** e está na dúvida 27 da planilha. Limite aceito: texto como "dia 10/12" vira duas parcelas, de 10 e 12 dias (antes virava uma, a 10 dias); a conta pode ser editada. Testes `condicao_30_60_gera_duas_parcelas`, `compra_30_60_parcial_cancelada_corta_da_ultima` e `prazos_da_condicao`. Ficha em `fichas/PB08.md`.

### BUG11 · A repetição com a mesma `Idempotency-Key` devolve 201 de novo

- **Onde:** rota de movimento de estoque (`Modulos/Estoque/Entrega/MovimentoRotas.cs`) e lançamento de caixa (`Modulos/Pagar/Entrega/CaixaRotas.cs`).
- **Achado:** pelo QA, no S8 P2 e no S10 P3.
- **Sintoma:** a segunda chamada com a mesma chave não grava de novo, que é o certo, mas responde 201 Created como se tivesse criado.
- **Impacto:** cada módulo responde a repetição de um jeito, e o front não sabe se criou ou se repetiu.
- **Correção recomendada:** escolher uma regra para todo o sistema e aplicar em todas as rotas com `Idempotency-Key`: a repetição devolve 200 com o mesmo corpo, ou 201 com o mesmo corpo e um cabeçalho `Idempotent-Replay: true`. Hoje o Receber e o Pagar têm o próprio comportamento; conferir os dois.
- **Teste a acrescentar:** um teste por rota, `repeticao_mesma_chave_mesma_resposta`.

### BUG12 · A cópia do armazenamento passa inteira pelo `/tmp` do contêiner

- **Onde:** `07-sistema/copias/` (scripts da cópia com rclone).
- **Achado:** pelo QA, no S6 P5.
- **Sintoma:** o rclone baixa o bucket inteiro para o `/tmp` do contêiner antes de cifrar e enviar.
- **Impacto:** quando as fotos crescerem, o disco enche e a cópia falha.
- **Correção recomendada:** fazer a cópia em fluxo (rclone com `crypt`, ou `tar | gpg | rclone rcat`), sem arquivo intermediário, ou num volume próprio com limite e aviso. Junto, decidir o lugar das cópias (questão 44): hoje elas ficam na mesma máquina.
- **Teste a acrescentar:** cópia de um bucket maior que o espaço livre do `/tmp` de teste.

### BUG13 · A restauração exige passos manuais e, se falha no meio, limpeza à mão

- **Onde:** `07-sistema/copias/restaurar.sh`.
- **Achado:** pelo QA, no S6 P5.
- **Sintoma:** depois de restaurar, é preciso reaplicar à mão as exclusões e anonimizações feitas depois da cópia. Se a restauração falha no meio, o banco fica parcial e precisa ser limpo à mão.
- **Impacto:** risco de trazer de volta dado pessoal já apagado (LGPD) e de deixar o banco inconsistente numa hora de crise.
- **Correção recomendada:** restaurar num banco novo e trocar só ao fim; reaplicar as exclusões e anonimizações automaticamente a partir da auditoria; documentar o passo a passo no README.
- **Teste a acrescentar:** `restaurar_reaplica_anonimizacao` e um teste de falha no meio que deixa o banco anterior intacto.

### BUG14 · Não há caminho para o cliente que desiste com o pedido em produção

- **Onde:** fluxo de situação do pedido (`PedidoFluxoRotas.cs`): de "Em produção" em diante, o pedido não volta nem se cancela.
- **Achado:** pelo arquiteto, no S9 P3; anotado em `duvidas.md` e ligado à questão 40.
- **Sintoma:** se o cliente desiste depois que a produção começou, o sistema não tem como registrar. Os insumos já foram baixados e o pedido fica parado.
- **Impacto:** pedido parado no painel e nos relatórios, e sinal sem destino (devolve ou fica?).
- **Correção recomendada:** depende da resposta da papelaria à questão 40. Proposta: um cancelamento depois da produção que mantém a baixa dos insumos, registra a decisão sobre o sinal (devolução parcial ou retenção) e tira o pedido do painel.
- **Teste a acrescentar:** `cancelar_em_producao_mantem_baixa`.

## Baixa

### BUG15 · O extrato de insumo sem papelaria cadastrada dava erro 500

- **Onde:** `07-sistema/servidor/Maunz.Api/Modulos/Estoque/Entrega/EstoqueRotas.cs`, rota do extrato (`/{insumoId}/movimentos`).
- **Achado:** pelo QA, no S8 P1.
- **Sintoma:** com o banco sem a linha da papelaria, o extrato dava 500.
- **Situação:** a linha 99 já usa `SingleOrDefaultAsync(...) ?? Papelaria.FusoPadrao`, o que parece ter corrigido o erro. Falta o teste que prove.
- **Correção recomendada:** acrescentar o teste; se passar, marcar como corrigido. Conferir se outras rotas leem o fuso do mesmo jeito.
- **Teste a acrescentar:** `extrato_sem_papelaria_usa_fuso_padrao`.

### BUG16 · A paginação de `/usuarios` ajusta valores fora da faixa em silêncio

- **Onde:** `07-sistema/servidor/Maunz.Api/Modulos/Usuarios/Entrega/AdminRotas.cs`.
- **Achado:** pelo QA, no S6 P4.
- **Sintoma:** `pagina=0` ou `tamanho=1000` são trocados pelo valor mais próximo, sem 422. Em outras rotas, a paginação inválida dá 422.
- **Correção recomendada:** usar a mesma validação de paginação de todas as rotas (`Respostas.cs`) e responder 422.
- **Teste a acrescentar:** `usuarios_paginacao_invalida_422`.

### BUG17 · O erro 503 está declarado na rota de movimento, mas nunca acontece

- **Onde:** `07-sistema/servidor/Maunz.Api/Modulos/Estoque/Entrega/MovimentoRotas.cs`.
- **Achado:** pelo QA, no S8 P2.
- **Sintoma:** a documentação OpenAPI da rota promete 503, mas nenhum caminho do código o devolve.
- **Correção recomendada:** tirar o 503 da declaração, ou criar o caso real (por exemplo, falha ao ler o armazenamento, se a rota passar a usá-lo).
- **Teste a acrescentar:** nenhum, se o 503 sair; se ficar, um teste que o provoque.

### BUG18 · `/compras/necessidades` mostra o estoque mínimo sem `incluirMinimo`

- **Onde:** `07-sistema/servidor/Maunz.Api/Modulos/Compras/Entrega/CompraRotas.cs`, `Necessidades` (linha 29).
- **Achado:** pelo QA, no S7 P2.
- **Sintoma:** mesmo com `incluirMinimo=false`, a resposta traz o estoque mínimo de cada insumo. A soma está certa; só o campo aparece.
- **Impacto:** a tela pode mostrar um número que não entrou na conta.
- **Correção recomendada:** mandar o mínimo só quando `incluirMinimo=true`, ou deixar o campo e documentar que é só informativo. Decidir na sprint de front.
- **Teste a acrescentar:** `sem_incluir_minimo_nao_soma_nem_mostra`.

### BUG19 · "Vencida" não é um valor de `situacao`

- **Onde:** `07-sistema/servidor/Maunz.Api/Modulos/Pagar/Entrega/ContaPagarRotas.cs` (perto da linha 182).
- **Achado:** pelo QA, no S10 P2.
- **Sintoma:** a resposta traz `situacao` aberta, parcial, paga ou cancelada, mais um campo `vencida: true`. Mas o filtro aceita `?situacao=vencida`, e o plano da sprint lista "vencida" como situação.
- **Correção recomendada:** escolher um contrato só. Proposta: manter `vencida` como campo à parte (uma conta pode estar parcial e vencida) e documentar que o filtro `vencida` é um atalho.
- **Teste a acrescentar:** `filtro_vencida_traz_aberta_e_parcial_vencidas`.
- **Situação:** corrigido em 02/01/2027, no PB15 (#143), pela recomendação do arquiteto (**Proposto**), porque a dúvida 26 da planilha segue sem resposta: `vencida` continua campo à parte, e `?situacao=vencida` ficou documentado no OpenAPI como atalho para aberta ou parcial vencida. Só mudaram textos; testes `openapi_contas_pagar_explica_vencida` e `filtro_vencida_traz_aberta_e_parcial_vencidas`. Se a resposta da dúvida mudar o contrato, a ficha `fichas/PB15.md` lista o que muda. **Confirmado pelo usuário em 02/01/2027** (Definido): o contrato fica como está.

### BUG20 · O lançamento estornado some da API e o motivo fica só no banco

- **Onde:** `07-sistema/servidor/Maunz.Api/Modulos/Pagar/Entrega/CaixaRotas.cs`.
- **Achado:** pelo arquiteto, no S10 P3.
- **Sintoma:** o original e o estorno saem das linhas do caixa, e o motivo do estorno não aparece em nenhuma rota.
- **Impacto:** a papelaria não consegue ver na tela o que foi estornado e por quê.
- **Correção recomendada:** um parâmetro `incluirEstornados=true`, ou uma rota de histórico de lançamentos com o original, o estorno e o motivo. Corrigir junto com o BUG06.
- **Teste a acrescentar:** `estornado_aparece_com_motivo_quando_pedido`.

### BUG21 · O Down da migração Anonimização deixa o CHECK como NOT VALID

- **Onde:** migração `Anonimizacao` (`07-sistema/servidor/Maunz.Api/Infra/Banco/Migracoes/`).
- **Achado:** pelo QA, no S6 P3.
- **Sintoma:** ao desfazer a migração com clientes já anonimizados, o CHECK volta como `NOT VALID`. Um UPDATE futuro numa dessas linhas falharia.
- **Impacto:** só quem desfizer a migração em produção encontra o problema.
- **Correção recomendada:** documentar que o Down não é suportado depois de anonimizar, ou converter as linhas anonimizadas para um formato que passe no CHECK antigo.
- **Teste a acrescentar:** `down_com_cliente_anonimizado`.

### BUG22 · A foto enviada pela equipe e ainda sem pedido entra na cópia da conta da equipe

- **Onde:** `07-sistema/servidor/Maunz.Api/Modulos/Privacidade/Aplicacao/CopiaDosDados.cs`.
- **Achado:** pelo QA, no S6 P2.
- **Sintoma:** uma foto enviada por alguém da equipe e ainda não ligada a um pedido aparece na cópia dos dados dessa pessoa da equipe, porque não há como saber de qual cliente ela é.
- **Correção recomendada:** guardar o pedido ou o cliente já no envio da foto, ou deixar fora da cópia toda foto enviada pela equipe que ainda não esteja ligada a um pedido.
- **Teste a acrescentar:** `foto_da_equipe_sem_pedido_fora_da_copia`.

### BUG23 · Pedido sem linha no histórico nunca recebe lembrete

- **Onde:** rotina de lembretes da S5 P5 (módulo Pedidos ou Receber).
- **Achado:** pelo QA, no S5 P5.
- **Sintoma:** o lembrete parte da última linha do histórico de situação. Um pedido sem nenhuma linha nunca é lembrado.
- **Impacto:** na prática, muito baixo, porque o aceite sempre grava o histórico.
- **Correção recomendada:** usar a data de criação do pedido quando não houver histórico.
- **Teste a acrescentar:** `pedido_sem_historico_recebe_lembrete`.

### BUG24 · Os tipos gerados da web trazem a rota de teste `/teste/papeleiro`

- **Situação:** corrigido em 31/12/2026, no S12 P2: o gerador (`web/gerar-tipos.mjs`) retira as rotas `/teste/` e o CI compara o `esquema.d.ts`.
- **Onde:** `07-sistema/web/src/api/esquema.d.ts`, gerado a partir do OpenAPI dos testes; a rota vem de `Maunz.Api.Testes/Apoio/ApiFactory.cs:60`.
- **Achado:** pelo QA, no S10 P3 e no S11 P1.
- **Sintoma:** cada vez que os tipos são regenerados, entra uma rota que não existe na API real. Foi tirada à mão três vezes.
- **Correção recomendada:** gerar o OpenAPI de uma instância sem as rotas de teste, ou filtrar no gerador as rotas que começam por `/teste/`. Acrescentar ao CI uma conferência de que o `esquema.d.ts` versionado bate com o gerado.
- **Teste a acrescentar:** passo no CI, `esquema_sem_rotas_de_teste`.

### BUG25 · `painel_volume` depende da máquina, e a suíte leva cerca de 55 min no WSL

- **Onde:** `07-sistema/servidor/Maunz.Api.Testes/PainelTestes.cs` (`painel_volume`) e a suíte inteira.
- **Achado:** pelo QA, no S11 P1 e no S11 P3.
- **Sintoma:** na máquina local, a mediana do painel com 5 mil pedidos variou de 207 ms a 1007 ms no mesmo código. O teste falhou localmente e passou no CI. O teste também não imprime a medida, e o p95 do RNF05 não é medido. A suíte de 651 testes leva cerca de 55 min no WSL.
- **Impacto:** falsos alarmes e um ciclo de validação lento.
- **Correção recomendada:**
  - imprimir a mediana e o p95 no teste;
  - medir o p95 do RNF05;
  - separar os testes de desempenho numa categoria própria, rodada no CI;
  - reaproveitar o contêiner do PostgreSQL entre classes de teste (fixture de coleção), para encurtar a suíte.
- **Teste a acrescentar:** nenhum novo; ajustar o existente.
- **Corrigido em 02/01/2027, PB19 (#140):** a causa era a coleção única do xUnit (`BancoColecao`), que punha quase todas as classes em fila. Agora o contêiner é um por execução, cada classe tem o seu `IClassFixture<BancoFixture>` e as classes rodam em paralelo, 4 de cada vez. A suíte caiu de 24 min 8 s para 17 min 56 s (701 testes, 0 falhas, na mesma máquina). O `painel_volume` está na categoria Desempenho, com 3 aquecimentos e 20 amostras: mediana de 215 ms e p95 de 233 a 243 ms, impressos. O CI o roda num passo próprio. Testes novos: `bancos_de_teste_nao_se_misturam` e `bancos_em_paralelo`. **Ressalva:** com o Ryuk desligado, o PostgreSQL dos testes continua ligado ao fim da suíte local; só limpeza, com o comando no README de `07-sistema`.

### BUG26 · A API aceita apagar os termos já salvos

- **Onde:** `07-sistema/servidor/Maunz.Api/Modulos/Usuarios/Entrega/PapelariaRotas.cs` (`PATCH /api/v1/papelaria`), com RN103.
- **Achado:** pelo arquiteto, no S12 P4.
- **Sintoma:** a tela Configurações recusa apagar um texto de termos já salvo. Mas a API aceita `textoTermos` vazio, cria uma versão nova em branco, e o cliente passa a aceitar termos vazios.
- **Impacto:** só quem chamar a API direto, ou outra tela futura, encontra o problema.
- **Correção recomendada:** no PATCH, 422 em `textoTermos` vazio quando já havia texto salvo; sem texto anterior, não criar versão. É a mesma regra da tela (CA230), agora no servidor. Liga-se à questão 34.
- **Teste a acrescentar:** `apagar_termos_salvos_422`.

---

### BUG27 · `GET /papelaria/fotos` dá 500 sem papelaria cadastrada

- **Prioridade:** baixa.
- **Onde:** a rota pública `GET /api/v1/papelaria/fotos` (S12 P7), que usa `SingleAsync`.
- **Achado:** pelo QA, no S12 P7, lendo o código.
- **Sintoma:** numa instalação nova, antes de a papelaria ser cadastrada, a rota devolve 500 em vez de um valor padrão.
- **Impacto:** só numa instalação nova, antes da primeira configuração; o personalizador não mostra o prazo de guarda.
- **Correção recomendada:** `SingleOrDefaultAsync`, devolvendo o prazo padrão quando não houver papelaria, ou 404 tratado na tela.
- **Teste a acrescentar:** `fotos_sem_papelaria_nao_da_500`.

---

### BUG28 · O 3D de um pedido antigo muda quando o cadastro da opção muda

- **Prioridade:** média.
- **Onde:** `web/src/paginas/MeuPedido.tsx` (S12 P9) e a cópia das escolhas na versão do pedido (`item_opcao`).
- **Achado:** pelo arquiteto, no S12 P9.
- **Sintoma:** a versão do pedido copia medidas, papel, áreas e nomes das opções, mas não a aparência (`opcao.valor`), que o cadastro edita no lugar. A prévia 3D do pedido usa o catálogo de agora: mudar a cor de uma opção muda o 3D de um pedido já enviado.
- **Impacto:** fere a RN18 (o pedido mostra o que foi escolhido). O cliente e a equipe podem ver uma capa diferente da pedida.
- **Correção recomendada:** coluna `item_opcao.valor` jsonb, nula nos pedidos antigos (que seguem pelo catálogo, porque o gatilho da versão aceita impede preencher); `valor` em `EscolhaResposta`; `medidas` e `espessuraFolhaMm` da cópia em `ItemResposta`; `Peca3d` monta com isso (áreas e fontes ainda do catálogo). Atualizar `schema.js`.
- **Teste a acrescentar:** `previa_usa_a_copia_da_versao` (xUnit) e um caso no `testa-banco.mjs`.
- **Situação:** corrigido em 02/01/2027, no PB21 (#150): coluna `item_opcao.valor` (jsonb, nula, sem CHECK, cópia fiel de `opcao.valor`, que aceita texto em código próprio da papelaria), gravada na montagem e mantida no `Repetir`; `valor` nas escolhas e `medidas`/`espessuraFolhaMm` da cópia no item da API; a tela monta a prévia com `modeloDoPedido` (`web/src/personalizador/doPedido.ts`). RN18 ampliada e CA257. Na validação, o CHECK de objeto dava 500 com valor em texto e foi retirado. Ficam **Proposto**: pedidos antigos sem preenchimento, com o catálogo de hoje e o aviso "Pedido anterior à cópia da aparência" (dúvida 28 da planilha); áreas de texto e fontes fora da cópia na prévia (dúvida 29). Testes `previa_usa_a_copia_da_versao`, `montagem_copia_a_aparencia_da_opcao`, `envio_copia_valor_que_nao_e_objeto`, `doPedido.test.ts` e três casos no `testa-banco.mjs`. Ficha em `fichas/PB21.md`.

---

### BUG29 · O cliente aceita termos vazios

- **Prioridade:** média.
- **Onde:** `web/src/paginas/MeuPedido.tsx` (S12 P9) e a rota de aceite dos termos; liga-se ao BUG26 e à questão 34.
- **Achado:** pelo arquiteto, no S12 P9.
- **Sintoma:** sem texto de regras cadastrado, a tela ainda mostra "Aceitar as regras" (avisando que não foi cadastrado), e o servidor grava o aceite de um texto vazio.
- **Impacto:** registro de aceite sem conteúdo; sem valor como prova.
- **Correção recomendada:** sem texto vigente, a tela esconde o botão e mostra "A papelaria ainda não publicou as regras"; o servidor responde 422 ao aceite sem versão de texto.
- **Teste a acrescentar:** `aceite_sem_termos_422`.

---

### BUG30 · A alteração aceita não muda os itens nem a ficha de produção

- **Prioridade:** alta.
- **Onde:** `PedidoSolicitacaoRotas.Responder` e `AplicarPropostaAsync`; `web/src/paginas/AlterarItem.tsx` (S12 P10).
- **Achado:** pelo dev, no S12 P10.
- **Sintoma:** a proposta repete os itens atuais, e o antes e depois só difere em preço e prazo. Aceitar, com ou sem proposta, não muda itens nem ficha. A posição dos textos chega só como "mudou".
- **Impacto:** o cliente lê "aceito" e a peça pode ser produzida como antes. Fere a RN07.
- **Correção recomendada (proposta, junto do P13):** `solicitacao.itens` jsonb com `versao_formato` e `itens` opcional na criação; `itens` opcional na resposta, montados como no rascunho; a versão proposta usa esses itens, recalcula preço e consumo (sem repetir o antigo) e sempre espera a confirmação do cliente. Atualizar `schema.js`.
- **Teste a acrescentar:** `proposta_com_itens_novos_muda_ficha_e_consumo` e um caso no `testa-banco.mjs`.
- **Corrigido em 01/01/2027, S12 P13 (commit 3f3ceff):** a solicitação guarda os itens em `solicitacao.itens`, a proposta é montada com eles e o consumo da peça alterada usa a ficha de hoje.

---

### BUG31 · `textos.spec` falha no ambiente local depois da suíte inteira

- **Prioridade:** baixa (processo).
- **Onde:** `07-sistema/web/e2e/textos.spec.ts`, função `preparar()`.
- **Achado:** pelo QA, no S12 P15 e de novo no S12 P16 (duas vezes seguidas).
- **Sintoma:** no projeto computador, `textos_reabrem_iguais` e `sem_status_vazio` abrem `/pedidos/:id/itens/novo` e recebem "Não encontramos este cadastro". No GitHub Actions, com banco novo, passa.
- **Causa provável:** `preparar()` não confere a resposta do POST de cliente/pedido; com o banco de dev cheio, o limite de 30 pedidos por 10 min do papeleiro (429) devolve sem id e o teste segue com `undefined`.
- **Impacto:** só a validação local do QA; gera falso alarme.
- **Correção recomendada:** `preparar()` falhar na hora se o POST não for 201 (e esperar o `Retry-After` no 429), ou usar um usuário de teste próprio para o spec.
- **Visto de novo no S12 P17:** `textos_reabrem_iguais` falhou também rodando sozinho, nos dois projetos (celular e computador).
- **Visto de novo no S12 P18:** os dois testes falham nos dois projetos, mesmo rodando só `textos.spec`, ao procurar "Modelo" em `/pedidos/:id/itens/novo`. A causa pode não ser só o 429: investigar o estado do banco de dev (modelos publicados) na correção.
- **Teste a acrescentar:** rodar a suíte inteira duas vezes seguidas no dev sem falha.

---

### BUG32 · O servidor deixa trocar o fornecedor de uma conta de compra

- **Prioridade:** média.
- **Onde:** `07-sistema/servidor/Maunz.Api/Modulos/Pagar/Entrega/ContaPagarRotas.cs`, rota `Editar` (`PATCH /contas-pagar/{id}`).
- **Achado:** pelo arquiteto, no S12 P18b.
- **Sintoma:** o `PATCH` troca ou apaga o fornecedor de uma conta gerada por uma compra. A tela já não oferece a troca, mas uma chamada direta à API consegue.
- **Causa:** `Editar` não olha `CompraId`.
- **Impacto:** a conta perde o vínculo com o fornecedor da compra; relatórios de compras por fornecedor e o contas a pagar divergem.
- **Correção recomendada:** depois de `ConferirReferenciasAsync`, se `conta.CompraId != null && corpo.FornecedorId != conta.FornecedorId`, responder 422 no campo `fornecedorId` ("O fornecedor é o da compra.").
- **Teste a acrescentar:** em `PagarTestes.cs`, `conta_de_compra_nao_troca_fornecedor` (422) e a mesma edição sem trocar o fornecedor passando.
- **Situação:** corrigido em 02/01/2027, no PB15 (#143): `Editar` responde 422 em `fornecedorId` quando a conta de compra recebe outro fornecedor ou nenhum (RN148, CA255). Testes em `ComprasContaAPagarTestes.cs`: `conta_de_compra_nao_troca_fornecedor` e `conta_de_compra_edita_mantendo_fornecedor`.

---

### BUG33 · A data de hoje da tela vem do fuso do aparelho, não do fuso da papelaria

- **Prioridade:** baixa.
- **Onde:** `07-sistema/web/src/numeros.ts`, função `hoje()` (usa o fuso do navegador); o servidor confere as datas no fuso da papelaria (`Papelaria.cs`, padrão `America/Sao_Paulo`).
- **Achado:** no PR #137 (S12 P21), quando o CI, com o navegador em UTC, rodou depois das 21h de Brasília: 12 testes de recebimento, pagamento e compra falharam com "data futura". O teste foi corrigido fixando o fuso do navegador no Playwright.
- **Sintoma:** um aparelho com fuso diferente do da papelaria (viagem, celular mal configurado) sugere como "hoje" um dia que o servidor considera futuro ou passado; o lançamento é recusado ou sai com a data errada.
- **Causa:** `hoje()` usa `toLocaleDateString` no fuso do aparelho.
- **Impacto:** raro na papelaria (todos no mesmo fuso), mas confuso quando acontece.
- **Correção recomendada:** a tela calcular "hoje" no fuso da papelaria (que já vem na configuração pública da papelaria), com `Intl.DateTimeFormat(..., { timeZone })`.
- **Teste a acrescentar:** Vitest com o relógio às 23h de Brasília e o fuso do aparelho em UTC: `hoje()` devolve o dia de Brasília.

---

### BUG34 · Auditoria e pedidos dão erro 500 sem a papelaria cadastrada

- **Prioridade:** baixa.
- **Onde:** `07-sistema/servidor/Maunz.Api/Modulos/Usuarios/Entrega/AdminRotas.cs:83` e `Modulos/Pedidos/Entrega/PedidoRotas.cs:99` (leitura do fuso com `SingleAsync`).
- **Achado:** pelo arquiteto, ao agrupar os defeitos por arquivo (02/01/2027). É o mesmo caso do BUG27, em outras rotas.
- **Sintoma:** numa instalação nova, antes de cadastrar a papelaria, a auditoria com filtro de data e a lista de pedidos com período respondem 500.
- **Causa:** `SingleAsync` sobre `Papelarias` lança exceção quando não há registro.
- **Impacto:** só na implantação, antes do cadastro da papelaria; confunde quem instala.
- **Correção recomendada:** a mesma do BUG27 (fuso padrão `America/Sao_Paulo` ou resposta clara quando a papelaria não existe), num ponto só reaproveitado pelas rotas.
- **Teste a acrescentar:** as duas rotas sem papelaria cadastrada não devolvem 500.

---

### BUG35 · Testes de contas a pagar com data fixa que vai vencer

- **Onde:** `07-sistema/servidor/Maunz.Api.Testes/PagarTestes.cs:22` (`Vence = new(2027, 1, 31)`).
- **Achado:** pelo arquiteto, na ficha do PB15 (02/01/2027).
- **Sintoma:** os testes que tratam essa data como futura passam a falhar a partir de 01/02/2027, sem mudança de código.
- **Impacto:** CI vermelho em todos os pacotes depois dessa data.
- **Correção recomendada:** datas relativas a hoje no fuso da papelaria, ou relógio fixo injetado nos testes; conferir outras constantes de data nos testes.
- **Teste a acrescentar:** a suíte de contas a pagar passa com o relógio adiantado um ano.
- **Prioridade:** baixa, mas com prazo: corrigir antes de 31/01/2027 (pacote PB25).
- **Situação:** corrigido em 02/01/2027, no PB25 (#145), como correção preventiva: com o relógio adiantado 425 dias a suíte não quebrava, porque nenhum teste conferia a conta em dia. `PagarTestes` ganhou um relógio fixo em 20/01/2027 e `pagamento_parcial_e_total` ganhou `Assert.False(parte.Conta.Vencida)`, que falha sem o relógio fixo e com o relógio adiantado. Ficha em `fichas/PB25.md`.
- **Revisar antes de 2030:** datas de 2030 tratadas como futuras em `PagarTestes.cs:280` e em `pedidosEquipe.spec.ts:202`, `:256` e `:277`. Elas quebram em 2030.

---

## Fora desta lista

- **Lacunas de teste sem defeito conhecido:** estão em "Dívidas de teste" e "Para a sprint de front", no [andamento.md](andamento.md). Cobrir junto com a correção do módulo correspondente.
- **Decisões que esperam a papelaria:** estão em [duvidas.md](duvidas.md). Exemplos: taxa do cartão, categorias de despesa, lugar das cópias e base legal das fotos de crianças.
- **Tarefas de tela:** CSP do site, leitura do `Retry-After`, x/y resolvidos na ficha, atalho "compra já recebida" e faixas do editor de textos. Estão em "Para a sprint de front", no [andamento.md](andamento.md).

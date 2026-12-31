# S6 · Privacidade (etapa 5)

Rascunho de planejamento, 26/12/2026. Só servidor. Recomendações aceitas pelo usuário: **Definidas em 26/12/2026**. Ponto jurídico: orientação técnica, não substitui profissional.

## 1. Objetivo e escopo

Liberar o uso de fotos reais de clientes: apagar no prazo, atender cópia e exclusão de dados e revisar a segurança.

**Entra:** rotina de exclusão de fotos, cópia dos dados, exclusão ou anonimização, revisão de segurança, consulta de auditoria, cópia de segurança com restauração testada.
**Fora:** pareceres jurídicos, carteirinha de vacinação, telas, apagar registros financeiros dentro do prazo legal.

## 2. Itens do documento

- **RF:** 34, 35, 70. **RN:** 46, 51, 62. **RNF:** 07, 08, 09, 10. **UC:** 16. **CA:** 11, 12, 99 (regressão). Cap. 13. API 11.1: `/eu/dados`, `/usuarios`, `/auditoria`.

Itens novos, **Definidos** em 26/12/2026 e registrados no documento 1.39:

- UC19: pedir cópia ou exclusão dos dados.
- RN73: a foto só é apagada quando **todos** os pedidos que a usam venceram. Entregue conta de `entregue_em`; cancelado e rascunho, da última mudança. Envio nunca ligado a pedido vence pelo mesmo prazo, contado do envio.
- RN74: exclusão não apaga pedido nem recebimento dentro do prazo (RN51); anonimiza o cadastro, apaga fotos e textos livres. Com pedido aberto (não entregue nem cancelado), é recusada.
- RN75: cliente sem conta pede à papelaria, e o papeleiro executa.
- RN76: a cópia leva os comentários da papelaria, não a anotação interna.

## 3. Modelo de dados

Migração `Privacidade`:

- `papelaria.dias_retencao_foto`: padrão 90 (RN64), inclusive na linha existente que estiver vazia.
- `cliente.anonimizado_em timestamptz`; o CHECK de contato vira `CHECK (anonimizado_em IS NOT NULL OR email IS NOT NULL OR telefone IS NOT NULL)`.
- Tabela `pedido_titular(id, cliente_id FK, tipo CHECK ('copia','exclusao'), status CHECK ('pendente','concluido','recusado'), motivo, pedido_em, atendido_em, atendido_por)`; único parcial `(cliente_id, tipo) WHERE status = 'pendente'`.
- `arquivo`: usar `excluido_em`; acrescentar `tentativas_exclusao smallint` e `erro_exclusao text`. Índice `arquivo(criado_em) WHERE excluido_em IS NULL`.
- **Gatilhos de imutabilidade:** `item_versao.personalizacao` de versão aceita não muda. Para anonimizar textos, o gatilho passa a aceitar só essa coluna quando a transação faz `SET LOCAL maunz.anonimizacao = 'on'`. Comentários e descrições de solicitação também são limpos.
- Sem data de nascimento nem documento novos.

## 4. Rotas

| Método e caminho | Acesso | Erros |
|---|---|---|
| POST `/api/v1/eu/dados` (`tipo`) | conectado com cadastro de cliente | 403 sem e-mail confirmado, 422; 409 já há um pendente (só exclusão, P3) |
| GET `/api/v1/eu/dados/{id}` e `/{id}/copia` (ZIP: JSON e fotos) | dono | 404 |
| GET `/api/v1/pedidos-de-dados` | papeleiro, admin | 403 |
| POST `/api/v1/clientes/{id}/copia` e `/anonimizacao` (`versao`, confirmação) | papeleiro, admin | 404, 409 (pedido aberto ou versão), 422 |
| GET `/api/v1/usuarios`, GET `/api/v1/auditoria?tabela=&registroId=&de=&ate=` | admin | 403, 422 |

Definido (RN65): a exclusão pedida pelo cliente fica pendente até o papeleiro confirmar. Definido: prazo de atendimento visível.

## 5. Pacotes

### P1 · Rotina de exclusão das fotos
**Feito no servidor (documento 1.45), em simulação por padrão.** Propostos: RN106 a RN109 e CA154 a CA158; questão 42.

`modulo:privacidade`, `tipo:historia`. `BackgroundService` diário (mesma proposta do envio de avisos), apaga `chave` e `impressao/chave`, marca `excluido_em`, em lotes e com `FOR UPDATE SKIP LOCKED`. Relógio por `TimeProvider`.

- CA12: Dado o prazo vencido após a entrega, quando a rotina roda, então as duas versões somem e os links falham. Testes (MinIO real): `apaga_duas_versoes`, `link_404_depois`, `dentro_do_prazo_fica`, `prazo_nulo_nao_apaga`.
- CA110: foto em dois pedidos só sai quando os dois vencem. Testes: `foto_compartilhada`, `rascunho_e_cancelado`, `orfa`.
- CA111: falha do armazenamento é registrada e tentada de novo; rodar duas vezes não muda nada. Testes: `falha_reprocessa`, `idempotente`, `pedido_segue_legivel_sem_imagem`.

### P2 · Cópia dos dados do titular
**Feito no servidor (documento 1.46).** Propostos: RN110 a RN112 e CA159 a CA163. A cópia nasce `concluido` e pode ser baixada de novo (não há 409 de pendente); `tipo` exclusao dá 422 até o P3.
`modulo:privacidade`, `tipo:historia`. JSON com cadastro, pedidos, textos, comentários, recebimentos e fotos ainda guardadas. Sem dados de terceiros nem anotações internas (questão 3). Gerado na hora, sem guardar o ZIP.

- CA112: Testes: `copia_contem_so_o_titular`, `outro_404`, `sem_observacao_interna`, `papeleiro_gera_de_cliente_sem_conta`.

### P3 · Exclusão e anonimização
**Feito no servidor (documento 1.47).** Propostos: RN113 a RN115 e CA164 a CA170. CA168 a CA170 ainda sem teste. Pendência: ao repetir, só a conta ligada ao cadastro é tentada de novo no Keycloak.

`modulo:privacidade`, `tipo:historia`. Cadastro, usuário local, textos, fotos, `notificacao` pendente e `ultimo_erro` (pode trazer e-mail). Conta no Keycloak: remover pela Admin API com conta de serviço (Definido); manualmente só se a conta de serviço não puder ser criada.

- CA113: Dado um cliente só com pedidos encerrados, quando é anonimizado, então não resta nome, e-mail, telefone, CPF, texto nem foto, e os valores continuam. Testes: `anonimiza_varredura_de_todas_as_tabelas`, `financeiro_intacto`, `auditoria_sem_dado_pessoal`.
- CA114: com pedido aberto, 409. Testes: `pedido_aberto_409`, `repetir_sem_efeito`, `versao_antiga_409`.
- CA115: fora da rotina, o banco continua recusando mudar versão aceita. Teste: `gatilho_sem_variavel_recusa`.

### P4 · Revisão de segurança e auditoria
**Feito no servidor (documento 1.48).** Propostos: RN116 a RN120 e CA171 a CA174; questão 43. Antes de publicar: mapeador de audiência no Keycloak de produção. Na sprint de front: expor `Retry-After` no CORS e definir a CSP do site.

`modulo:privacidade`, `tipo:tarefa`. HSTS e cabeçalhos na API, `ExigirHttps` e audiência obrigatórios em produção, limite de envios de arquivo (pendência da S4) e de criação de pedidos, logs sem dado pessoal, rotas `/usuarios` e `/auditoria`.

- CA11: Teste que percorre todas as rotas do OpenAPI: sem token 401, papel errado 403, recurso de outro 404 (`matriz_de_acesso`).
- CA116: acima do limite, 429 com `Retry-After`. Testes: `limite_upload`, `cabecalhos_presentes`.
- CA117: `auditoria_filtra`, `auditoria_so_admin`, `log_sem_email_nem_texto`.

### P5 · Cópia de segurança e restauração
**Feito no servidor (documento 1.49). Sprint 6 concluída no servidor.** Propostos: RN121, RN122 e CA175 a CA177; CA118 testado em `CopiasTestes.cs`. A cópia leva também o banco do Keycloak, agora no PostgreSQL. Antes de usar com dados reais: destino fora da máquina.

`modulo:privacidade`, `tipo:tarefa`. Scripts Docker de `pg_dump` e espelho do armazenamento, 30 dias de guarda (RNF08, RNF09), cifrados, e roteiro de restauração. Após restaurar, rodar a rotina de exclusão de novo.

- CA118: Testes: `backup_restaura_em_banco_vazio` (no CI), `copia_com_mais_de_30_dias_removida`, `exclusoes_reaplicadas`.

## 6. Integrações

Arquivos (`Armazenamento`, `ExcluidoEm`), Pedidos (`entregue_em`, só preenchido com o P4 da S5), Cadastros (cliente), Avisos, Keycloak. S9: a ficha PDF não deve ser guardada, para não criar mais cópia de foto.

## 7. Telas (marco Front)

Minha conta (cópia e exclusão), fila de pedidos de dados, anonimizar cliente, auditoria, aviso de prazo no envio da foto, política de privacidade.

## 8. Questões

1. **Definido em 26/12/2026:** as fotos são guardadas por 90 dias depois da entrega (RN64). A migração define 90 como padrão de `dias_retencao_foto`, que continua nas configurações.
2. **Definido em 26/12/2026:** a exclusão de dados pedida pelo cliente precisa ser confirmada pelo papeleiro (RN65).
3. **Definido em 26/12/2026:** a cópia leva os comentários da papelaria, não a anotação interna do cadastro (RN76). A orientação jurídica ainda deve confirmar.
4. **Definido em 26/12/2026:** adiar a rotina; nenhum vence antes de 2031. (Pergunta: Passados os 5 anos (RN51), apagar de fato os financeiros?)
5. **Em aberto** (questão 44 do documento): Onde ficam as cópias de segurança e quem as confere?
6. **Em aberto:** Base legal para fotos de crianças e autorização do responsável (13.3).

## 9. Riscos

- Apagar foto ainda em uso: regra por todos os pedidos, teste e modo de simulação (só registra) na primeira execução.
- Furar a imutabilidade: variável só na rotina e teste de recusa.
- Cópias antigas trazem dado excluído: limite de 30 dias e reaplicação.
- Personalização em JSONB pode ganhar campos com texto (textos da capa, S9): a anonimização precisa acompanhar.

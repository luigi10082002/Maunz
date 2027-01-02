# Dúvidas anotadas


**Respostas (usuário, 02/01/2027):** as dúvidas abertas foram passadas para a planilha Google "Maunz ERP - Duvidas" (aba Dúvidas), com uma coluna de resposta. Antes de cada pacote, conferir ali se há resposta nova.

Dúvidas que surgiram durante as sprints e que o arquiteto não tinha recomendação para resolver. O trabalho seguiu sem elas; cada uma espera a decisão do usuário ou da papelaria.

| Data | Sprint e pacote | Dúvida | O que foi feito enquanto isso |
|---|---|---|---|
| 30/12/2026 | S5 P2 | Questão 34: texto das regras de cancelamento (vem da papelaria, com orientação jurídica). | Aceite permitido com o texto vazio (Proposto pelo arquiteto), para não parar os recebimentos. O texto precisa existir antes da produção real. |
| 30/12/2026 | S5 P2 | Questão 36: o papeleiro pode aceitar os termos por um cliente que tem conta (venda no balcão)? | Mantido como a RN63 Definida: só o próprio cliente aceita; o papeleiro recebe 409. |
| 30/12/2026 | S5 P2 | Questão 37: há limite para registrar recebimento com data passada? | Sem limite por ora; data futura é recusada. Rever com o caixa (S10). |
| 30/12/2026 | S5 P3 | Questão 38: avisar o cliente de estorno e devolução? | Sem aviso (Proposto pelo arquiteto, RN98). |
| 30/12/2026 | S5 P3 | Questão 39: como corrigir uma devolução lançada errado? | Sem correção por ora; o arquiteto propõe estorno de devolução, com motivo, em pacote próprio antes da S10. |
| 30/12/2026 | S5 P3 | Questão 40: a RN49 prevê desistência depois do início da produção, mas a RN59 não deixa cancelar em produção; a devolução por desistência só vale em pedido cancelado (RN99). | Mantidas as regras atuais; essa devolução não pode ser registrada até a papelaria decidir. |
| 30/12/2026 | S5 P5 | Questão 41: a RF63 (Definida) pede a forma de pagamento nas cobranças em aberto, mas a forma só existe no recebimento. | A lista não mostra a forma (Proposto pelo arquiteto). |
| 31/12/2026 | S6 | Questão 5 do plano da S6: onde ficam as cópias de segurança e quem as confere? | Em aberto; não bloqueia o P2 a P4. Rever no P5 (revisão de segurança). |
| 31/12/2026 | S6 | Questão 6 do plano da S6: base legal para fotos de crianças e autorização do responsável (13.3). | Em aberto; depende de orientação jurídica. Fotos reais seguem só de teste. |
| 31/12/2026 | S9 P3 | Cliente que desiste com o pedido já em produção não tem caminho no sistema (o fluxo não volta nem cancela depois de "Em produção"; os insumos já foram baixados). Liga-se à questão 40. | Mantido; a papelaria decide junto com a questão 40. |
| 31/12/2026 | S10 | Questão 1 do plano da S10 (questão 29 do documento): descontar a taxa do cartão no caixa? O P4 (#82) só existe se a resposta for "sim". | P4 fica no Backlog, fora da sprint, até a papelaria responder. A S10 fecha com P1 a P3. | **Resolvida em 01/01/2027 pelo usuário: a taxa entra no preço do produto; P4 (#82) cancelado.**
| 31/12/2026 | S10 P3, S11 P1 e P2 | Consultas de leitura (caixa, painel, vendas) feitas com SQL pelo EF Core em vez de Dapper. A pilha da seção 10.1 (Definida pelo usuário) cita Dapper; o pacote nunca entrou no projeto. | Proposto pelo arquiteto: aceitar o EF e tirar o Dapper da 10.1. Fica para o usuário confirmar; a 10.1 não foi mudada. |
| 31/12/2026 | S12 | ADR S12-1: o tema da papelaria fica no banco (`papelaria.tema`), importado pela tela "Aparência", em vez de arquivos fora do git. | Seguido o Proposto pelo arquiteto; o usuário confirma depois. |
| 31/12/2026 | S12 | Sessão: o documento (13.1) prevê cookie `HttpOnly`, mas o site guarda o token no `sessionStorage`. | Seguido o Proposto: manter o `sessionStorage` com CSP (P2) e decidir antes de publicar se abre um pacote para o cookie. |
| 31/12/2026 | S12 (papelaria) | Aprova as cores e fontes do tema? Tem o logotipo sem fundo? Quais fontes oferecer na capa (questão 18)? Texto de cancelamento e da política de privacidade? Como o cliente paga o sinal? A equipe usa o celular no dia a dia? | Seguido o tema Proposto e textos provisórios marcados como tal. |
| 01/01/2027 | S12 P7 | Com foto de fundo na frente e no verso, a estampa e a cor da capa não aparecem. O preço dessas opções ainda deve ser cobrado? Hoje é. | Sem recomendação do arquiteto: segue cobrando, com o aviso "Não precisa: a foto cobre a frente e o verso." Aguarda o usuário. |
| 01/01/2027 | S12 P10 | Alteração aceita não muda os itens nem a ficha (BUG30, alta). Corrigir no P13, ainda na sprint de front, antes da fila de bugs? | Seguida a recomendação do arquiteto: entra como complemento de servidor do P13. O usuário pode mudar a ordem. |
| 01/01/2027 | S12 P12 | Você definiu que a entrega prevista pode ser remarcada, mas não há tela nem rota para o papeleiro remarcar à mão (hoje só muda por solicitação do cliente). | Seguida a recomendação do arquiteto: entra no P14 (`PATCH /pedidos/{id}/entrega-prevista`, com RN e CA novos, aviso ao cliente e vencimento do saldo atualizado). Resolvida no P14 (RN177, RN178; versão 1.82). |

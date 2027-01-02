# Estimativa de tempo para corrigir os defeitos

**Situação: Proposto.** Estimativa técnica de 01/01/2027, sobre o [bugs.md](bugs.md). As correções só começam quando o usuário permitir.

São **30 defeitos abertos** (BUG01, BUG24 e BUG30 já foram corrigidos). O total é de **45 a 78 horas**, com **55,75 horas** como valor provável, um defeito por PR.

## Base do cálculo

- Horas de relógio, com agentes, um defeito por vez: teste que falha, correção, PR, QA, CI (15 a 20 min), documento e limpeza do Docker.
- Referência desta sprint: pacote só de web, cerca de 1 h 15 min; com servidor, 1 h 30 min a 2 h (o QA roda a suíte .NET inteira, cerca de 55 min no WSL).
- Tamanho: P = 1,25 a 1,75 h; M = 2 h; G = 3 a 4 h.
- Faixa: otimista = provável menos 20% (passa de primeira); pessimista = provável mais 40% (retrabalho do QA, CI falhando, suíte lenta).
- Não entram: espera por decisão, por aprovação ou por limite de uso dos agentes.
- O tamanho foi avaliado pelo registro dos defeitos e por conferência rápida do código; não houve reprodução.

## Por defeito

| Defeito | Prioridade | Camada | Tamanho | Horas | Motivo |
|---|---|---|---|---|---|
| BUG02 | Alta | Servidor | P | 1,5 | Redigir o estado do BeginScope num arquivo pequeno, com um teste. |
| BUG03 | Média | Ambos | M | 2 | Estado "apagando" pede migração, mudança na rotina e três testes. |
| BUG04 | Média | Servidor | G | 3 | Função SECURITY DEFINER, papel novo, gatilhos e migração reversível. |
| BUG05 | Média | Servidor | P | 1,5 | Conferir a versão antes da saída de repetição. |
| BUG06 | Média | Ambos | M | 2 | Data do estorno e referência ao original no caixa; fechamento de mês fica fora. |
| BUG07 | Média | Servidor | P | 1,5 | Ajustar o filtro do consumo com a regra do BUG06. |
| BUG08 | Média | Servidor | P | 1,5 | Arredondar só linhas e total. |
| BUG09 | Média | Servidor | P | 1,5 | Contar o atrasado não entregue na consulta. |
| BUG10 | Média | Servidor | M | 2 | Uma parcela por prazo, centavos na última e vários casos de condição. |
| BUG11 | Média | Ambos | M | 2 | Uma regra só em várias rotas com Idempotency-Key; a tela precisa aceitar a resposta. |
| BUG12 | Média | Servidor (scripts) | M | 2 | Cópia em fluxo e teste com /tmp menor que o bucket. |
| BUG13 | Média | Servidor (scripts) | G | 3 | Restaurar em banco novo, reaplicar anonimizações e testar falha no meio. |
| BUG14 | Média | Ambos | G | 4 | Fluxo novo: situação, sinal, painel, tela, RN e CA. |
| BUG28 | Média | Ambos | G | 3 | Coluna nova, schema.js, respostas, tipos e a prévia 3D. |
| BUG29 | Média | Ambos | P | 1,75 | 422 no servidor, botão escondido na tela e ajuste dos testes de recebimento. |
| BUG32 | Média | Servidor | P | 1,5 | Um 422 em Editar, com dois testes. |
| BUG15 | Baixa | Servidor | P | 1,25 | O código já parece corrigido; falta o teste. |
| BUG16 | Baixa | Servidor | P | 1,25 | Usar a validação de paginação comum. |
| BUG17 | Baixa | Servidor | P | 1,25 | Tirar o 503 da declaração e regenerar os tipos. |
| BUG18 | Baixa | Ambos | P | 1,5 | Campo opcional na resposta e na tela de necessidades. |
| BUG19 | Baixa | Servidor | P | 1,25 | Documentar o contrato e cobrir o filtro com teste. |
| BUG20 | Baixa | Ambos | M | 2 | Parâmetro ou rota nova e exibição na tela do caixa. |
| BUG21 | Baixa | Servidor | P | 1,5 | Ajustar o Down ou documentar, com teste de migração. |
| BUG22 | Baixa | Servidor | P | 1,5 | Deixar fora da cópia a foto da equipe sem pedido (a saída mais simples). |
| BUG23 | Baixa | Servidor | P | 1,5 | Usar a data de criação quando não há histórico. |
| BUG25 | Baixa | Servidor (testes e CI) | G | 3 | Fixture compartilhada em centenas de testes e medição do p95. |
| BUG26 | Baixa | Servidor | P | 1,5 | 422 no PATCH quando o texto de termos vem vazio. |
| BUG27 | Baixa | Servidor | P | 1,25 | SingleOrDefault com o prazo padrão. |
| BUG31 | Baixa | Web (e2e) | M | 2 | Causa incerta; precisa investigar o banco de dev. |
| BUG33 | Baixa | Web | P | 1,25 | hoje() no fuso da papelaria e repasse às chamadas (cerca de 20). |

## Totais (um PR por defeito)

| Prioridade | Defeitos | Otimista (h) | Provável (h) | Pessimista (h) |
|---|---|---|---|---|
| Alta | 1 | 1 | 1,5 | 2 |
| Média | 15 | 26 | 32,25 | 45 |
| Baixa | 14 | 18 | 22 | 31 |
| **Total** | **30** | **45** | **55,75** | **78** |

## Agrupamentos possíveis

A regra Definida é um PR por defeito. Agrupar só com autorização do usuário.

| PR único | Por quê | Economia (h) |
|---|---|---|
| BUG06 + BUG07 + BUG20 | mesma regra de estorno; o registro já pede para corrigir juntos | 2 |
| BUG19 + BUG32 | mesmo arquivo, `ContaPagarRotas.cs` | 1 |
| BUG26 + BUG29 | mesma regra de termos vazios (RN103) | 1 |
| BUG15 + BUG27 | mesma regra: papelaria ainda não cadastrada | 1 |
| BUG16 + BUG17 | ajuste de contrato das rotas, mesmo teste de OpenAPI | 1 |
| BUG12 + BUG13 | mesma pasta `07-sistema/copias/` e mesmo ambiente de teste | 1,5 |
| BUG04 + BUG21 | mesma migração e gatilhos da anonimização | 1 |

A economia é de cerca de **8,5 h**. Com os grupos, o total fica em **47,25 h** (faixa de 38 a 66 h).

## Dependem de decisão

**Não podem ser feitos sozinhos** (9,25 h):

- **BUG06 e BUG07:** a papelaria decide em que data entra o estorno e se existe fechamento de mês. O fechamento, se vier, é trabalho a mais, fora desta estimativa. O BUG20 pode ser feito sem essa resposta.
- **BUG14:** a papelaria responde à questão 40 (desistência em produção e destino do sinal).
- **BUG29:** o usuário confirma. A correção impede o aceite, e portanto o sinal, até o texto das regras ser cadastrado (questão 34). Hoje o aceite vazio é permitido de propósito, para não parar os recebimentos.

**Podem seguir a recomendação registrada, mas vale confirmar:** BUG05 (conferir a versão na repetição), BUG09 (contar o atrasado no percentual), BUG11 (resposta da repetição) e BUG19 (contrato de "vencida"). O BUG12 não depende do lugar das cópias (questão 44).

## Ordem recomendada

1. **Alta:** BUG02.
2. **Média, dado e privacidade:** BUG32, BUG10, BUG28, BUG04, BUG03, BUG13, BUG12.
3. **Média, comportamento e relatórios:** BUG05, BUG11, BUG08, BUG09. Depois, quando houver resposta, BUG29, BUG06 com BUG07, e BUG14.
4. **Baixa:** BUG25 e BUG31 (destravam a validação), BUG26, BUG27, BUG15, BUG22, BUG33, BUG16, BUG17, BUG18, BUG19, BUG20, BUG23, BUG21.

**Sugestão:** fazer o BUG25 antes de tudo, como exceção à ordem de prioridade. Quase todos os defeitos passam pela suíte .NET. Se ela cair de 55 para cerca de 30 min, a economia pode chegar a 8 h. É uma hipótese ainda não medida, e não está descontada nos totais.

# Estimativa de tempo para corrigir os defeitos

**Situação: Proposto.** Estimativa técnica de 01/01/2027, revista em 02/01/2027, sobre o [bugs.md](bugs.md). As correções só começam quando o usuário permitir.

**Regra de agrupamento (Definida pelo usuário em 02/01/2027):** defeitos que mexem no mesmo arquivo entram juntos num só pacote, com uma *issue*, uma branch, um PR e um QA. Essa regra substitui o "um PR por defeito".

São **30 defeitos abertos** (BUG01, BUG24 e BUG30 já foram corrigidos), em **24 pacotes**. O total é de **40 a 70 horas**, com **50 horas** como valor provável. Quatro pacotes (9,75 h) esperam decisão; sem eles, o provável é **40,25 h**. O BUG35 (PB25, 1,25 h) entrou em 02/01/2027, depois da conta, e não está nos totais.

## Base do cálculo

- Horas de relógio, com agentes, um pacote por vez: teste que falha, correção, PR, QA, CI (15 a 20 min), documento e limpeza do Docker.
- Cada defeito a mais no mesmo pacote economiza cerca de 1 h (uma suíte, um CI, um documento); nos scripts de cópia, 1,5 h.
- Os arquivos de cada pacote foram conferidos no código em 02/01/2027, por busca e leitura parcial.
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
| BUG33 | Baixa | Ambos | M | 2 | O fuso não vem na resposta pública (`TemaResposta`): acrescentá-lo e guardar no carregamento do tema, sem mexer nas 21 chamadas. |

## Totais (por pacote)

Cada pacote entra na prioridade do seu defeito mais alto. Já com a economia dos pacotes (6,5 h) e o BUG33 revisto (+0,75 h).

| Prioridade do pacote | Pacotes | Defeitos | Otimista (h) | Provável (h) | Pessimista (h) |
|---|---|---|---|---|---|
| Alta | 1 | 1 | 1 | 1,5 | 2 |
| Média | 13 | 18 | 25 | 31,25 | 44 |
| Baixa | 10 | 11 | 14 | 17,25 | 24 |
| **Total** | **24** | **30** | **40** | **50** | **70** |

## Pacotes

Um pacote junta defeitos que tocam um mesmo arquivo do sistema, de forma transitiva. Arquivos de teste grandes, arquivos gerados (`esquema.d.ts`, `MaunzDbContextModelSnapshot.cs`) e documentos (`conteudo.js`, `schema.js`, `CHANGELOG.md`) não juntam pacotes. Nenhum pacote passa de 4 defeitos ou de 8 h, então nenhum precisa ser dividido.

| Pacote | Defeitos | Arquivos em comum | Prioridade do pacote | Horas |
|---|---|---|---|---|
| PB01 | BUG02 | (só ele) `Infra/Seguranca/LogSemDadoPessoal.cs` | Alta | 1,5 (**feito** em 02/01/2027; real: cerca de 2 h) |
| PB02 | BUG03 | (só ele) `Arquivos/Aplicacao/ExclusaoDeFotos.cs`, `Arquivos/Dominio/Arquivo.cs`, migração nova | Média | 2 |
| PB03 | BUG04 | (só ele) `Privacidade/Aplicacao/Anonimizacao.cs`, migração nova | Média | 3 |
| PB04 | BUG05 | (só ele) `Pedidos/Entrega/PedidoFluxoRotas.cs`; o BUG14 sai até a decisão | Média | 1,5 |
| PB05 | BUG06, BUG07 | nenhum arquivo: juntos pela mesma regra de estorno (exceção autorizada pelo usuário em 02/01/2027); `CaixaRotas.cs` e `Relatorios/Entrega/ConsumoRotas.cs` | Média (espera decisão) | 2,5 |
| PB06 | BUG08 | (só ele) `Relatorios/Entrega/VendasRotas.cs` | Média | 1,5 |
| PB07 | BUG09 | (só ele) `Relatorios/Entrega/PedidosDoPeriodoRotas.cs` | Média | 1,5 |
| PB08 | BUG10 | (só ele) `Pagar/Aplicacao/ContasDeCompra.cs` | Média | 2 (**feito** em 02/01/2027; real: cerca de 1,5 h) |
| PB09 | BUG11, BUG17, BUG20 | `Pagar/Entrega/CaixaRotas.cs` (BUG11 e BUG20), `Estoque/Entrega/MovimentoRotas.cs` (BUG11 e BUG17); também `web/src/api/cliente.ts` e `paginas/Caixa.tsx` | Média | 3,25 |
| PB10 | BUG12, BUG13 | `07-sistema/copias/restaurar.sh` e `comum.sh` (a cópia em fluxo muda o formato que a restauração lê) | Média | 3,5 |
| PB11 | BUG14 | `PedidoFluxoRotas.cs` (com o BUG05, se ainda aberto) | Média (espera decisão) | 4 |
| PB12 | BUG15 | (só ele) teste do extrato em `Estoque/Entrega/EstoqueRotas.cs`, que já usa o fuso padrão | Baixa | 1,25 |
| PB13 | BUG16 | (só ele) `Usuarios/Entrega/AdminRotas.cs` ou `Infra/Entrega/Respostas.cs` (ver riscos) | Baixa | 1,25 |
| PB14 | BUG18 | (só ele) `Compras/Entrega/CompraRotas.cs` e a tela de necessidades | Baixa (espera decisão) | 1,5 |
| PB15 | BUG19, BUG32 | `Pagar/Entrega/ContaPagarRotas.cs` | Média | 1,75 (**feito** em 02/01/2027; real: cerca de 1,5 h) |
| PB16 | BUG21 | (só ele) `Migracoes/20261231053200_Anonimizacao.cs` (o Down) | Baixa | 1,5 |
| PB17 | BUG22 | (só ele) `Privacidade/Aplicacao/CopiaDosDados.cs` | Baixa | 1,5 |
| PB18 | BUG23 | (só ele) `Receber/Aplicacao/LembreteDeSinal.cs` | Baixa | 1,5 |
| PB19 | BUG25 | (só ele) `PainelTestes.cs`, `Apoio/` e o CI | Baixa | 3 (**feito** em 02/01/2027; real: cerca de 2,5 h) |
| PB20 | BUG26, BUG27 | `Usuarios/Entrega/PapelariaRotas.cs` | Baixa | 1,75 |
| PB21 | BUG28 | (só ele) `Pedidos/Dominio/ItemVersao.cs`, `MontagemItem.cs`, `PedidoContratos.cs`, `web/src/componentes/Pecas.tsx`, migração nova | Média | 3 (**feito** em 02/01/2027; real: cerca de 3,5 h, com uma reprovação do QA) |
| PB22 | BUG29 | (só ele) `Receber/Entrega/TermosRotas.cs`, `web/src/paginas/MeuPedido.tsx` | Média (espera decisão) | 1,75 |
| PB23 | BUG31 | (só ele) `web/e2e/textos.spec.ts` | Baixa | 2 |
| PB24 | BUG33 | (só ele) `web/src/numeros.ts`, `web/src/tema/marca.tsx`, `Usuarios/Entrega/TemaRotas.cs` | Baixa | 2 |
| PB25 | BUG35 | (só ele) `Maunz.Api.Testes/PagarTestes.cs` | Baixa (prazo: 31/01/2027) | 1,25 (**feito** em 02/01/2027; real: cerca de 1 h) |

Os caminhos do servidor começam em `07-sistema/servidor/Maunz.Api/Modulos/`, salvo `Infra/` e `Migracoes/` (em `Maunz.Api/Infra/Banco/`).

**Ligações só por arquivo de teste ou gerado (não juntam):**

- `PedidosFluxoTestes.cs`: BUG05 e BUG14.
- `CaixaTestes.cs`: BUG06, BUG11 e BUG20. `PagarTestes.cs`: BUG19 e BUG32.
- `PainelTestes.cs`: BUG25 e os relatórios (BUG07, BUG08, BUG09), a confirmar onde ficam os testes de cada relatório.
- `AnonimizacaoTestes.cs`: BUG04 e BUG21. São a mesma área; juntar PB03 e PB16 economizaria 1 h, mas a regra não pede.
- `MaunzDbContextModelSnapshot.cs` (gerado): BUG03 e BUG28. `esquema.d.ts` (gerado): BUG11, BUG17, BUG18, BUG19, BUG20, BUG28 e BUG33.
- O BUG25 mexe na *fixture* de quase todos os testes: por isso vai primeiro ou sozinho, para não gerar conflito com os outros pacotes.

**Escolhas que evitam juntar pacotes sem necessidade (Proposto):**

- BUG03: marcar `excluido_em` antes de apagar o objeto (com nova tentativa para o que falhar), em vez de um estado novo. Assim, quem lê `excluido_em` (`FotosDoPedido.cs`, `CopiaDosDados.cs` do BUG22, `Pecas.tsx`) não muda, e a tela não precisa mudar.
- BUG33: guardar o fuso uma vez ao carregar o tema, para que `hoje()` não mude de assinatura. Repassar o fuso às 21 chamadas tocaria `Caixa.tsx` (BUG20) e juntaria o PB24 ao PB09.
- BUG15: só o teste. As outras rotas que leem a papelaria com `SingleAsync` (`AdminRotas.cs:83`, `PedidoRotas.cs:99`, `TemaRotas.cs`) ficam fora; estendê-lo a elas juntaria BUG16, BUG28 e BUG26/27 num pacote só.

## Dependem de decisão

Um defeito que espera decisão sai do pacote até a resposta; o resto do pacote segue.

**Esperam decisão** (4 pacotes, 9,75 h):

- **PB05 (BUG06 e BUG07):** a papelaria decide em que data entra o estorno e se existe fechamento de mês. O fechamento, se vier, é trabalho a mais, fora desta estimativa. O BUG06 sai do PB09, que segue sem ele.
- **PB11 (BUG14):** a papelaria responde à questão 40 (desistência em produção e destino do sinal). O BUG05 segue sozinho no PB04.
- **PB14 (BUG18):** o usuário decide na sprint de front se o mínimo só vem com `incluirMinimo=true` ou fica como informativo.
- **PB22 (BUG29):** o usuário confirma. A correção impede o aceite, e portanto o sinal, até o texto das regras ser cadastrado (questão 34). Hoje o aceite vazio é permitido de propósito, para não parar os recebimentos.

**Podem seguir a recomendação registrada, mas vale confirmar:** BUG05 (conferir a versão na repetição), BUG09 (contar o atrasado no percentual), BUG11 (resposta da repetição), BUG19 (contrato de "vencida") e BUG16 (ver abaixo). O BUG12 não depende do lugar das cópias (questão 44).

**BUG16, a confirmar:** todas as listas do sistema (10 rotas) usam `Respostas.Limites`, que ajusta a página e o tamanho em silêncio; não existe hoje uma validação com 422 para copiar. Saídas: mudar `Respostas.Limites` para responder 422 em todas as listas (muda o contrato da API inteira, mesmas horas) ou registrar o ajuste como regra do sistema e fechar o defeito.

## Ordem recomendada

1. **Antes de tudo (exceção à prioridade):** PB19 (BUG25). **Feito em 02/01/2027** (#140), em cerca de 2,5 h contra 3 h estimadas. A suíte local caiu de 24 min 8 s para 17 min 56 s (a linha de base medida foi de 24 min, não de 55). A economia por pacote fica perto de 6 min por rodada da suíte, menor que a hipótese de 6 h no total.
2. **Alta:** PB01 (BUG02). **Feito em 02/01/2027** (#142), em cerca de 2 h contra 1,5 h estimadas.
3. **Média, dado e privacidade:** PB15 (BUG32, BUG19), PB25 (BUG35, baixa, mas vai aqui pelo prazo de 31/01/2027, quando a data fixa do teste vence), PB08 (BUG10), PB21 (BUG28), PB03 (BUG04), PB02 (BUG03), PB10 (BUG12, BUG13).
4. **Média, comportamento e relatórios:** PB04 (BUG05), PB09 (BUG11, BUG17, BUG20), PB06 (BUG08), PB07 (BUG09).
5. **Baixa:** PB23 (BUG31, destrava a validação), PB20 (BUG26, BUG27), PB12 (BUG15), PB17 (BUG22), PB24 (BUG33), PB13 (BUG16), PB18 (BUG23), PB16 (BUG21).
6. **Quando houver resposta:** PB22 (BUG29), PB05 (BUG06, BUG07), PB11 (BUG14), PB14 (BUG18).

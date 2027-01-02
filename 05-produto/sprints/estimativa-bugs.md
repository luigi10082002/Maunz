# Estimativa de tempo para corrigir os defeitos

**Situação: Proposto.** Estimativa técnica de 01/01/2027, revista em 02/01/2027, sobre o [bugs.md](bugs.md). As correções só começam quando o usuário permitir.

**Revisão de 02/01/2027, com as respostas da planilha** ([respostas-2027-01-02.md](respostas-2027-01-02.md)): PB05, PB14 e PB22 saem da espera; só o PB11 (BUG14, questão 40) continua parado. BUG05, BUG09, BUG11, BUG16, BUG18 e BUG29 têm a correção Definida. Os trabalhos novos que não são defeitos estão em "Pacotes de decisões do usuário", no fim.

**Regra de agrupamento (Definida pelo usuário em 02/01/2027):** defeitos que mexem no mesmo arquivo entram juntos num só pacote, com uma *issue*, uma branch, um PR e um QA. Essa regra substitui o "um PR por defeito".

São **30 defeitos abertos** (BUG01, BUG24 e BUG30 já foram corrigidos), em **24 pacotes**. O total é de **40 a 70 horas**, com **50 horas** como valor provável. O BUG35 (PB25, 1,25 h) entrou em 02/01/2027, depois da conta, e não está nos totais.

Com as respostas de 02/01/2027, o provável sobe 0,5 h (PB05 +0,25, PB07 +0,25, PB10 +0,25, PB14 −0,25), para **50,5 h**. Só o PB11 (4 h) espera decisão; sem ele, o provável é **46,5 h**. Os totais das tabelas abaixo são os de antes das respostas.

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
| BUG05 | Média | Servidor | P | 1,5 | Conferir a versão antes da saída de repetição: 409 (Definido em 02/01/2027). |
| BUG06 | Média | Ambos | M | 2,25 | Estorno na data em que é feito, com referência ao original (Definido em 02/01/2027); conferir se os estornos do Receber e do Pagar herdam a data (a confirmar). O fechamento do mês vai para o PB26. |
| BUG07 | Média | Servidor | P | 1,5 | Ajustar o filtro do consumo com a regra do BUG06. |
| BUG08 | Média | Servidor | P | 1,5 | Arredondar só linhas e total. |
| BUG09 | Média | Ambos | P | 1,75 | Contar o atrasado não entregue como fora do prazo e mostrar quantos são ao lado do percentual (Definido em 02/01/2027). |
| BUG10 | Média | Servidor | M | 2 | Uma parcela por prazo, centavos na última e vários casos de condição. |
| BUG11 | Média | Ambos | M | 2 | 201 com o mesmo corpo e `Idempotent-Replay: true` em todas as rotas com chave; a tela mostra "já registrado" (Definido em 02/01/2027). |
| BUG12 | Média | Servidor (scripts) | M | 2 | Cópia em fluxo e teste com /tmp menor que o bucket. |
| BUG13 | Média | Servidor (scripts) | G | 3 | Restaurar em banco novo, reaplicar anonimizações e testar falha no meio. |
| BUG14 | Média | Ambos | G | 4 | Fluxo novo: situação, sinal, painel, tela, RN e CA. |
| BUG28 | Média | Ambos | G | 3 | Coluna nova, schema.js, respostas, tipos e a prévia 3D. |
| BUG29 | Média | Ambos | P | 1,75 | 422 no servidor, botão escondido na tela e ajuste dos testes de recebimento (Definido em 02/01/2027: sem aceite, sem pedido). |
| BUG32 | Média | Servidor | P | 1,5 | Um 422 em Editar, com dois testes. |
| BUG15 | Baixa | Servidor | P | 1,25 | O código já parece corrigido; falta o teste. |
| BUG16 | Baixa | Servidor | P | 1,25 | Registrar o ajuste de página e tamanho como regra de todas as listas, no OpenAPI, com teste (recomendação seguida, 02/01/2027). |
| BUG17 | Baixa | Servidor | P | 1,25 | Tirar o 503 da declaração e regenerar os tipos. |
| BUG18 | Baixa | Ambos | P | 1,25 | O mínimo vem sempre, como informativo; só entra na soma com `incluirMinimo=true`; documentar e mostrar na tela (Definido em 02/01/2027). |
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
| PB02 | BUG03 | (só ele) `Arquivos/Aplicacao/ExclusaoDeFotos.cs`, `Arquivos/Dominio/Arquivo.cs`, migração nova | Média | 2 (**feito** em 02/01/2027; real: cerca de 2,5 h, com o ajuste) |
| PB03 | BUG04 | (só ele) `Privacidade/Aplicacao/Anonimizacao.cs`, migração nova | Média | 3 (**feito** em 02/01/2027; real: cerca de 2,5 h) |
| PB04 | BUG05 | (só ele) `Pedidos/Entrega/PedidoFluxoRotas.cs`; o BUG14 sai até a decisão | Média | 1,5 |
| PB05 | BUG06, BUG07 | nenhum arquivo: juntos pela mesma regra de estorno (exceção autorizada pelo usuário em 02/01/2027); `CaixaRotas.cs` e `Relatorios/Entrega/ConsumoRotas.cs`. Divide `CaixaRotas.cs` com o PB09: não se juntam porque passariam de 4 defeitos; o PB05 vai logo depois do PB09 | Média | 2,75 |
| PB06 | BUG08 | (só ele) `Relatorios/Entrega/VendasRotas.cs` | Média | 1,5 |
| PB07 | BUG09 | (só ele) `Relatorios/Entrega/PedidosDoPeriodoRotas.cs` e a tela de relatórios | Média | 1,75 |
| PB08 | BUG10 | (só ele) `Pagar/Aplicacao/ContasDeCompra.cs` | Média | 2 (**feito** em 02/01/2027; real: cerca de 1,5 h) |
| PB09 | BUG11, BUG17, BUG20 | `Pagar/Entrega/CaixaRotas.cs` (BUG11 e BUG20), `Estoque/Entrega/MovimentoRotas.cs` (BUG11 e BUG17); também `web/src/api/cliente.ts` e `paginas/Caixa.tsx` | Média | 3,25 |
| PB10 | BUG12, BUG13 | `07-sistema/copias/restaurar.sh` e `comum.sh` (a cópia em fluxo muda o formato que a restauração lê); com a cópia diária às 3 h no fuso da papelaria em `agendar.sh` (resposta 10, Definida em 02/01/2027; não é defeito, entra aqui para aproveitar o QA dos scripts) | Média | 3,75 |
| PB11 | BUG14 | `PedidoFluxoRotas.cs` (com o BUG05, se ainda aberto) | Média (espera decisão) | 4 |
| PB12 | BUG15 | (só ele) teste do extrato em `Estoque/Entrega/EstoqueRotas.cs`, que já usa o fuso padrão | Baixa | 1,25 |
| PB13 | BUG16 | (só ele) `Usuarios/Entrega/AdminRotas.cs` ou `Infra/Entrega/Respostas.cs` (ver riscos) | Baixa | 1,25 |
| PB14 | BUG18 | (só ele) `Compras/Entrega/CompraRotas.cs` e a tela de necessidades | Baixa | 1,25 |
| PB15 | BUG19, BUG32 | `Pagar/Entrega/ContaPagarRotas.cs` | Média | 1,75 (**feito** em 02/01/2027; real: cerca de 1,5 h) |
| PB16 | BUG21 | (só ele) `Migracoes/20261231053200_Anonimizacao.cs` (o Down) | Baixa | 1,5 |
| PB17 | BUG22 | (só ele) `Privacidade/Aplicacao/CopiaDosDados.cs` | Baixa | 1,5 |
| PB18 | BUG23 | (só ele) `Receber/Aplicacao/LembreteDeSinal.cs` | Baixa | 1,5 |
| PB19 | BUG25 | (só ele) `PainelTestes.cs`, `Apoio/` e o CI | Baixa | 3 (**feito** em 02/01/2027; real: cerca de 2,5 h) |
| PB20 | BUG26, BUG27 | `Usuarios/Entrega/PapelariaRotas.cs` | Baixa | 1,75 |
| PB21 | BUG28 | (só ele) `Pedidos/Dominio/ItemVersao.cs`, `MontagemItem.cs`, `PedidoContratos.cs`, `web/src/componentes/Pecas.tsx`, migração nova | Média | 3 (**feito** em 02/01/2027; real: cerca de 3,5 h, com uma reprovação do QA) |
| PB22 | BUG29 | (só ele) `Receber/Entrega/TermosRotas.cs`, `web/src/paginas/MeuPedido.tsx`; depois do PB28 (texto das regras) | Média | 1,75 |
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

**Ainda espera** (1 pacote, 4 h): **PB11 (BUG14)**. A questão 40 (desistência em produção e destino do sinal) não foi respondida em 02/01/2027. O BUG05 segue sozinho no PB04.

**Respondidos em 02/01/2027** (Definido pelo usuário):

- **PB05 (BUG06 e BUG07):** o estorno entra na data em que é feito, com referência ao original. O mês já conferido só aceita gravação com a senha do administrador: isso não cabe no PB05 (é recurso novo, com tabela, rotas e tela) e virou o **PB26**, que vem depois.
- **PB14 (BUG18):** o mínimo aparece sempre, como informativo, para ajudar a planejar a compra.
- **PB22 (BUG29):** sem aceite das regras, não há pedido. Para a papelaria piloto não parar, o texto das regras (PB28) vai antes.
- **BUG05** (409), **BUG09** (conta e mostra o atrasado), **BUG11** (201 com `Idempotent-Replay: true`), **BUG16** (ajuste documentado como regra, ver abaixo) e **BUG19** (contrato do PB15).

**BUG16, recomendação seguida:** todas as listas do sistema (10 rotas) usam `Respostas.Limites`, que ajusta a página e o tamanho em silêncio; não existe validação com 422 para copiar. O PB13 registra o ajuste como regra de todas as listas, documenta no OpenAPI e cobre `/usuarios` com o teste `usuarios_paginacao_fora_da_faixa_ajusta`. Mudar para 422 mudaria o contrato da API inteira sem ganho para a papelaria.

## Ordem recomendada

Revista em 02/01/2027. Já feitos: PB19, PB01, PB15, PB25, PB08, PB21 e PB03 (detalhes na versão anterior deste arquivo, no git).

1. **Média, dado e privacidade:** PB02 (BUG03), PB10 (BUG12, BUG13 e a cópia às 3 h).
2. **Média, comportamento e relatórios:** PB04 (BUG05), PB09 (BUG11, BUG17, BUG20), PB05 (BUG06, BUG07; logo depois do PB09, porque dividem `CaixaRotas.cs`), PB06 (BUG08), PB07 (BUG09).
3. **Regras e aceite:** PB28 (textos), PB22 (BUG29), PB20 (BUG26, BUG27, mesmo assunto dos termos).
4. **Decisões com dinheiro e dado pessoal:** PB27, PB26, PB29, PB30 (ver a seção seguinte).
5. **Baixa:** PB23 (BUG31), PB12 (BUG15), PB17 (BUG22), PB24 (BUG33), PB13 (BUG16), PB14 (BUG18), PB18 (BUG23), PB16 (BUG21), e o PB31 (fontes) junto delas.
6. **Quando houver resposta:** PB11 (BUG14, questão 40).

## Pacotes de decisões do usuário

**Situação: Proposto** (estimativa e divisão do arquiteto, 02/01/2027), sobre as respostas da planilha ([respostas-2027-01-02.md](respostas-2027-01-02.md)). Não são defeitos: cada um traz RN e CA novos e passa pelo fluxo completo (plano, testes, código, QA, documento). Mesma base de cálculo dos defeitos.

| Pacote | Resposta | O que faz | Arquivos principais | Tamanho | Horas |
|---|---|---|---|---|---|
| PB26 | 4 e 7 | Fechamento do mês do caixa: a papelaria informa o saldo conferido; com diferença, não fecha (422). Gravar com data num mês fechado (lançamento, recebimento com data passada, pagamento, devolução) responde 409, salvo com a confirmação da senha do administrador (nova autenticação no Keycloak, com `max_age=0`, e o servidor confere o papel `admin` e o `auth_time` recente). Tudo vai para a auditoria. Tabela nova com `UNIQUE (papelaria, mês)` e migração. | `Pagar/Entrega/CaixaRotas.cs`, `RecebimentoRotas.cs`, `PagamentoRotas.cs`, `EstornoEDevolucaoRotas.cs`, `web/src/paginas/Caixa.tsx`, migração nova | G | 5 |
| PB27 | 6 e 7 | Estorno da devolução lançada errado (motivo, referência à original, data do dia) e aviso ao cliente de estorno, devolução e volta a "Aguardando sinal" (muda a RN98). Juntos porque mexem no mesmo arquivo. | `Receber/Entrega/EstornoEDevolucaoRotas.cs`, `Avisos/ModeloDeEmail.cs`, `web/src/paginas/Cobrancas.tsx`, `MeuPedido.tsx` | G | 3,25 |
| PB28 | 1 e 14 | Textos provisórios das regras de cancelamento e da política de privacidade (LGPD, com a parte de fotos de crianças), escritos pelo arquiteto e marcados para revisão jurídica. A tela de Configurações ganha "Usar o modelo", que preenche o campo; a papelaria salva e publica a versão. | `web/src/paginas/Configuracoes.tsx`, textos em arquivo do site | M | 2 |
| PB29 | 11 | Fotos de crianças (LGPD, art. 14): ao enviar a foto, a pessoa diz se aparece criança; se sim, precisa declarar que é mãe, pai ou responsável e consentir, em destaque. O consentimento fica registrado (quem, quando, versão do texto) e some junto com a foto. | `Arquivos/` (envio e registro), `web/src/paginas/Personalizador.tsx`, migração nova | G | 3 |
| PB30 | 9 | Com foto de fundo na frente e no verso, a cor e a estampa da capa não entram no preço. Regra no domínio (`Precos.cs`), repetida na tela e conferida no servidor; a cópia do preço no item segue a regra. | `Pedidos/Dominio/Precos.cs`, `MontagemItem.cs`, tela do personalizador | M | 2 |
| PB31 | 13 | Fontes da capa: as nove que já vêm (todas OFL) mais Fraunces e Nunito, da identidade visual; conferir se alguma das nove deve ser trocada por outra mais usada. Migração só de dados (aditiva), arquivos WOFF2 com licença e conferência no PDF da ficha. | `web/public/fontes/capa/`, migração de dados nova | P | 1,5 |
| **Total** | | | | | **16,75** (otimista 13,5; pessimista 23,5) |

**Dependências e riscos:**

- O PB26 vem depois do PB05 (data do estorno) e do PB27 (estorno da devolução), porque protege as mesmas rotas. É o pacote com mais risco: a confirmação do administrador é a primeira nova autenticação do sistema; a forma exata no Keycloak fica a confirmar no plano do pacote.
- O PB22 só entra depois do PB28, para a papelaria piloto ter o texto das regras antes de o aceite vazio ser recusado.
- O PB30 depende das perguntas sobre foto numa face só e a opção "capa"; sem resposta, segue só o caso das duas faces, que é o que o usuário respondeu.
- O PB31: as fontes da identidade visual no site são variáveis; para o PDF, usar arquivos de peso fixo (Fraunces 600, Nunito 700), como as outras da capa.
- O modelo rápido no celular (resposta 16) será estimado depois da pergunta de volta.

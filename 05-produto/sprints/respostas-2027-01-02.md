# Respostas da planilha de dúvidas (02/01/2027)

O usuário respondeu na planilha "Maunz ERP - Duvidas". As decisões abaixo ficam **Definidas em 02/01/2027**, salvo onde está escrito Proposto ou Em aberto. A mudança no documento (`conteudo.js`, `historico.js`) entra no passo de documentação de cada pacote; os itens "só documento" entram no próximo pacote que for fechado.

Pacotes novos (PB26 a PB31) e a ordem estão em [estimativa-bugs.md](estimativa-bugs.md), seção "Pacotes de decisões do usuário". As perguntas de volta estão em [duvidas.md](duvidas.md).

| Nº | Decisão | Impacto | Onde entra | Pergunta de volta |
|---|---|---|---|---|
| 1 | O arquiteto escreve o texto das regras de cancelamento, usado por enquanto (questão 34). | Texto provisório, baseado nas RN de cancelamento e sinal (RN49, RN59, RN99), com o aviso "revisar com orientação jurídica". | PB28 | — |
| 2 | Sem aceite das regras, o pedido não pode ser feito (BUG29). | Aceite sem texto vigente responde 422; a tela esconde o botão. Muda a RN do aceite (hoje aceita texto vazio de propósito). | PB22 (depois do PB28) | — |
| 3 | Sem resposta (questão 40, BUG14). | Continua Em aberto; a devolução por desistência em produção segue impossível. | PB11 segue parado | A mesma, ainda aberta. |
| 4 | O estorno entra na data em que é feito, com referência ao pagamento original. Mês já conferido só aceita gravação com a senha do administrador (BUG06, BUG07). | Muda a RN155 (hoje o estorno tira do dia original). Cria o fechamento do mês e a confirmação do administrador (RN e CA novos). | PB05 (data do estorno) e PB26 (fechamento) | Quem digita a senha: o próprio administrador logado ou ele autoriza na tela de outra pessoa? Gravar num mês conferido reabre a conferência? |
| 5 | Sem limite de data passada no recebimento, desde que ligado a um pedido (questão 37). | A regra atual vira Definida (data futura segue recusada). Data num mês conferido cai na regra do item 4. | Só documento; o cruzamento com o mês conferido entra no PB26 | — |
| 6 | Avisar o cliente de estorno e devolução (questão 38). | Muda a RN98 ("não envia aviso"): aviso pelo despachante de avisos em estorno, devolução e volta a "Aguardando sinal". | PB27 | — |
| 7 | "Quando o caixa é conferido, se os valores não batem o caixa não pode ser fechado" (questão 39). | Interpretação do arquiteto (Proposto): o erro aparece na conferência; corrige-se com o **estorno da devolução** (motivo, referência à original, data do dia, pela regra do item 4) e o lançamento certo; o mês só fecha com diferença zero. | PB27 (estorno da devolução) e PB26 (fechar só se bater) | Reformulada: "Se uma devolução foi lançada errado, basta estornar a devolução, com motivo, e lançar a certa antes de fechar o caixa?" |
| 8 | A lista de cobranças continua sem a forma de pagamento, por enquanto (questão 41). | A RF63 deixa de pedir a forma; o "por enquanto" fica anotado. | Só documento | — |
| 9 | Com foto personalizada, a cor e a estampa da capa não são cobradas (questão 48). | Muda a regra de preço no domínio (`Precos.cs`) e na tela; o aviso "Não precisa" passa a dizer que não é cobrado. RN e CA novos. | PB30 | Com foto só na frente, a cor e a estampa continuam aparecendo no verso: cobra ou não? E a opção "capa", que a tela também marca com "Não precisa", segue cobrada? |
| 10 | Cópia do banco uma vez por dia, às 3 h, no servidor de hospedagem (questão 44). | RNF08: horário fixo às 3 h no fuso da papelaria (hoje é a cada 24 h desde a subida, em `copias/agendar.sh`). O destino fora da máquina depende da hospedagem (a sessão principal responde). | PB10 (agendamento) | A cópia do servidor fica em outra máquina ou região? Por quantos dias? |
| 11 | Fotos de crianças seguem a LGPD à risca. | Art. 14 da LGPD: consentimento específico e em destaque de pai, mãe ou responsável, registrado (quem, quando, versão do texto). RN e CA novos; a questão de base legal (13.3) fica Definida. | PB29 | Na venda no balcão, quem registra o consentimento quando o papeleiro envia a foto pelo cliente? |
| 12 | Tema aprovado: cores, fontes e logotipo da identidade visual. | Identidade visual e tema passam de Proposto a Definido. | Só documento | — |
| 13 | Fontes da capa: as mais usadas no mercado mais as da identidade visual; pode passar de nove (questão 18). | As nove que já vêm no sistema (Pacifico, Playfair Display, Baloo 2, Montserrat, Bebas Neue, Great Vibes, Dancing Script, Caveat, Special Elite, todas OFL) mais Fraunces e Nunito: onze. Conferir no pacote se alguma das nove deve ser trocada. | PB31 | — |
| 14 | O arquiteto escreve a política de privacidade pela LGPD (questão 49). | Texto provisório: controladora, dados, finalidades e bases legais, fotos de crianças (item 11), prazos, direitos do art. 18, contato do encarregado, operadores (hospedagem, e-mail). | PB28 | Quem é o encarregado (nome ou e-mail de contato) que vai no texto? |
| 15 | O sinal é pago principalmente por Pix, mas todas as formas são aceitas. | Registro da regra; as formas continuam cadastráveis. Pix pode vir primeiro na lista. | Só documento | — |
| 16 | A equipe usa o celular e vai montar modelos rápidos para novos clientes. | O personalizador e as telas do papeleiro entram no orçamento do RNF03 (celular). | A estimar depois da resposta | O modelo rápido só é mostrado na hora ou é salvo e enviado ao cliente para ele continuar o pedido? |
| 17 | Só ferramentas gratuitas; manter o EF Core nos relatórios. | O Dapper sai da seção 10.1; EF Core nas consultas de leitura passa a Definido. | Só documento | — |
| 18 | QuestPDF: trocar só se valer a pena; a receita está abaixo do limite. | Recomendação: manter o QuestPDF, licença Community (gratuita abaixo de US$ 1 milhão de receita anual). Trocar exigiria refazer a ficha e a arte em PDF. Reavaliar se o sistema for instalado numa empresa acima do limite. | Só documento | — |
| 19 | ADR S12-1 confirmado: tema no banco. | ADR S12-1 passa a Definido. | Só documento | — |
| 20 | Cookie `HttpOnly` ou `sessionStorage`: o usuário pediu a recomendação. | Segue Proposto até a resposta da sessão principal. | Em aberto | (Com a sessão principal.) |
| 21 | O estoque mínimo aparece sempre, como informativo (BUG18). | `/compras/necessidades` mantém o campo; a soma só o usa com `incluirMinimo=true`. A tela mostra o mínimo sempre. | PB14 | — |
| 22 | BUG16: seguir a recomendação. | Recomendação: registrar o ajuste de página e tamanho como regra de todas as listas (as 10 já fazem assim) e documentar no OpenAPI, sem 422. | PB13 | — |
| 23 | BUG05: repetir com versão antiga responde 409. | Confere a versão antes da saída de repetição, em todas as situações. | PB04 | — |
| 24 | BUG09: o que organizar melhor os pedidos. | O atrasado não entregue conta como fora do prazo, e o número deles aparece ao lado do percentual. | PB07 | — |
| 25 | BUG11: a repetição avisa que repetiu. | 201 com o mesmo corpo e o cabeçalho `Idempotent-Replay: true` em todas as rotas com chave; a tela mostra "já registrado". | PB09 | — |
| 26 | BUG19: seguir a recomendação. | O contrato feito no PB15 (vencida como campo à parte) passa a Definido. | Só documento | — |
| 27 a 30 | Sem resposta. | Seguem Proposto, como estão (a 27 é o corte de parcelas da última para a primeira, do PB08). | — | — |

## Passam a Definido só por confirmação

Sem pacote de código; entram no passo de documentação do próximo pacote fechado. **Documentados na versão 1.98 (PB03).**

- Pilha (10.1): EF Core nas consultas de leitura e relatórios, sem Dapper (item 17); QuestPDF Community mantido (item 18).
- ADR S12-1, tema no banco (item 19), e a identidade visual com o tema (item 12).
- RF63 sem a forma de pagamento nas cobranças, por enquanto (item 8).
- Recebimento sem limite de data passada, ligado ao pedido (item 5).
- Sinal: Pix como forma principal, todas aceitas (item 15).
- Contrato de "vencida" do PB15 (item 26).
- Fotos de crianças: a base legal (13.3) e a RNF08 com horário às 3 h passam a Definido no texto; o código vem no PB29 e no PB10.

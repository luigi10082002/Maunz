# S12 · Front · Tema da papelaria (milestone 10)

Rascunho de planejamento, 31/12/2026. **Tudo é Proposto**, exceto o que vem marcado como Definido.

## 1. Objetivo e escopo

Cliente e equipe fazem pela tela tudo o que o servidor das S3 a S11 já faz, com o tema da papelaria.

**Definido:** as telas e o editor de textos ficaram para esta sprint (25/12/2026); o tema é configurável, com cores, fontes e logotipo nas configurações (25/12/2026); o cliente personaliza, vê em 3D e pede, e o papeleiro aceita, recusa ou pede alteração; o sistema é um site instalável (PWA, 19/12/2026).

**Entra:** base visual e navegação por papel, telas do cap. 12 e das seções 7 das S5 a S11, editor 2D de textos, foto de fundo, CSP e `Retry-After`, testes de componente e de fluxo, e os complementos de servidor que as telas exigem (seção 2).

**Fora:** Pix automático, nota fiscal, arquivo de impressão com sangria (RF32), itens prontos sem personalização, funcionamento sem internet, envio de fontes próprias, mudanças no protótipo (referência visual e de interação) e os defeitos de `bugs.md` que nenhuma tela exige.

## 2. Itens do documento

- **RF e UC:** os dos módulos já feitos no servidor, agora com tela. Pedidos: RF15, RF16, RF36 a RF38, RF40 a RF43, RF46, RF47; UC05. Produção: UC12, UC14. Demais: UC08, UC15 e UC19 a UC24.
- **RNF:** 03 (3 s no celular), 04 (30 quadros por segundo), 06 (WCAG 2.2 AA), 07 (segurança).
- **Capítulos:** 9 (personalizador), 11 (rotas), 12 (telas), 13 (segurança).
- **Issues abertas do milestone:** #20 (P6), #29 (P6), #34 (P7).

**Complementos de servidor** (conferidos em `07-sistema`; o servidor atual não atende):

| Falta | Onde dói | Pacote |
|---|---|---|
| Tema da papelaria: sem coluna nem rota pública | Cores e logotipo antes do login | P3 |
| `GET /papeis/{id}` e `GET /fontes` só para papeleiro; fontes sem arquivo | O cliente não abre o personalizador nem escreve na capa | P5, P6 |
| `GET /pedidos` sem filtro por situação, cliente e data | Listas | P8, P12 |
| Sem leitura dos itens propostos na solicitação e sem `GET /pedidos/{id}/versoes` (a confirmar no P10) | Antes e depois | P10, P13 |
| BUG01 (mesmo e-mail dá erro 500) | Entrada do cliente | P11 |
| BUG24 (rota de teste nos tipos gerados) | Gerar os tipos | P2 |

BUG18 e BUG19 a tela contorna: mostra o mínimo só com a caixa marcada, e "vencida" como selo à parte.

## 3. Aplicação do tema

**ADR S12-1 (Proposto). Onde mora o tema.** Contexto: o repositório é público, a pasta da identidade visual está fora do git e há uma instalação por empresa. Alternativas: (a) arquivos por instalação em `public/tema/`, fora do git: mais simples, mas não é "nas configurações" (Definido); (b) `papelaria.tema jsonb` com `versao_formato`, rota pública `GET /api/v1/tema` e logotipo no armazenamento. **Recomendação: (b).** O papeleiro importa o `tema.json` e o logotipo na tela de aparência. Consequências: uma migração e duas rotas; o repositório só tem o tema neutro "Maunz".

- **Formato:** o de `tema.json` (`cores`, `situacoes_do_pedido`, `fontes`, `forma`), mais `versao_formato: 1`. O servidor aceita só as chaves conhecidas, cores `#RRGGBB`, medidas em px dentro de faixa e fontes da lista embutida. Nada de CSS livre.
- **Fontes:** Fraunces e Nunito (OFL) vão com o sistema, com as licenças. O tema escolhe entre as embutidas; sem Google Fonts.
- **Tokens:** `web/src/tema/tokens.css` com as variáveis `--cor-*`, `--fonte-*`, `--fs-*`, `--raio-*`, `--sombra`, `--alvo-toque` e `--espaco`; `aplicarTema.ts` troca os valores com `style.setProperty` e guarda o último tema no `localStorage`, para não piscar.
- **Grupos de cor:** marca (ação), papel, creme e superfície (fundos), tinta (texto), borda e linha, estados (sempre com ícone e texto) e situações do pedido (selos). A cor do coração e o rosa são só decoração: não servem para texto.
- **Tipografia:** títulos na fonte de título, peso 600; texto 16 px com entrelinha 1,55; escala 14, 16, 18, 20, 24, 30 e 38 px; rótulos em caixa alta.
- **Componentes** (`web/src/componentes/`): Botão (um principal por tela), Campo, Cartão, Selo de situação, Diálogo de confirmação, Aviso, estados vazio, carregando e erro, Abas, Grade (AG Grid com os tokens) e Barra de navegação. CSS puro, sem biblioteca de componentes.
- **Contraste:** a tela de aparência avisa abaixo de 4,5:1 (texto) e 3:1 (bordas e foco).

## 4. Telas por papel

**Cliente, no celular (360 px).** Cabeçalho com logotipo, "Modelos", "Meus pedidos" e "Minha conta".

| Tela | Conteúdo | Pacote |
|---|---|---|
| Entrar | Tema aplicado antes do login; cadastro e senha na tela do Keycloak (o tema do Keycloak fica para depois) | P1, P11 |
| Modelos | Peças publicadas e preço inicial, sem login | P5 |
| Personalizador | 3D fixo no alto, etapas Capa, Textos, Miolo, Extras e Resumo; login só para salvar | P5 a P7 |
| Resumo e envio | Itens, total, sinal, saldo e confirmação | P8 |
| Meus pedidos | Cartões com situação e próximo passo | P8 |
| Pedido | 3D, situação, cobranças, termos, comentários | P9 |
| Solicitar alteração | Personalizador com a versão atual ou "Quero algo diferente" | P10 |
| Minha conta e privacidade | Cópia, exclusão, política | P11 |

**Equipe, no computador (1280 px),** sem rolagem lateral a 360 px. O menu mostra só o que o papel abre (`sessao.ts`): papeleiro, estoque, financeiro e admin.

| Tela | Papéis | Pacote |
|---|---|---|
| Aparência e configurações | papeleiro | P3, P4 |
| Pedidos, avaliar pedido e alteração | papeleiro | P12, P13 |
| Produção (fila, prioridade, ficha, situação) | papeleiro | P14 |
| Cobranças e recebimentos | papeleiro, financeiro | P15 |
| Compras e embalagem | papeleiro, estoque | P16 |
| Estoque e inventário (pensado para o celular) | papeleiro, estoque | P17 |
| Contas a pagar e categorias | papeleiro, financeiro | P18 |
| Caixa e fluxo | papeleiro, financeiro | P19 |
| Painel (início da equipe) | papeleiro, financeiro, estoque | P20 |
| Relatórios e CSV | conforme o relatório | P21 |
| Usuários, auditoria, pedidos de dados, anonimizar | admin, papeleiro | P22 |

**Regras para toda tela:** o próximo passo em destaque; ação sem volta pede confirmação e explica a consequência; 409 recarrega e avisa; 422 marca o campo; 429 e 503 mostram a espera; ações de dinheiro e estoque mandam `Idempotency-Key` gerada ao abrir o formulário e repetida na nova tentativa; o que foi digitado não se perde; texto do cliente nunca como HTML; o dinheiro exibido vem do servidor.

**PWA:** manifesto e ícone do tema no P2. Sem cache de dados autenticados.

## 5. Pacotes

Todo pacote: branch `sprint/s12-front`, PR próprio, testes no celular e no computador, axe sem violação e documento atualizado. CA novos a partir de CA224, todos **Propostos**.

### P1 · Base, tema neutro e navegação por papel
`modulo:front`, `tipo:historia`. Tokens, fontes, componentes, layout, menu dos cinco papéis, telas que já existem no novo visual, sem mudar ids, rótulos e seletores dos e2e. Vitest e Testing Library no projeto e no CI.

**Feito (31/12/2026, versão 1.69).** Decisões propostas: menu só com telas que já existem (cliente, financeiro e admin sem menu até P5, P11, P15 e P22); azul mantido no tema neutro, com foco âmbar escuro (o amarelo não chegava a 3:1); abas como links com `aria-current`; blocos do AG Grid e do Three acima de 500 kB, baixados só quando a tela abre. `tema_sem_rolagem_lateral` é conferido no Playwright.

- CA224: Dado cada papel, quando entra, então o menu mostra só as suas telas e o endereço direto de outra é recusado sem chamar a API. Testes: `menu_por_papel`, `rota_protegida_sem_chamada`.
- CA225: Dadas as telas existentes no tema neutro, quando abertas a 360 e a 1280 px, então não há rolagem lateral, os alvos têm 44 px, o foco é visível e o contraste passa. Testes: `tema_sem_rolagem_lateral`, `axe_telas_base`.

### P2 · CSP, espera e testes de fluxo no CI
`modulo:front`, `tipo:tarefa`. CSP do site (cabeçalho no `preview` e no futuro proxy; o AG Grid injeta estilo: usar nonce ou `style-src 'unsafe-inline'`), `Retry-After` em `api/cliente.ts`, manifesto da PWA, correção do BUG24 e job de Playwright no CI com o `docker compose`.

- CA226: Dada uma resposta 429 ou 503 com `Retry-After`, quando a ação falha, então a tela mostra a espera, mantém o digitado e não repete sozinha. Testes: `espera_429_mostrada`, `digitado_preservado`.
- CA227: Dado o site compilado, quando se usa login, 3D, fotos e grade, então nada é bloqueado pela CSP e não há `unsafe-eval` nem origem de terceiros. Testes: `csp_sem_violacao`, `esquema_sem_rotas_de_teste`.

**Feito (31/12/2026, versão 1.70).** Decisões propostas: CSP com `style-src 'unsafe-inline'` (o AG Grid cria `<style>`); 429 e 503 mostram a espera, sem repetir sozinhos; sem service worker; o gerador de tipos retira as rotas `/teste/` e o CI compara o `esquema.d.ts`; o CI roda o Playwright no `vite preview`, com limites de taxa em 1000; `csp_sem_violacao` é pulado no `npm run dev`. A CSP com fotos é conferida no P7.

### P3 · Tema configurável da papelaria
`modulo:front`, `tipo:historia`. ADR S12-1: migração `papelaria.tema jsonb` (versão e `xmin`), `GET /api/v1/tema` público, `PUT` do papeleiro, logotipo PNG, JPEG ou WebP regravado (sem SVG), tela "Aparência" com importação, prévia e restaurar.

- CA228: Dado um `tema.json` válido e um logotipo, quando o papeleiro salva, então cores, fontes e logotipo valem também na tela de entrada. Testes: `tema_salvo_aplica`, `tema_publico_sem_login`.
- CA229: Dado um tema com chave desconhecida, cor inválida, fonte fora da lista ou arquivo que não é imagem, quando salva, então 422 e nada muda; sem tema, vale o neutro. Testes: `tema_invalido_422`, `sem_tema_usa_neutro`, `tema_sem_papeleiro_403`.

**Feito (31/12/2026, versão 1.71).** Decisões propostas: um `PUT` só, para nada mudar se o logotipo for recusado; a versão é o `xmin` da papelaria; sem tema, a API devolve `{"versao_formato":1}`; logotipo em PNG de até 800 px (envio até 2 MB); a tela descarta, com aviso, os campos do arquivo que o site não usa; manifesto fixo, com o `theme-color` trocado pela tela; CSP com a API em `img-src` (RN168 a RN170).

### P4 · Configurações da papelaria
`modulo:cadastros`, `tipo:historia`. Dados, percentual do sinal, prazo das fotos, texto de confirmação, regras de cancelamento, formas de pagamento e parcelas.

- CA230: Dado o texto dos termos alterado, quando salva, então a tela avisa antes que a versão sobe e mostra a nova. Testes: `termos_confirma_nova_versao`, `config_409_recarrega`.

**Feito (31/12/2026, versão 1.72).** Decisões propostas: página única, sem abas; regras de cancelamento e termos no mesmo campo `textoTermos`; cada forma de pagamento salva sozinha; parcelas só no crédito; lembrete do sinal e anos de guarda na tela, porque o `PATCH` os exige; no 409, mantém o digitado e, se outra pessoa mudou os termos, mostra o texto do servidor e trava o Salvar até escolher "Manter o meu" ou "Usar o do servidor"; a tela recusa apagar termos já salvos; nunca escritos, salva o resto sem criar versão e avisa (questão 34). Testes: `config_409_termos_alheios_mostrados`, `termos_vazios_recusados`, `salva_dados_com_termos_ainda_vazios`.

### P5 · Catálogo e personalizador para o cliente
`modulo:pedidos`, `tipo:historia`. Modelos sem login, papel do modelo na resposta pública (sem custo), montagem guardada no aparelho até o login, papel "cliente" nas rotas do site, etapas do cap. 9, 3D carregado só quando a prévia aparece.

- CA231: Dado um visitante, quando monta um caderno e entra para salvar, então a montagem vai para o rascunho sem perda. Testes: `montagem_sem_login_vira_pedido`, `catalogo_publico_sem_custo`.
- CA232: Dado um celular de 360 px em 4G simulado, quando abre o personalizador, então fica pronto em até 3 s (RNF03; meta, com a medida registrada) e o Three.js não entra no pacote inicial. Testes: `personalizador_tempo`, `three_fora_do_pacote_inicial`.

**Feito (31/12/2026, versão 1.73).** Decisões propostas: preço inicial é o preço base; cartões sem imagem; wire-o na etapa Miolo; textos e foto "em breve" (P6 e P7); na volta do login o rascunho grava sozinho e salvar de novo troca o mesmo; a página inicial ganhou "Ver os modelos"; sair apaga as montagens salvas; o papeleiro não salva pelo catálogo (RN171, RN172). Medida do RNF03 (360 px, 4G simulado, 3D por software): opções em 1,96 s; 3D em 5,0 a 5,2 s. Rascunho duplicado se a rede cair depois do POST: tolerado, rever no P8. Ressalvas: com opção de desconto, o preço pode ficar abaixo do "A partir de"; login cancelado deixa `maunz:salvar`, e um login depois, na mesma aba, grava o rascunho sozinho.

### P6 · Editor 2D de textos (#20, #29)
`modulo:pedidos`, `tipo:historia`. Editor sobre a face em milímetros, com as regras de `textos.js` em TypeScript só para resposta rápida; o servidor decide. Envia `caixa` medida e x/y resolvidos das posições automáticas (pendência da S9 P4). Arquivos das fontes dos textos no servidor e no site, iguais. Conferir as faixas de opacidade e espaçamento contra o protótipo. Arrastar tem botões e teclado. Corrige as repetições do #29.

- CA89: Textos salvos voltam iguais em outro aparelho (agora na tela). Testes: `textos_reabrem_iguais`; cobre CA03, CA17, CA18, CA22 a CA24.
- CA233: Dado só o teclado ou botões, quando move, gira e redimensiona um texto, então chega ao mesmo resultado do arraste, com o valor anunciado. Testes: `texto_por_teclado`, `sem_status_vazio`.

**Feito (01/01/2027, versão 1.74).** Decisões propostas: alças de tamanho e giro, com os mesmos botões; lista Direção; aviso de leitura (RF16); prévia 500 ms depois; desfazer só de texto apagado; tamanho gravado já reduzido; 3D menor no celular nessa etapa; nove fontes do protótipo (questão 18), pela migração `FontesDaCapa`; x/y enviados em toda posição e usados na ficha. Fecha #20 e #29. Pendências em `andamento.md`.

### P7 · Foto de fundo e qualidade (#34)
`modulo:pedidos`, `tipo:historia`. Envio, recorte, ampliação, aviso de prazo de guarda e aviso de dpi com a conta certa (o zoom divide).

- CA234: Dada uma foto ampliada, quando a resolução no tamanho impresso fica em 199,9 ou 200 dpi, então o aviso da tela concorda com a recusa do servidor. Testes: `dpi_bordas_199_9_e_200`, `dpi_com_zoom`.
- CA235: Dada uma foto a enviar, quando é escolhida, então o prazo de guarda aparece antes do envio e o limite (429) mostra a espera. Testes: `aviso_de_prazo`, `envio_429`.

**Feito (01/01/2027, versão 1.75).** Decisões propostas (RN173, RN174): enviar exige conta; rascunho com foto borrada grava e o envio é recusado; zoom até 3 na tela (10 no servidor); foto na maior área de imagem de cada face; sair apaga as montagens com foto; a equipe envia em Pedidos. Rota pública `GET /api/v1/papelaria/fotos`. Fecha #34.

### P8 · Resumo, envio e Meus pedidos
`modulo:pedidos`, `tipo:historia`. Resumo do servidor, conferência, envio, lista com próximo passo e filtro por situação (complemento de servidor).

- CA236: Dado um preço que mudou desde o resumo, quando envia, então a tela mostra o total novo e pede nova conferência. Testes: `envio_preco_mudou`, `meus_pedidos_proximo_passo`.

**Feito (01/01/2027, versão 1.76).** Decisões propostas: resumo na etapa Resumo depois de salvar o rascunho; `/meus-pedidos/:id` confere e envia o rascunho (pedido completo no P9); em qualquer 409 o resumo é relido, mostra o total antigo e o novo e desmarca a conferência; no rascunho devolvido, "Apagar" aparece e o servidor recusa com a mensagem dele; quem também é papeleiro vê um só "Pedidos" no menu. A versão do pedido basta contra o envio repetido.

### P9 · Acompanhamento e pagamento do cliente
`modulo:receber`, `tipo:historia`. Pedido com 3D da versão vigente, situação, entrega prevista, sinal e saldo, aceite dos termos e comentários. O pagamento acontece fora do sistema: a tela mostra valores e formas combinadas com a papelaria, sem cobrar.

- CA237: Dado um pedido aguardando sinal, quando o cliente abre, então vê valor, quando pagar (RN39: sinal sem vencimento) e termos, e após aceitar vê a data do aceite. Testes: `cliente_aceita_termos`, `pedido_de_outro_404`.

**Feito (01/01/2027, versão 1.77).** Decisões propostas: UC25; o devolvido mostra o comentário e não tem "Apagar"; "Ver o pedido" nos enviados; um 3D por vez; campo `devolucao` e rota `GET /api/v1/formas-pagamento/aceitas` (só nome e parcelas). A fazer (proposto): a prévia usa o catálogo de agora. Copiar `opcao.valor` para `item_opcao.valor` (jsonb, nulo nos antigos, que seguem pelo catálogo; sem preencher, o gatilho de versão aceita impede); devolver `valor` em `EscolhaResposta` e `medidas` e `espessuraFolhaMm` da cópia em `ItemResposta`; a tela monta a peça com isso.

### P10 · Solicitar alteração
`modulo:pedidos`, `tipo:historia`. Personalizador com a versão atual ou "Quero algo diferente", confirmar ou recusar a proposta, retirar, cancelar. Inclui a leitura dos itens propostos no servidor.

- CA238: Dada uma proposta com preço ou prazo novo, quando o cliente abre, então vê antes e depois e só então confirma ou recusa. Testes: `proposta_antes_e_depois`, `retirar_sem_resposta`.

**Feito (01/01/2027, versão 1.78).** Decisões propostas: o personalizador não grava itens (vai descrição de até 1000 caracteres e a foto nova); cancelamento com motivo e diálogo; em produção, falar com a papelaria; o 409 relê sem perder o digitado; `itensPropostos` só em `aguardando_cliente`. Lacuna: BUG30, complemento de servidor no P13.

### P11 · Minha conta e privacidade
`modulo:privacidade`, `tipo:historia`. Dados, cópia, exclusão, política de privacidade (texto da papelaria) e correção do BUG01 (409 com explicação).

- CA239: Dado um cliente com conta, quando pede cópia ou exclusão, então vê a situação do pedido e baixa o ZIP quando pronto; sem e-mail confirmado, vê como confirmar. Testes: `copia_baixa`, `exclusao_pendente`, `mesmo_email_outro_sub_nao_da_500`.

**Feito (01/01/2027, versão 1.79).** Decisões propostas: `/minha-conta` só do cliente; nome e e-mail só para leitura; cópia já pedida mostra "Baixar ZIP" (gerado na hora); política em `papelaria.texto_privacidade`; BUG01 responde 409 sem vincular contas. A política também tem a página pública `/privacidade`, com link nas páginas iniciais (`privacidade_sem_login`).

### P12 · Pedidos e avaliação (equipe)
`modulo:pedidos`, `tipo:historia`. Lista com filtros, 3D, escolhas, qualidade das fotos, aceitar com prazo, devolver, cancelar e lançar pedido de balcão ou WhatsApp.

- CA240: Dado um pedido mudado por outra pessoa, quando o papeleiro aceita, então a tela avisa (409), mostra a versão nova e não aceita sozinha. Testes: `aceite_409_recarrega`, `fila_por_situacao`.

**Feito (01/01/2027, versão 1.80).** Decisões propostas: sem rota nova para remarcar a entrega; nenhum custo nas telas de pedidos; devolução com ajuste opcional (vazio mantém o atual); rascunho da equipe com "Conferir e enviar"; devolvido é cancelado, não apagado. Remarcação à mão proposta para o P14.

### P13 · Avaliar solicitação de alteração
`modulo:pedidos`, `tipo:historia`. Antes e depois, diferença de preço, alerta de insumos comprados (RN131), aceitar, negar ou propor.

**Feito (01/01/2027, versão 1.81).** Decisões propostas: RN175 e RN176; seção em "Avaliar pedido", também para o cancelamento; sem prévia de preço do servidor para itens refeitos pela papelaria. BUG30 corrigido.

Complemento de servidor (proposto, BUG30): `solicitacao.itens` (jsonb com `versao_formato`) e `itens` opcional na criação da solicitação; `itens` opcional na resposta, que monta a versão proposta com eles, recalcula preço e consumo e sempre espera o cliente. A tela do papeleiro abre o personalizador com os itens pedidos.

- CA241: Dada uma solicitação com compra já feita, quando o papeleiro avalia, então o alerta aparece antes das ações. Testes: `alerta_compra_antes_da_resposta`, `propor_preco_e_prazo`.

### P14 · Produção
`modulo:producao`, `tipo:historia`. Fila, prioridade, ficha (baixar e imprimir), iniciar, pronto e entregue.

Complemento de servidor (proposto): `PATCH /api/v1/pedidos/{id}/entrega-prevista` `{ data, versao }`, só do papeleiro, em `sinal_pago`, `em_producao` e `pronto`; data não pode ficar no passado; atualiza a entrega prevista e o vencimento do saldo em aberto; versão antiga ou outra situação, 409; avisa o cliente. Estorno que descobre o sinal descarta a data (RN71). Pede RN e CA novos.

- CA242: Dado um pedido sem o pagamento exigido, quando avança, então a tela diz o que falta; ao iniciar, confirma a baixa e mostra os alertas. Testes: `fila_ordem_na_tela`, `ficha_baixa_pdf`, `iniciar_confirma_baixa`.

**Feito (01/01/2027, versão 1.82).** Remarcação da entrega Definida em 31/12/2026 (RN177); o desenho da rota é Proposto (RN178, CA251 a CA253). Sem migração. A confirmar num aparelho real: abrir e imprimir a ficha em aba nova.

### P15 · Cobranças e recebimentos
`modulo:receber`, `tipo:historia`. Em aberto, registrar com forma e parcelas, saldo, estorno e devolução.

- CA243: Dado um recebimento enviado duas vezes (toque duplo ou nova tentativa), quando o servidor responde, então há um só lançamento e a tela mostra o saldo novo. Testes: `toque_duplo_um_recebimento`, `estorno_pede_motivo`.

**Feito (01/01/2027, versão 1.83).** Só a web: `/cobrancas` e `/cobrancas/:pedidoId`. Decisões propostas: em aberto junta vencidas e a vencer; sem filtro por cliente; número e nome vêm da lista; valor diferente confirmado pelo 422, com a mesma chave; devolução só com excedente ou pedido cancelado; "Abrir o pedido" só para o papeleiro.

### P16 · Compras
`modulo:compras`, `tipo:historia`. O que comprar, montar, enviar, copiar para o WhatsApp, receber tudo ou parte, "compra já recebida" (criar, enviar, receber) e embalagem no insumo.

- CA244: Dada uma falha no meio de "compra já recebida", quando a tela volta, então mostra em que passo parou e continua sem duplicar. Testes: `compra_ja_recebida`, `retoma_sem_duplicar`, `texto_para_copiar`.

**Feito (01/01/2027, versão 1.84).** Só a web: `/compras`, `/compras/nova`, `/compras/recebida`, `/compras/:id` e `/compras/:id/editar`, e quantidade por embalagem no insumo. Decisões propostas: criar compra segue sem `Idempotency-Key` (andamento no aparelho, com referência na observação); enviar segue a situação e receber repete a chave; texto do WhatsApp sem preço nem observação; pedidos da sugestão ligados, com caixa para desligar.

### P17 · Estoque e inventário
`modulo:estoque`, `tipo:historia`. Saldo com destaque do baixo, extrato, saída, perda, sobra, estorno e contagem no celular.

- CA245: Dada uma contagem pela metade no celular, quando a página recarrega, então o digitado continua; se o saldo mudou (409), a tela lista os itens. Testes: `contagem_sobrevive_recarga`, `contagem_409_lista`.

**Feito (01/01/2027, versão 1.85).** Só a web: `/estoque`, `/estoque/:id` e `/estoque/contagem`. Decisões propostas: contagem no `localStorage`, por usuário; no 409, "Conferi, está certo" ou redigitar; chave e `contadoEm` repetidos enquanto nada muda; estorno sem chave (o 409 relê); item em branco fora; extrato de 50 em 50; saldo do insumo vindo da lista.

### P18 · Contas a pagar
`modulo:financeiro`, `tipo:historia`. Lista, despesa com parcelas, pagar, estornar, cancelar e categorias.

- CA246: Dada uma conta parcial e vencida, quando aparece na lista, então mostra as duas coisas e o histórico de pagamentos. Testes: `selo_vencida_e_parcial`, `pagar_sem_duplicar`.

**Feito (01/01/2027, versão 1.86).** Só a web: `/contas-pagar` e `/contas-pagar/categorias`. Decisões propostas: tudo na lista (não há GET de uma conta); começa em "Em aberto", 20 por página; pagamento já com o que falta; cancelar só sem pagamento ativo; categorias listam e cadastram; financeiro lança sem fornecedor. Fica para o pacote seguinte (P18b, só a web): editar a conta sem pagamento (`PATCH`, UC22 passo 2) e renomear ou desativar categoria. Dívida: `POST /contas-pagar` sem `Idempotency-Key`.

### P18b · Editar conta e categoria
`modulo:financeiro`, `tipo:historia`. Proposto. `PATCH /contas-pagar/:id` (com `versao`, 409 relê) e `PATCH /categorias-despesa/:id`. Importa porque a conta da compra nasce com vencimento sugerido (RN147).

- CA254: Dada uma conta de compra sem pagamento, quando o vencimento é corrigido, então a lista mostra a data nova, o fornecedor não muda, e conta com pagamento não oferece Editar. Testes: `editar_conta_vencimento`, `editar_conta_409_rele`, `editar_categoria`.

**Feito (01/01/2027, versão 1.87).** Só a web. Decisões propostas: "Editar" só em conta aberta; edita vencimento, descrição, categoria, fornecedor e valor; na compra, avisa que o vencimento foi sugerido e não troca o fornecedor (o servidor ainda aceita: a corrigir); o financeiro mantém o fornecedor atual; categoria sem versão.

### P19 · Caixa e fluxo
`modulo:financeiro`, `tipo:historia`. Caixa do mês, lançamento avulso e estorno, fluxo por semana (a tela agrupa).

- CA247: Dado um período, quando se abre o caixa, então saldo anterior, movimentos e saldo final batem com o servidor e o fluxo agrupa por semana sem perder centavos. Testes: `caixa_do_mes`, `fluxo_por_semana_centavos`.

**Feito (01/01/2027, versão 1.88).** Só a web: `/caixa` e `/caixa/fluxo`, para papeleiro e financeiro. Decisões propostas: o fluxo (RN156) entra junto, por semana, com 8 semanas por padrão; semanas cortadas nas pontas do período e só as com movimento; só o lançamento avulso se estorna aqui; categoria opcional; soma em centavos inteiros.

### P20 · Painel
`modulo:relatorios`, `tipo:historia`. Início da equipe.

- CA248: Dado um papel, quando abre o painel, então os blocos nulos não aparecem e cada número leva à lista correspondente. Testes: `painel_por_papel`, `painel_leva_a_lista`.

**Feito (01/01/2027, versão 1.89).** `/` da equipe, sem migração; no servidor, `recorte` em `GET /pedidos`. Decisões propostas: não há papel de produção; o financeiro vê as vendas sem link (o P21 pode ligar ao relatório); sem pendência, aviso e os números continuam; situações com zero ocultas.

### P21 · Relatórios
`modulo:relatorios`, `tipo:historia`. Vendas, pedidos e consumo, com período e exportação em CSV.

- CA249: Dado um período de mais de 366 dias ou invertido, quando consulta, então a tela marca o campo; o CSV baixado tem as mesmas linhas da tela. Testes: `periodo_invalido`, `csv_confere_com_tela`.

**Feito (01/01/2027, versão 1.90).** Só a web: `/relatorios`. Decisões propostas: papeleiro vê os três, financeiro só vendas, estoque só consumo; o CSV é o do servidor; abaixo de 900 px cada linha vira um bloco; o painel mantém os links às listas e ganha o do relatório de vendas do mês.

### P22 · Usuários, auditoria e pedidos de dados
`modulo:usuarios`, `tipo:historia`. Lista de usuários (papéis são mudados no Keycloak), auditoria com filtros, fila dos titulares, recusa, cópia e anonimização.

- CA250: Dado um cliente, quando o papeleiro vai anonimizar, então a tela explica o que se perde e o que fica e exige confirmar o nome. Testes: `anonimizar_exige_confirmacao`, `auditoria_filtra`, `usuarios_so_admin`.

**Feito (01/01/2027, versão 1.91).** `/lgpd`, `/usuarios` e `/auditoria`, e cópia e anonimização no cadastro do cliente (RN75); no servidor, filtros `usuarioId` e `acao` na auditoria, sem migração. Decisões propostas: na fila, cópia e anonimização só na exclusão pendente; o nome digitado confere sem diferenciar maiúsculas nem espaços nas pontas; link do Keycloak a partir de `VITE_KEYCLOAK_URL`; sem `Idempotency-Key`; anonimizar só com o papel papeleiro. Dívida: repetir pela tela a remoção da conta pendente no Keycloak. **Com o P22, o front terminou.**

## 6. Testes e acessibilidade

- **Componentes (Vitest e Testing Library):** `web/src/**/*.test.tsx`; API simulada com os tipos de `esquema.d.ts`. Cobrem componentes, formatação, validação, estados de erro e `aplicarTema`.
- **Fluxos (Playwright, `web/e2e/`):** projetos `celular` (360 px) e `computador` (1280 px) que já existem. Fluxos principais: montar, enviar, aceitar, sinal, produção, pronto, entrega; alteração com proposta; compra até o estoque; despesa até o caixa. Dados criados pela API, só de teste.
- **Acessibilidade (RNF06, WCAG 2.2 AA):** `@axe-core/playwright` em cada tela; teclado e foco; arraste com alternativa; alvos de 44 px; erro ligado ao campo; situação nunca só por cor; `prefers-reduced-motion`; zoom de 200%; o 3D tem descrição em texto das escolhas.
- **Servidor:** cada complemento ganha teste xUnit, inclusive o de permissão.
- **Manual:** um celular Android e um iPhone reais nos pacotes P5 a P10.

## 7. Integrações

Keycloak (cadastro e papéis; `redirect` para as telas novas), armazenamento S3 (logotipo e fotos, CORS e origem na CSP), API (tipos regenerados a cada complemento), GitHub Actions (Vitest e Playwright).

## 8. Questões

1. **Em aberto:** a papelaria aprova cores, fontes e tom de voz? Há logotipo em SVG ou PNG sem fundo?
2. **Em aberto (usuário):** aceita o ADR S12-1 (tema no banco, importado pela tela)?
3. **Em aberto (questões 18 e 23 do documento):** quais fontes o cliente pode usar na capa? Sem isso, o P6 usa as do protótipo.
4. **Em aberto (questão 34):** texto das regras de cancelamento; e o texto da política de privacidade.
5. **Em aberto:** como o cliente paga o sinal (chave Pix na tela, ou só "combine com a papelaria")? Proposto: só o aviso.
6. **Em aberto (usuário):** o documento prevê sessão em cookie `HttpOnly` (13.1), mas o site guarda o token no `sessionStorage`. Trocar exige um intermediário de login no servidor. Proposto: manter, com CSP, e corrigir o documento, ou abrir um pacote antes de publicar.
7. **Em aberto:** o papeleiro atende também pelo celular? Muda o peso das telas da equipe a 360 px.
8. **Em aberto:** criar a etiqueta `modulo:front` para o P1 a P3 (proposta).

## 9. Riscos

- Sprint grande (22 pacotes): dá para entregar ao usuário depois do P11 (cliente) e do P15 (ciclo do pedido com dinheiro).
- Os complementos de servidor (P3, P5, P8, P10) podem crescer; o dev confirma as rotas antes de cada tela.
- Editor de textos: medida na tela diferente da ficha. Mesmas fontes e medidas em milímetros dos dois lados.
- 3D, fontes e foto no celular fraco estouram o RNF03 (a medida no computador já deu de 3,1 a 4,1 s).
- Repositório público: nome e logotipo da papelaria não podem entrar em código, teste, captura nem exemplo. Capturas do documento usam o tema neutro.
- Mudar o visual quebra os e2e e o `telas.js`: manter rótulos e ids no P1.

# Marco: caderno wire-o com interface para celular (18/12/2026)

Retrato completo do protótipo e da documentação no momento em que o usuário aprovou a versão com etapas, imagem de fundo e tassel por fora do wire-o: "perfeito, substitua o backup por essa versão". Substitui o marco de 17/12/2026 (caderno wire-o, DOCX 1.7), que foi apagado a pedido do usuário. Use esta pasta para voltar a este estágio se uma mudança futura der errado.

- Protótipo: `prototipo/caderno-3d.html` (abre direto no navegador, sem internet).
- Documento de desenvolvimento: `documentacao/Maunz-documento-de-desenvolvimento.docx`, **versão 1.11**, 58 páginas.
- Esquema do banco: `documentacao/esquema.sql`.
- Telas de referência: `telas/`.

## 1. Conteúdo da pasta

| Caminho | O que é |
|---|---|
| `prototipo/src/` | Código-fonte do protótipo (9 arquivos) |
| `prototipo/caderno-3d.html` | Protótipo compilado, arquivo único (~1 MB) |
| `prototipo/build.mjs`, `package.json`, `package-lock.json` | Compilação com esbuild; Three.js 0.187 |
| `prototipo/README.md` | Descrição do protótipo neste estágio |
| `documentacao/Maunz-documento-de-desenvolvimento.docx` | Documento gerado, versão 1.11 |
| `documentacao/esquema.sql` | Esquema PostgreSQL gerado |
| `documentacao/fonte/` | Fontes que geram o DOCX e o SQL (sem `node_modules` e `saida`) |
| `caderno-96-folhas.xlsx` | Cópia formatada da planilha da papelaria (abas Caderno, Dúvidas e Original) |
| `cores-e-imagens.md` | Regras de cores, imagens e cuidados de produção neste estágio |
| `telas/` | Capturas: 2D e 3D com imagem de fundo na frente, textos e todos os adicionais (`2d-*`, `3d-*`); celular nas etapas Capa, Textos, Adicionais e Resumo (`celular-*`) |
| `SHA256SUMS` | Somas de verificação de todos os arquivos desta pasta |

## 2. O caderno

Decidido pelo usuário em 17/12/2026, a partir da planilha da papelaria. O que é **estimativa** ainda precisa ser medido ou confirmado pela papelaria.

| Item | Valor | Situação |
|---|---|---|
| Encadernação | Só wire-o. Não há lombada | Definido |
| Tamanho | A5: capa e contracapa de 14,5 × 21,5 cm | Definido |
| Outros tamanhos | Proporcionais ao A5, arredondados para terminar em 0,5 cm (ex.: 10,5 × 15,5 e 20,5 × 30,5) | Definido, fase seguinte |
| Folha do miolo | 14 × 21 cm | Estimativa (a papelaria informou só a capa) |
| Miolo | 96 folhas; 75 g ou 90 g; pautado ou liso nas duas gramaturas | Definido |
| Espessura da folha | 0,10 mm (75 g) e 0,11 mm (90 g) | Estimativa |
| Capa e contracapa | Papelão de 1,9 mm | Definido |
| Impressão | Sempre imagem ou cor única; colorida ou preto e branco | Definido |
| Imagem própria | Uma imagem de fundo na frente e outra no verso, no lugar da estampa e da cor, com zoom, posição e opção de ocupar a capa toda | Definido |
| Fotos soltas por cima da capa | Não há: fotos entram só como imagem de fundo | Definido |
| Folha glossy | 115 g, opcional, dá o brilho | Definido |
| BOPP | Brilhante (padrão) ou fosco | Definido |
| Wire-o | 5/8" (15,9 mm), 7/8" (22,2 mm), 1 1/8" (28,6 mm, padrão), 1 1/4" (31,8 mm); só branco; 19 cm de comprimento | Definido |
| Furos | 16, quadrados de 0,8 mm, **um para cada argola do wire-o**, ao longo dos 19 cm, centralizados na altura | Definido |
| Distância entre furos | 190 ÷ 16 = 11,875 mm; primeiro e último a 18,4 mm das bordas | Consequência da regra acima |
| Distância do furo à borda do lado do wire-o | 5 mm | Estimativa |
| Mudar a quantidade de furos | Tarefa da fase seguinte | Definido |
| Elástico | Opcional; azul-escuro; rolo de 10 m cortado por caderno; 2 ilhós com 2 arruelas na contracapa | Definido |
| Largura do elástico | 7 mm (elástico chato nº 12, médias da internet) | Estimativa |
| Posição do elástico | Faixa vertical a 18 mm da borda de abertura; ilhós a 15 mm das bordas de cima e de baixo | Estimativa |
| Adicionais | Elástico, tag espelhada, tassel, letra do nome, 4 ponteiras, saco plástico; todos opcionais | Definido |
| Dependências | Tag exige elástico; letra exige tassel | Definido |
| Aparência dos adicionais | Modelada a partir de fotos da internet, "apenas para começarmos" | Provisória |

### Cálculos

- **Grossura** = folhas × espessura da folha + 2 × papelão.
  - 75 g: 96 × 0,10 + 3,8 = **13,4 mm**. 90 g: 96 × 0,11 + 3,8 = **14,36 mm**.
- **Corte do elástico** = altura da capa + 2 × grossura + 2 × 15 (ilhós até a borda) + 2 × 15 (sobra para prender) − 30 (tensão).
  - 75 g: 215 + 26,8 + 60 − 30 = **271,8 mm (~27,2 cm)**. 90 g: **273,7 mm**.
  - Antes eu tinha estimado ~28 cm de cabeça; o valor que vale é o da fórmula.
- **Arte aberta** = 2 × 145 = 290 mm (verso à esquerda, frente à direita).

## 3. Como o protótipo se comporta

### Painel em etapas

Uma etapa de cada vez, com abas (setas do teclado também trocam) e o botão **Continuar: próxima etapa**. A câmera vai até a parte do caderno da etapa (Miolo abre o caderno). No celular (até 820 px), o 3D fica fixo no alto, com 44% da tela, e as abas ficam fixas logo abaixo; o título "Monte seu caderno" some da tela (continua para leitores de tela).

1. **Capa**
   - **Imagem de fundo (opcional):** uma linha para a frente e outra para o verso, com miniatura da face, **Escolher imagem** / **Trocar** e **Tirar**. Ao escolher, abre **Ajustar zoom e posição**:
     - **Ocupar a capa toda** (marcado por padrão): o zoom vai de 1 a 3 e a imagem sempre cobre a face.
     - Desmarcado: o zoom pode descer até a imagem aparecer inteira; a sobra fica branca.
     - **Para os lados** e **Para cima e para baixo** (−1 a 1) e **Centralizar**.
     - Aviso de nitidez considerando o zoom: abaixo de 300 dpi "pode perder um pouco de nitidez"; abaixo de 200, "vai sair borrada".
     - Com imagem nas duas faces, estampa e cor ficam desmarcadas e desativadas ("Cor: não precisa"); com imagem numa face só, valem para a outra.
   - Estampa: Ramos, Flores, Poá, Listras, Cor única.
   - Cor: seis bolinhas grandes numa linha (Petróleo, Rosa antigo, Mostarda, Lavanda, Oliva, Grafite); o nome aparece no título.
   - Impressão: Colorida, Preto e branco.
   - Acabamento: Película BOPP (Brilhante, Fosco) e Folha glossy (Com, Sem).
2. **Textos:** botão **Abrir a capa para editar**; em cada face, **Adicionar texto** e a lista dos textos. Não há **Adicionar imagem**.
3. **Miolo:** Papel (75 g, 90 g), Folhas (Pautado, Liso) com "96 folhas. Grossura do caderno: X mm.", Wire-o (quatro medidas; "Na dúvida, fique com 1 1/8\", o padrão.").
4. **Extras (Adicionais):** um cartão por adicional, com caixa de marcar e explicação curta. O dependente fica desativado com "Precisa do elástico" ou "Precisa do tassel". Tirar o elástico tira a tag; tirar o tassel tira a letra. Marcar "Letra do nome" abre o campo da letra. Com elástico, mostra "Corte do elástico: cerca de X cm."
5. **Resumo:** lista Capa, Impressão, Acabamento, Frente, Verso, Miolo, Wire-o e Adicionais; comparação com caneta de 14 cm; o que a papelaria define; aviso de variação de cor.

No computador, o botão **Editar capa** fica junto das vistas 3D; no celular, só na etapa Textos.

### Vistas 3D

| Vista | Posição da câmera (direção) | Caderno |
|---|---|---|
| Frente | (0,42; 0,22; 1) | Fechado |
| Wire-o | (−1; 0,3; 0,55) | Fechado |
| Verso | (−0,3; 0,16; −1) | Fechado |
| Aberto | (0,02; 0,2; 1) | Capa girada −2,75 rad em volta do arame |

### Montagem 3D (`src/caderno.js`, função `montar`)

- Contracapa, miolo e capa alinhados pelo lado do wire-o (esquerda da frente). Miolo de 140 × 210 mm encostado nesse lado.
- **Wire-o:** para cada furo, um par de argolas brancas (toro de raio = diâmetro ÷ 2, tubo de 0,35 mm), afastadas ±0,5 mm na vertical, no plano horizontal.
  - Centro do arame: `xc = xFuro − √(R² − (T/2)²)`, com `xFuro = −W/2 + 5 mm`.
  - A capa fica no grupo `dobradica`, centrado no arame; abrir é girar esse grupo.
- **Furos:** quadrados escuros de 0,8 mm na frente e no verso, na mesma altura de cada argola (`furosDoWireo` em `modelo.js`).
- **Elástico** (espessura 0,7 mm; o caderno sobe essa altura):
  - Fechado (`elasticoFrente`): faixa vertical na frente, passa por cima e por baixo do caderno.
  - Sempre: pontas de 15 mm na contracapa e 2 ilhós dourados.
  - **Aberto (`elasticoAtras`): a faixa sai da frente e fica esticada na contracapa, entre os ilhós. A tag vai junto.** A troca acontece quando a capa sai de perto da posição fechada.
- **Tag:** disco espelhado dourado de 3 cm sobre o elástico (a 38% da altura, de baixo).
- **Tassel** (grupo `tassel`):
  - Laço do cordão em volta do arame na **primeira argola** (a de cima). O cordão sai **para fora** em diagonal (0,8 cm além do arame, 1,2 cm para baixo), e a tampa dourada e a franja clara de 6 cm pendem ali, **sem atravessar as argolas de baixo** (`TASSEL_FORA` em `caderno.js`).
  - O grupo gira com o ângulo na argola (`rotation.y = −ângulo`), então o "para fora" acompanha o arame.
  - **Fica sempre preso ao arame.** Fechado, pende do lado de fora da argola (ângulo π). Ao abrir, desliza pela argola até o ponto mais próximo da contracapa (ângulo 3π/2), acompanhando a abertura da capa.
- **Letra do nome:** placa com a inicial dourada, presa ao tassel.
- **Ponteiras:** triângulos dourados de 12 mm nos 4 cantos do lado de abertura (capa e contracapa).
- **Acabamento** (material da arte):
  - BOPP brilhante com glossy: rugosidade 0,32, verniz 1 (rugosidade do verniz 0,05), reflexo 0,5.
  - BOPP brilhante sem glossy: 0,45, verniz 1 (0,15), reflexo 0,5.
  - BOPP fosco: 0,85, sem verniz, reflexo 0,15.
  - Reflexos dos metais e do brilho vêm de um `RoomEnvironment` com PMREM.
- O caderno é remontado quando muda a combinação de gramatura, wire-o, adicionais ou letra. Mudanças só de arte atualizam a textura.
- **Imagem de fundo:** desenhada na arte de cada face por `desenharImagemDeFundo` (`arte.js`), por baixo dos textos; a mesma função desenha o fundo do editor 2D e as miniaturas.
- Tocar num texto no 3D abre a edição em 2D.

### Editor 2D (`src/editor2d.js`, `src/arte.js`, `src/textos.js`)

- Abas Frente e Verso. Até 10 textos por face, sempre acima da imagem de fundo. O código das imagens soltas continua em `editor2d.js` e `textos.js`, mas não há botão para criá-las.
- Ações: adicionar texto, mover, redimensionar, girar, escrever, estilos, duplicar, ordem das camadas, excluir, desfazer e refazer.
- Por cima da arte, só como referência (não entram na impressão): furos, elástico, ilhós (no verso), tag e ponteiras. No verso o lado do wire-o fica à direita.
- Área segura dos textos: frente de 12 a 124 mm (sem elástico, até 139); verso espelhado, de 21 a 133 mm (sem elástico, a partir de 6); na vertical, de 6 a 209 mm.
- Preto e branco: a arte e os textos ficam em tons de cinza; elástico, furos e metais mantêm a cor.

## 4. Documentação neste estágio (versão 1.11)

- Seção 3.7 Caderno wire-o: RF48 a RF57.
- Regras RN25 a RN31 (corte do elástico, ilhós, furação seguindo o wire-o, wire-o, adicionais, outros tamanhos, preto e branco).
- Critérios CA25 a CA29.
- Itens que só valiam para a lombada ficaram como **Removido**: RF39, RN21, CA15, CA16, CA19. Os códigos não são reaproveitados.
- Seção 9.1 com os cálculos; 9.6 Wire-o, acabamento e adicionais (incluindo o comportamento do caderno aberto).
- Banco: faces só frente e verso; modelo com medidas da capa, folhas e furação (`espaco_furos_mm` = 11,88); item com `grossura_mm` e `corte_elastico_mm`; tabela `dependencia` entre opções. Testes do banco passando.
- RF58 (personalizador em etapas, **Proposto**) e RF59 (imagem de fundo com zoom, posição e ocupar a capa toda, **Definido**).
- RN32 (sem estampa e cor quando as duas faces têm imagem, **Definido**) e RN33 (como a imagem cobre a face, sobra branca e régua de dpi, **Proposto**).
- CA30 a CA32 (imagem de fundo).
- UC04 virou "Pôr imagem de fundo".
- Fotos soltas saíram: RF13, RF44, RF45, CA20 e CA21 ficaram como **Removido** ("fotos entram só como imagem de fundo (RF59)"); RF11, RF37, RF41, RF46, RN17, RN22 a RN24, CA17, CA18 e CA22 falam só de textos.
- Seção 12.3 com os princípios do celular; Figura 3 com três telas do celular; Apêndice B com o campo `fundos` (`arquivo_id`, `zoom`, `x`, `y`, `cobrir`).
- Histórico: 1.4 (caderno real), 1.5 (furos seguindo o wire-o), 1.6 (aberto: elástico na contracapa), 1.7 (tassel sempre preso ao arame), 1.8 (etapas para o celular), 1.9 (tassel por fora do wire-o e imagem de fundo), 1.10 (zoom e posição da imagem de fundo), 1.11 (fotos só como imagem de fundo).

## 5. Pontos em aberto neste estágio

Perguntas do capítulo 16 do DOCX que dependem da papelaria:

- 19: a que se referem os "0,25 cm entre furos" da planilha, já que os furos agora seguem o wire-o (11,9 mm entre eles).
- 20: confirmar que 14,5 × 21,5 cm é a capa e o tamanho da folha.
- 21: espessura real das folhas de 75 g e 90 g.
- 22: largura do elástico, posição dos ilhós, sobra para prender e tensão.
- 23: aparência real de tag, tassel, letra e ponteiras.
- 24: se o BOPP vai sempre, mesmo sem glossy.
- 25: se o cliente escolhe gramatura e pauta livremente.
- O furo de 0,8 mm aparece menor que o arame no 3D; vale conferir essa medida num caderno real.
- Sobra da imagem de fundo sem "Ocupar a capa toda": branca por decisão técnica (RN33, Proposto); pode virar a cor escolhida.
- As perguntas 19 a 25 e a do furo de 0,8 mm continuam com a situação antiga no DOCX; a atualização ficou oferecida e sem resposta.

Testado no navegador do computador (1280 px) e em tela de celular simulada (360 px, com toque), sem erros e sem rolagem para o lado. Não testado em celular físico.

## 6. Como voltar a este estágio

Feche o protótipo no navegador e, a partir da pasta `Maunz/`:

```bash
M=05-produto/marcos/2026-12-18-caderno-wireo
# Conferir que a cópia está íntegra
(cd $M && sha256sum -c SHA256SUMS --quiet)

# Protótipo
rm -rf 05-produto/prototipo/src
cp -r $M/prototipo/src 05-produto/prototipo/
cp $M/prototipo/{build.mjs,package.json,package-lock.json,caderno-3d.html,README.md} 05-produto/prototipo/
cp $M/cores-e-imagens.md 05-produto/

# Documentação (fontes, DOCX e SQL)
rsync -a $M/documentacao/fonte/ 06-documentacao/fonte/
cp $M/documentacao/Maunz-documento-de-desenvolvimento.docx $M/documentacao/esquema.sql 06-documentacao/
cp 06-documentacao/Maunz-documento-de-desenvolvimento.docx 06-documentacao/fonte/saida/entregue.docx
```

- A última linha mantém o `gerar.sh` funcionando: ele recusa gerar se o DOCX não for igual a `saida/entregue.docx`.
- `rsync -a` sem `--delete` não apaga arquivos criados depois do marco em `fonte/`; confira se algum deve sair.
- Para recompilar: `cd 05-produto/prototipo && npm install && npm run build`.
- Para regerar o DOCX: `bash 06-documentacao/fonte/gerar.sh` (precisa do Word no Windows). Depois de voltar, registre no `historico.js` uma nova versão dizendo que o projeto voltou a este marco.

# Protótipo: caderno wire-o em 3D

Mostra ao cliente como o caderno fica antes da produção. **Não salva pedidos** e não tem login.

## Marco salvo

O estágio aprovado em 18/12/2026 (caderno wire-o com etapas para o celular e imagem de fundo) está guardado no git, na etiqueta `marco-2026-12-18`. Para ver: `git show marco-2026-12-18:05-produto/marcos/2026-12-18-caderno-wireo/README.md`.

## Abrir

O protótipo fica **só no formato de site** (decisão de 18/12/2026). Para abrir, sirva a pasta e acesse pelo navegador:

```bash
cd 05-produto/prototipo && python3 -m http.server 8765 --bind 127.0.0.1
```

Endereço: http://localhost:8765/caderno-3d.html. O build continua gerando um arquivo único (`caderno-3d.html`), com o 3D incluído.

## O que faz

- O painel tem cinco etapas, uma de cada vez: **Capa** (imagem de fundo, estampa, cor, impressão, acabamento), **Textos** (textos da frente e do verso), **Miolo** (papel, folhas, wire-o), **Extras** (adicionais) e **Resumo**. O botão **Continuar** leva à próxima, e a câmera vai até a parte do caderno daquela etapa.
- **Imagem de fundo** (etapa Capa): uma imagem para a frente e outra para o verso, por baixo dos textos. Em **Ajustar zoom e posição**, que abre sozinho quando a imagem entra, a pessoa muda o zoom e move a imagem para os lados e para cima e para baixo. **Ocupar a capa toda** vem marcado e não deixa borda sem imagem; desmarcado, a imagem pode diminuir até aparecer inteira, e a sobra fica branca. Com imagem nas duas faces, estampa e cor ficam sem escolha e desativadas; com imagem em uma só, valem para a outra face. Imagem pequena demais mostra aviso de nitidez.
- No celular, o caderno fica fixo no alto (44% da tela) e as abas das etapas ficam logo abaixo dele. O botão **Editar capa** fica na etapa Textos.
- Caderno wire-o A5: capa e contracapa de 14,5 × 21,5 cm em papelão de 1,9 mm, 96 folhas de 14 × 21 cm.
- Gira, aproxima e mostra frente, wire-o, verso e caderno aberto.
- Troca estampa (ou cor única), cor, impressão (colorida ou preto e branco), acabamento (BOPP brilhante ou fosco, com ou sem folha glossy), miolo (75 g ou 90 g, pautado ou liso) e wire-o (5/8", 7/8", 1 1/8" ou 1 1/4", branco).
- Adicionais opcionais: elástico azul-escuro com 2 ilhós, tag espelhada (precisa do elástico), tassel, letra do nome (precisa do tassel), 4 ponteiras e saco plástico. Tirar um adicional tira os que dependem dele. Com o caderno aberto, o elástico (e a tag) fica esticado na contracapa, e o tassel desliza pela argola do wire-o até o lado da contracapa, sem se soltar do arame. O cordão sai da argola para fora, e o pingente pende além do arame, sem atravessar as argolas de baixo.
- Mostra furos quadrados de 0,8 cm, com 0,25 cm entre eles e pelo menos 2 cm das bordas de cima e de baixo: a quantidade é a que cabe na altura da capa, até 16 (16 no A5), com uma argola do wire-o em cada furo.
- Aceita até 10 textos em cada face. Cada texto novo procura um espaço livre, e dá para duplicar, excluir e mudar a ordem das camadas (em **Posição**).
- Fotos entram só como **imagem de fundo**, na etapa Capa. Desde 18/12/2026 não há botão **Adicionar imagem** nos textos nem no editor 2D.
- Avisa quando a imagem de fundo perde qualidade na impressão: abaixo de 300 dpi pode perder nitidez; abaixo de 200, sai borrada.
- Cada texto tem até 60 letras, quebra de linha e estilo próprio.
- Edita textos em 2D (**Editar capa**), com abas para frente e verso. Furos, elástico, tag e ponteiras aparecem por cima, só como referência:
  - arrastar para mover, com guias de alinhamento;
  - puxar os cantos para mudar o tamanho, e a alça laranja para girar;
  - tocar de novo no texto para escrever (Enter pula linha, Esc termina);
  - no texto: 9 fontes, tamanho, cor da letra, cor do fundo ou sem fundo, negrito, itálico, sublinhado, maiúsculas, alinhamento, sombra, contorno, espaço entre letras e linhas, opacidade, orientação e posições prontas;
  - atalhos Ctrl+B, Ctrl+I e Ctrl+U;
  - desfazer e refazer (Ctrl+Z e Ctrl+Y).
- **Ver em 3D** aplica a capa pronta no caderno. Durante a edição o 3D fica parado. Tocar em um texto no 3D abre a edição dele.
- Mantém o texto longe das bordas, dos furos e do elástico, e reduz a letra quando não cabe.
- Avisa quando a letra fica pouco visível.
- As imagens são processadas no próprio aparelho e somem ao fechar a página.
- Calcula a grossura (folhas × espessura da folha + 2 capas) e o corte do elástico (altura + 2 × grossura + 2 × 15 mm até o ilhós + 2 × 15 mm para prender − 30 mm de tensão). Com 75 g: 13,4 mm e cerca de 27,2 cm.
- Compara o tamanho com uma caneta de 14 cm.

## O que é exemplo

Tamanho, folhas, papelão, furação, wire-o e adicionais vêm da planilha da papelaria (17/12/2026). Espessura das folhas (0,10 e 0,11 mm), largura do elástico (7 mm), posição dos ilhós, sobra e tensão do elástico são estimativas. A aparência de tag, tassel, letra e ponteiras é provisória. Cores, estampas, áreas e limites de imagem e texto são de exemplo. Para usar os dados reais da papelaria, edite `src/modelo.js`; novas estampas ficam em `src/estampas.js`. O editor 2D fica em `src/editor2d.js`.

## Alterar

Com Node instalado: `npm install` e depois `npm run build`, que recria `caderno-3d.html`.

## Limitações

- Não gera arquivo para impressão.
- Imagem com qualidade ruim só recebe aviso; no sistema final, o envio deve ser bloqueado.
- A conta de dpi da imagem de fundo está errada (issue #34): multiplica pelo zoom, quando ampliar deveria dividir (`src/main.js`). O sistema (`07-sistema`) usa a conta certa; o protótipo fica como está.
- Negrito e itálico são simulados pelo navegador. Na impressão, use os arquivos próprios de cada fonte.
- Fotos HEIC (padrão de alguns iPhones) podem não abrir em todos os navegadores.

## Fontes

Pacifico, Playfair Display, Baloo 2, Montserrat, Bebas Neue, Dancing Script, Great Vibes e Caveat, sob a SIL Open Font License 1.1. Special Elite, sob a Apache License 2.0.

## O que observar no teste

1. O cliente entende sozinho que pode girar e trocar as opções?
2. O 3D parece com o caderno real? O que está diferente?
3. Qual opção faltou? Qual não deveria existir?
4. A grossura e o corte do elástico calculados batem com os reais?
5. Tag, tassel, letra e ponteiras parecem com os que a papelaria usa?

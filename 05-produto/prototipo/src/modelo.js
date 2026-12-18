// Caderno wire-o da papelaria. No sistema final, estes dados virão do cadastro dela.
// Medidas em milímetros. Folhas de 140 × 210 mm são suposição: a papelaria informou só a capa.
export const modelo = {
  nome: 'Caderno wire-o 14,5 × 21,5 cm',
  miolo: { largura: 140, altura: 210, folhas: 96 },
  capa: { largura: 145, altura: 215, espessura: 1.9 },
  // Um furo para cada argola: os furos seguem o wire-o ao longo dos 19 cm, centralizados na altura.
  // Furos quadrados de 8 mm, com 2,5 mm livres entre um e o outro e pelo menos 20 mm das bordas de cima
  // e de baixo. A quantidade é a que cabe na altura da capa, até 16. 'borda' vai da borda do lado do
  // wire-o até o furo (Proposto); 'margem' é a distância até o centro do furo.
  wireo: {
    furo: 8, espaco: 2.5, margemVertical: 20, borda: 3, maximo: 16, comprimento: 190,
    get margem() { return this.borda + this.furo / 2; },
  },
  // Elástico chato nº 12, cortado do rolo de 10 m e preso por 2 ilhós com 2 arruelas no verso.
  // Corte = altura + 2 × grossura + 2 × ilhós até a borda + 2 × sobra para prender − tensão.
  elastico: { largura: 7, distancia: 18, ilhos: 15, prender: 15, tensao: 30, hex: '#1f2f57' },
  // O que o cliente pode pôr em cada face. Imagens usam a face inteira; textos ficam na área
  // segura, longe dos furos (lado do wire-o) e do elástico.
  areas: {
    imagem: { dpiIdeal: 300, dpiMinimo: 200, moldura: 3, minimo: 10, maximo: 300, lado: 80 },
    texto: {
      // Medidas da frente; no verso, a área é espelhada.
      x0: 12, x1: 124, x1SemElastico: 139, y0: 6, y1: 209,
      tamanhoMinimo: 4, tamanhoMaximo: 60, limite: 60,
    },
    maximoPorFace: 10, // de cada tipo: textos e imagens
    // Altura automática do primeiro item de cada face. Os seguintes procuram um espaço livre.
    // Nos textos, a segunda medida vale quando há imagem na mesma face.
    automatico: {
      frente: { imagem: [84], texto: [100, 156] },
      verso: { imagem: [84], texto: [100, 156] },
    },
  },
  opcoes: {
    corTexto: [
      { id: 'auto', nome: 'Automática', hex: null },
      { id: 'preto', nome: 'Preto', hex: '#1d1d20' },
      { id: 'branco', nome: 'Branco', hex: '#ffffff' },
      { id: 'vinho', nome: 'Vinho', hex: '#7c2340' },
      { id: 'rosa', nome: 'Rosa', hex: '#d0527a' },
      { id: 'azul', nome: 'Azul', hex: '#24508f' },
      { id: 'verde', nome: 'Verde', hex: '#2f6b46' },
      { id: 'ocre', nome: 'Ocre', hex: '#b97a1a' },
    ],
    corFundo: [
      { id: 'sem', nome: 'Sem fundo', hex: null },
      { id: 'branco', nome: 'Branco', hex: '#fffdf8' },
      { id: 'creme', nome: 'Creme', hex: '#f3e3c3' },
      { id: 'rosa', nome: 'Rosa', hex: '#f4cfd8' },
      { id: 'azul', nome: 'Azul', hex: '#cfe0f2' },
      { id: 'verde', nome: 'Verde', hex: '#d3e5d2' },
      { id: 'preto', nome: 'Preto', hex: '#1d1d20' },
    ],
    alinhar: [
      { id: 'esquerda', nome: 'Esquerda' },
      { id: 'centro', nome: 'Centro' },
      { id: 'direita', nome: 'Direita' },
    ],
    efeito: [
      { id: 'nenhum', nome: 'Nenhum' },
      { id: 'sombra', nome: 'Sombra' },
      { id: 'contorno', nome: 'Contorno' },
    ],
    giro: [
      { id: 0, nome: 'Horizontal' },
      { id: -90, nome: 'De baixo para cima' },
      { id: 90, nome: 'De cima para baixo' },
      { id: -12, nome: 'Inclinado' },
    ],
    fonte: [
      { id: 'manuscrita', nome: 'Manuscrita' },
      { id: 'classica', nome: 'Clássica' },
      { id: 'divertida', nome: 'Divertida' },
      { id: 'moderna', nome: 'Moderna' },
      { id: 'titulo', nome: 'Título' },
      { id: 'delicada', nome: 'Delicada' },
      { id: 'convite', nome: 'Convite' },
      { id: 'caderno', nome: 'À mão' },
      { id: 'maquina', nome: 'Máquina' },
    ],
    estampa: [
      { id: 'folhas', nome: 'Ramos' },
      { id: 'flores', nome: 'Flores' },
      { id: 'poa', nome: 'Poá' },
      { id: 'listras', nome: 'Listras' },
      { id: 'lisa', nome: 'Cor única' },
    ],
    cor: [
      { id: 'petroleo', nome: 'Petróleo', base: '#1f5560', clara: '#8fc0bd', viva: '#f0c987', texto: '#1f5560' },
      { id: 'rosa', nome: 'Rosa antigo', base: '#d9a0a3', clara: '#f8e4e1', viva: '#8e3f52', texto: '#8e3f52' },
      { id: 'mostarda', nome: 'Mostarda', base: '#d79b2e', clara: '#f8e3ae', viva: '#7a3f1d', texto: '#7a3f1d' },
      { id: 'lavanda', nome: 'Lavanda', base: '#a79ccb', clara: '#e9e4f6', viva: '#4d3f80', texto: '#4d3f80' },
      { id: 'oliva', nome: 'Oliva', base: '#6d7a45', clara: '#cfd6a8', viva: '#f2e3c0', texto: '#49532b' },
      { id: 'grafite', nome: 'Grafite', base: '#34383d', clara: '#8b939b', viva: '#e58b73', texto: '#34383d' },
    ],
    impressao: [
      { id: 'colorida', nome: 'Colorida' },
      { id: 'pb', nome: 'Preto e branco' },
    ],
    acabamento: [
      { id: 'brilho', nome: 'BOPP brilhante' },
      { id: 'fosco', nome: 'BOPP fosco' },
    ],
    glossy: [
      { id: 'com', nome: 'Com folha glossy' },
      { id: 'sem', nome: 'Sem folha glossy' },
    ],
    // Espessura da folha estimada para cada gramatura.
    gramatura: [
      { id: 75, nome: '75 g', espessuraFolha: 0.1 },
      { id: 90, nome: '90 g', espessuraFolha: 0.11 },
    ],
    pauta: [
      { id: 'pautado', nome: 'Pautado' },
      { id: 'liso', nome: 'Liso' },
    ],
    // Diâmetro em milímetros. Por enquanto, só branco.
    wireo: [
      { id: '5/8', nome: '5/8"', diametro: 15.9 },
      { id: '7/8', nome: '7/8"', diametro: 22.2 },
      { id: '1 1/8', nome: '1 1/8"', diametro: 28.6 },
      { id: '1 1/4', nome: '1 1/4"', diametro: 31.8 },
    ],
    // Todos opcionais. precisa: o adicional só existe junto com outro.
    adicionais: [
      { id: 'elastico', nome: 'Elástico azul escuro' },
      { id: 'tag', nome: 'Tag espelhada', precisa: 'elastico' },
      { id: 'tassel', nome: 'Tassel' },
      { id: 'letra', nome: 'Letra do nome', precisa: 'tassel' },
      { id: 'ponteiras', nome: 'Ponteiras (4)' },
      { id: 'saco', nome: 'Saco plástico' },
    ],
  },
};

// cor null = automática; fundo null = sem fundo; espaco e entrelinha são proporcionais à letra.
// pos: auto, grade (coluna e linha de 0 a 2) ou livre (x e y do centro).
export const novoTexto = (face, tamanho) => ({
  tipo: 'texto', face, conteudo: '', fonte: 'manuscrita', tamanho, cor: null, fundo: '#fffdf8', giro: 0, pos: { tipo: 'auto' },
  negrito: false, italico: false, sublinhado: false, maiusculas: false,
  alinhar: 'centro', espaco: 0, entrelinha: 1.2, efeito: 'nenhum', opacidade: 1,
});
// A imagem preenche uma moldura de largura x altura. O que sobra é cortado, sem deformar:
// zoom, rx e ry (de -1 a 1) escolhem a parte visível, e volta gira o conteúdo de 90 em 90 graus.
export const novaImagem = (face, chave, largura, altura) => ({
  tipo: 'imagem', face, imagem: chave, largura, altura, formato: 'retangular', moldura: false,
  zoom: 1, rx: 0, ry: 0, volta: 0, giro: 0, opacidade: 1, pos: { tipo: 'auto' },
});

export const escolhaInicial = {
  estampa: 'folhas', cor: 'petroleo', impressao: 'colorida', acabamento: 'brilho', glossy: 'com',
  gramatura: 75, pauta: 'pautado', wireo: '1 1/8',
  adicionais: { elastico: false, tag: false, tassel: false, letra: false, ponteiras: false, saco: false },
  letra: 'A',
  // Imagem de fundo de cada face, no lugar da estampa: { imagem, zoom, x, y, cobrir } ou null.
  // zoom 1 = cobre a face exata; x e y vão de -1 (esquerda, topo) a 1 (direita, base).
  fundos: { frente: null, verso: null },
  itens: {}, // textos e imagens por código, do fundo para a frente
  versaoArte: 0, // muda sempre que um texto ou uma imagem mudam
};

export function medidas(escolha) {
  const { miolo, capa, elastico } = modelo;
  const folha = modelo.opcoes.gramatura.find((g) => g.id === escolha.gramatura).espessuraFolha;
  const espessuraMiolo = miolo.folhas * folha;
  const grossura = espessuraMiolo + capa.espessura * 2;
  return {
    espessuraMiolo, grossura,
    larguraCapa: capa.largura,
    alturaCapa: capa.altura,
    corteElastico: capa.altura + grossura * 2 + elastico.ilhos * 2 + elastico.prender * 2 - elastico.tensao,
  };
}

// A arte aberta é uma faixa só: verso e frente, nesta ordem.
export const FACES = { frente: 'Frente', verso: 'Verso' };
export function faixaDaFace(face) {
  const { largura } = modelo.capa;
  return { verso: { inicio: 0, largura }, frente: { inicio: largura, largura } }[face];
}

// Centro de cada furo, em mm a partir do topo da capa. Cada argola do wire-o passa por um furo.
export function furosDoWireo(alturaCapa) {
  const { furo, espaco, margemVertical, maximo } = modelo.wireo, passo = furo + espaco;
  const furos = Math.min(maximo, Math.floor((alturaCapa - 2 * margemVertical + espaco) / passo));
  const ocupado = furos * furo + (furos - 1) * espaco;
  return Array.from({ length: furos }, (_, i) => (alturaCapa - ocupado) / 2 + furo / 2 + i * passo);
}

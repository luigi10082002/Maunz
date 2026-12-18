// Posição, tamanho e desenho dos textos e das imagens. Medidas em milímetros,
// a partir do canto superior esquerdo de cada face (frente ou verso).
import { modelo, medidas, faixaDaFace, FACES } from './modelo.js';

export const PAPEL = '#fffdf8';
const TINTA = '#1d1d20';
const { texto: regras, imagem: regrasImagem, automatico } = modelo.areas;
export const familia = (id) => `maunz-${id}`;
// Imagens abertas, por chave. Ficam fora da escolha para o histórico guardar só texto.
export const imagens = new Map();
const medidor = document.createElement('canvas').getContext('2d');

export const limitar = (v, min, max) => Math.max(min, Math.min(max, v));

// Onde o texto pode ficar: longe dos furos do wire-o, das bordas e do elástico.
export function areaSegura(escolha, face) {
  const { larguraCapa } = medidas(escolha);
  const { y0, y1 } = regras, x1 = escolha.adicionais.elastico ? regras.x1 : regras.x1SemElastico;
  if (face === 'verso') return { x0: larguraCapa - x1, x1: larguraCapa - regras.x0, y0, y1 };
  return { x0: regras.x0, x1, y0, y1 };
}

// Letras ---------------------------------------------------------------------
// Com espaço entre letras, cada uma é medida e desenhada sozinha, igual em todos os navegadores.
const MARGEM = { x: 0.45, y: 0.15 }; // folga do fundo em volta do texto, proporcional à letra
const fonteDe = (t, tamanho) => `${t.italico ? 'italic ' : ''}${t.negrito ? '700 ' : ''}${tamanho}px ${familia(t.fonte)}`;
const linhasDe = (t, conteudo) => (t.maiusculas ? conteudo.toLocaleUpperCase('pt-BR') : conteudo).split('\n');
function larguraDaLinha(c, linha, t, tamanho) {
  if (!t.espaco) return c.measureText(linha).width;
  const letras = [...linha];
  return letras.reduce((soma, l) => soma + c.measureText(l).width, 0) + Math.max(0, letras.length - 1) * t.espaco * tamanho;
}
function pintarLinha(c, metodo, linha, x, y, t, tamanho) {
  if (!t.espaco) { c[metodo](linha, x, y); return; }
  for (const l of linha) { c[metodo](l, x, y); x += c.measureText(l).width + t.espaco * tamanho; }
}

function medirTexto(t, conteudo) {
  medidor.font = fonteDe(t, 100);
  const linhas = linhasDe(t, conteudo);
  return {
    lw: Math.max(0.3, ...linhas.map((l) => larguraDaLinha(medidor, l, t, 100) / 100)) + MARGEM.x * 2,
    lh: linhas.length * t.entrelinha + MARGEM.y * 2,
  };
}

// Posição ----------------------------------------------------------------------
// Altura livre mais perto da desejada. Sem espaço, devolve undefined.
function alturaLivre(b, y, min, max, vizinhos) {
  const perto = vizinhos.filter((o) => Math.abs(o.x - b.x) < (o.cw + b.cw) / 2);
  const distancia = (o) => (o.ch + b.ch) / 2 + 2;
  return [y, ...perto.flatMap((o) => [o.y + distancia(o), o.y - distancia(o)])]
    .filter((v) => v >= min && v <= max && perto.every((o) => Math.abs(o.y - v) >= distancia(o) - 0.01))
    .sort((p, q) => Math.abs(p - y) - Math.abs(q - y) || q - p)[0];
}

// editando: texto que está sendo escrito; mesmo vazio, ocupa o espaço do rótulo.
export function blocosDeTexto(escolha, face, editando) {
  const area = areaSegura(escolha, face), W = faixaDaFace(face).largura, H = medidas(escolha).alturaCapa;
  const blocos = [];
  // Os textos se ajustam às imagens.
  const daFace = Object.entries(escolha.itens).filter(([, t]) => t.face === face);
  for (const [id, t] of [...daFace.filter(([, t]) => t.tipo === 'imagem'), ...daFace.filter(([, t]) => t.tipo !== 'imagem')]) {
    const imagem = t.tipo === 'imagem' && imagens.get(t.imagem);
    const conteudo = imagem ? 'Imagem' : id === editando ? t.conteudo || 'Texto' : t.conteudo.trim();
    if (!conteudo) continue;
    const rad = t.giro * Math.PI / 180, cos = Math.abs(Math.cos(rad)), sen = Math.abs(Math.sin(rad));
    const caixa = (w, h) => [w * cos + h * sen, w * sen + h * cos];
    const b = { id, t, imagem, conteudo, rad };
    // min e max são os limites do centro; a grade encosta o item nas bordas da sua área.
    let min, max, grade;
    if (imagem) {
      b.w = t.largura;
      b.h = t.altura;
      [b.cw, b.ch] = caixa(b.w, b.h);
      grade = { x0: b.cw / 2, x1: W - b.cw / 2, y0: b.ch / 2, y1: H - b.ch / 2 };
      // A imagem vai a qualquer ponto da face e pode passar da borda.
      [min, max] = [{ x: 0, y: 0 }, { x: W, y: H }];
    } else {
      // Largura e altura são proporcionais à letra, então uma única redução basta para caber.
      const { lw, lh } = medirTexto(t, conteudo), [cw, ch] = caixa(lw, lh);
      b.tamanho = Math.min(t.tamanho, (area.x1 - area.x0) / cw, (area.y1 - area.y0) / ch);
      b.reduzido = b.tamanho < t.tamanho - 0.05;
      Object.assign(b, { w: lw * b.tamanho, h: lh * b.tamanho, cw: cw * b.tamanho, ch: ch * b.tamanho });
      min = { x: area.x0 + b.cw / 2, y: area.y0 + b.ch / 2 };
      max = { x: area.x1 - b.cw / 2, y: area.y1 - b.ch / 2 };
      grade = { x0: min.x, x1: max.x, y0: min.y, y1: max.y };
    }
    if (t.pos.tipo === 'livre') { b.x = t.pos.x; b.y = t.pos.y; }
    else if (t.pos.tipo === 'grade') {
      b.x = grade.x0 + (grade.x1 - grade.x0) * t.pos.coluna / 2;
      b.y = grade.y0 + (grade.y1 - grade.y0) * t.pos.linha / 2;
    } else {
      b.x = (area.x0 + area.x1) / 2;
      const alturas = automatico[face][t.tipo];
      b.y = alturas[blocos.some((o) => o.imagem) ? 1 : 0] ?? alturas[0];
    }
    b.x = limitar(b.x, min.x, max.x); b.y = limitar(b.y, min.y, max.y);

    // Nas posições prontas, cada item desvia dos outros do mesmo tipo.
    if (t.pos.tipo !== 'livre') {
      const vizinhos = blocos.filter((o) => Boolean(o.imagem) === Boolean(imagem));
      const livre = alturaLivre(b, b.y, Math.max(min.y, grade.y0), Math.min(max.y, grade.y1), vizinhos);
      if (livre !== undefined) b.y = livre;
      else {
        // Sem espaço, fica um pouco deslocado, para dar para ver que há outro embaixo.
        const n = vizinhos.length * 6;
        b.x = limitar(b.x + n, min.x, max.x); b.y = limitar(b.y + n, min.y, max.y);
      }
    }
    blocos.push(b);
  }
  // Imagens primeiro: são desenhadas embaixo dos textos.
  return [...blocos.filter((b) => b.imagem), ...blocos.filter((b) => !b.imagem)];
}

// Item mais à frente sob um ponto da face, com folga para o dedo.
export function itemEm(escolha, face, x, y, folga = 3) {
  return blocosDeTexto(escolha, face).reverse().find((b) => {
    const dx = x - b.x, dy = y - b.y, c = Math.cos(-b.rad), s = Math.sin(-b.rad);
    return Math.abs(dx * c - dy * s) <= b.w / 2 + folga && Math.abs(dx * s + dy * c) <= b.h / 2 + folga;
  });
}
// O mesmo, para um ponto da arte aberta.
export function textoEm(escolha, xArte, y) {
  const face = Object.keys(FACES).find((f) => {
    const { inicio, largura } = faixaDaFace(f);
    return xArte >= inicio && xArte <= inicio + largura;
  });
  return face && itemEm(escolha, face, xArte - faixaDaFace(face).inicio, y);
}

export function moverTexto(escolha, id, x, y) {
  const t = escolha.itens[id];
  t.pos = { tipo: 'livre', x, y };
  const b = blocosDeTexto(escolha, t.face).find((i) => i.id === id);
  if (b) t.pos = { tipo: 'livre', x: b.x, y: b.y };
}

// Imagens ------------------------------------------------------------------------
// A imagem sempre cobre a moldura inteira; a folga é o que sobra de cada lado.
function encaixe(b) {
  const { t, imagem } = b, borda = t.moldura ? Math.min(regrasImagem.moldura, b.w / 4, b.h / 4) * 2 : 0;
  const w = b.w - borda, h = b.h - borda;
  const [iw, ih] = t.volta % 2 ? [imagem.h, imagem.w] : [imagem.w, imagem.h];
  const escala = Math.max(w / iw, h / ih) * t.zoom;
  return { w, h, escala, folgaX: (iw * escala - w) / 2, folgaY: (ih * escala - h) / 2 };
}

function contorno(c, formato, w, h) {
  c.beginPath();
  if (formato === 'redonda') c.ellipse(0, 0, w / 2, h / 2, 0, 0, Math.PI * 2);
  else c.rect(-w / 2, -h / 2, w, h);
}

function desenharImagem(c, b) {
  const { t, imagem } = b, { w, h, escala, folgaX, folgaY } = encaixe(b);
  if (t.moldura) { contorno(c, t.formato, b.w, b.h); c.fillStyle = PAPEL; c.fill(); }
  contorno(c, t.formato, w, h); c.clip();
  c.translate(-t.rx * folgaX, -t.ry * folgaY);
  c.rotate(t.volta * Math.PI / 2);
  c.drawImage(imagem.fonte, -imagem.w * escala / 2, -imagem.h * escala / 2, imagem.w * escala, imagem.h * escala);
}

export function avisoDaImagem(b) {
  const dpi = 25.4 / encaixe(b).escala;
  if (dpi < regrasImagem.dpiMinimo) return b.t.zoom > 1
    ? 'A imagem vai sair borrada na impressão. Diminua o zoom ou o tamanho.'
    : 'A imagem vai sair borrada na impressão. Diminua ou escolha uma maior.';
  return dpi < regrasImagem.dpiIdeal ? 'A imagem pode perder um pouco de nitidez na impressão.' : '';
}

// Cores ------------------------------------------------------------------------------
function luminancia(hex) {
  const [r, g, b] = [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16) / 255)
    .map((v) => (v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4));
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}
function contraste(a, b) {
  const x = luminancia(a), y = luminancia(b);
  return (Math.max(x, y) + 0.05) / (Math.min(x, y) + 0.05);
}
const oposta = (hex) => (contraste(hex, PAPEL) > contraste(hex, TINTA) ? PAPEL : TINTA);

// A cor automática usa a da estampa, quando ela aparece bem no fundo escolhido.
export function corDaLetra(t, cor) {
  if (t.cor) return t.cor;
  if (!t.fundo) return PAPEL;
  return contraste(cor.texto, t.fundo) >= 3 ? cor.texto : oposta(t.fundo);
}

// Compara a letra com o que fica atrás dela: o fundo do texto ou as cores da estampa.
export function avisoDeLeitura(t, cor, estampa) {
  if (t.opacidade < 0.5) return 'O texto está muito transparente e pode sumir na impressão.';
  if (t.efeito === 'contorno') return '';
  const letra = corDaLetra(t, cor), fraco = (hex) => contraste(letra, hex) < 3;
  if (t.fundo) return fraco(t.fundo) ? 'A letra está pouco visível no fundo. Troque uma das cores.' : '';
  if (fraco(cor.base)) return 'A letra está pouco visível na capa. Troque a cor ou escolha um fundo.';
  const desenho = { lisa: [], poa: [cor.clara] }[estampa] ?? [cor.clara, cor.viva];
  return desenho.some(fraco) ? 'A letra pode se misturar com a estampa. Um fundo ou contorno ajuda a ler.' : '';
}

// Desenho ------------------------------------------------------------------------------
function desenharLetras(c, b, cor) {
  const { t, tamanho } = b, letra = corDaLetra(t, cor);
  c.font = fonteDe(t, tamanho);
  c.textAlign = 'left'; c.textBaseline = 'alphabetic'; c.lineJoin = 'round';
  // Centraliza pela altura da fonte, para o texto não pular conforme as letras.
  const m = c.measureText('Ág'), base = (m.actualBoundingBoxAscent - m.actualBoundingBoxDescent) / 2;
  const linhas = linhasDe(t, b.conteudo).map((linha, i) => {
    const w = larguraDaLinha(c, linha, t, tamanho), livre = b.w - MARGEM.x * 2 * tamanho;
    const x = -livre / 2 + (livre - w) * { esquerda: 0, centro: 0.5, direita: 1 }[t.alinhar];
    return { linha, w, x, y: -b.h / 2 + (MARGEM.y + (i + 0.5) * t.entrelinha) * tamanho + base };
  });
  const pintar = (metodo, d = 0) => {
    for (const { linha, w, x, y } of linhas) {
      pintarLinha(c, metodo, linha, x + d, y + d, t, tamanho);
      if (t.sublinhado) c[metodo.replace('Text', 'Rect')](x + d, y + d + tamanho * 0.13, w, tamanho * 0.06);
    }
  };
  if (t.efeito === 'sombra') { c.fillStyle = 'rgba(0,0,0,.4)'; pintar('fillText', tamanho * 0.06); }
  if (t.efeito === 'contorno') { c.strokeStyle = oposta(letra); c.lineWidth = tamanho * 0.16; pintar('strokeText'); }
  c.fillStyle = letra;
  pintar('fillText');
}

// Do texto em edição desenha só o fundo: as letras aparecem no campo de escrita.
// O que passa da borda é cortado, para não invadir a face ao lado.
export function desenharTextos(c, escolha, face, cor, editando) {
  c.save();
  c.beginPath(); c.rect(0, 0, faixaDaFace(face).largura, medidas(escolha).alturaCapa); c.clip();
  for (const b of blocosDeTexto(escolha, face, editando)) {
    c.save();
    c.translate(b.x, b.y); c.rotate(b.rad);
    c.globalAlpha = b.t.opacidade;
    if (b.imagem) desenharImagem(c, b);
    else {
      if (b.t.fundo) {
        c.fillStyle = b.t.fundo;
        c.beginPath(); c.roundRect(-b.w / 2, -b.h / 2, b.w, b.h, Math.min(3, b.h / 5)); c.fill();
      }
      if (b.id !== editando) desenharLetras(c, b, cor);
    }
    c.restore();
  }
  c.restore();
}

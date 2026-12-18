// Monta a arte completa da capa (estampa, imagens e textos). Não depende do 3D.
import { modelo, medidas, faixaDaFace, FACES, furosDoWireo } from './modelo.js';
import { arteDaCapa, PX_CAPA } from './estampas.js';
import { desenharTextos, imagens } from './textos.js';

const telaEstampa = document.createElement('canvas');
export const telaCapa = document.createElement('canvas');
let anterior = '';
let estampaAtual = '';

const corDe = (escolha) => modelo.opcoes.cor.find((c) => c.id === escolha.cor);

function prepararEstampa(escolha, m) {
  const chave = [escolha.cor, escolha.estampa].join();
  if (chave === estampaAtual) return;
  arteDaCapa(telaEstampa, escolha.estampa, corDe(escolha), m.larguraCapa, m.alturaCapa);
  estampaAtual = chave;
}

// Arte aberta, aplicada no 3D. Devolve true quando mudou.
export function comporCapa(escolha) {
  const chave = JSON.stringify([escolha.cor, escolha.estampa, escolha.impressao, escolha.adicionais.elastico, escolha.fundos, escolha.versaoArte]);
  if (chave === anterior) return false;
  const m = medidas(escolha);
  prepararEstampa(escolha, m);
  if (telaCapa.width !== telaEstampa.width) { telaCapa.width = telaEstampa.width; telaCapa.height = telaEstampa.height; }
  const c = telaCapa.getContext('2d');
  c.setTransform(1, 0, 0, 1, 0, 0);
  c.drawImage(telaEstampa, 0, 0);
  for (const face of Object.keys(FACES)) {
    const { inicio, largura } = faixaDaFace(face);
    c.setTransform(1, 0, 0, 1, 0, 0); // a face anterior deixa a escala dos textos
    desenharImagemDeFundo(c, escolha, face, inicio * PX_CAPA, 0, largura * PX_CAPA, telaCapa.height);
    c.setTransform(PX_CAPA, 0, 0, PX_CAPA, faixaDaFace(face).inicio * PX_CAPA, 0);
    desenharTextos(c, escolha, face, corDe(escolha));
  }
  // Impressão em preto e branco: tira a cor de tudo, inclusive das imagens.
  if (escolha.impressao === 'pb') {
    c.setTransform(1, 0, 0, 1, 0, 0);
    c.globalCompositeOperation = 'saturation';
    c.fillStyle = '#808080'; c.fillRect(0, 0, telaCapa.width, telaCapa.height);
    c.globalCompositeOperation = 'source-over';
  }
  anterior = chave;
  return true;
}

// Só o fundo de uma face (estampa ou imagem de fundo), usado no editor 2D e nas miniaturas.
export function desenharFundo(canvas, escolha, face) {
  const m = medidas(escolha), { inicio, largura } = faixaDaFace(face);
  prepararEstampa(escolha, m);
  const c = canvas.getContext('2d');
  c.setTransform(1, 0, 0, 1, 0, 0);
  c.drawImage(telaEstampa, inicio * PX_CAPA, 0, largura * PX_CAPA, m.alturaCapa * PX_CAPA, 0, 0, canvas.width, canvas.height);
  desenharImagemDeFundo(c, escolha, face, 0, 0, canvas.width, canvas.height);
}

// Imagem de fundo: fica por baixo dos textos e das imagens. Com zoom 1, cobre a face exata;
// menor que 1 (só sem "cobrir"), a imagem não alcança as bordas e a sobra fica branca.
export function desenharImagemDeFundo(c, escolha, face, x, y, w, h) {
  const fundo = escolha.fundos?.[face], imagem = fundo && imagens.get(fundo.imagem);
  if (!imagem) return false;
  const { fonte } = imagem, k = Math.max(w / fonte.width, h / fonte.height) * fundo.zoom;
  const dw = fonte.width * k, dh = fonte.height * k;
  c.save();
  c.beginPath(); c.rect(x, y, w, h); c.clip();
  c.fillStyle = '#ffffff'; c.fillRect(x, y, w, h);
  c.drawImage(fonte, x + (w - dw) * (1 + fundo.x) / 2, y + (h - dh) * (1 + fundo.y) / 2, dw, dh);
  c.restore();
  return true;
}

// Menor zoom aceito: com "cobrir", a imagem sempre alcança as bordas; sem, pode aparecer inteira.
export function zoomMinimo(escolha, face) {
  const fundo = escolha.fundos[face], imagem = fundo && imagens.get(fundo.imagem);
  if (!imagem || fundo.cobrir) return 1;
  const { larguraCapa: W, alturaCapa: H } = medidas(escolha);
  return Math.min(W / imagem.w, H / imagem.h) / Math.max(W / imagem.w, H / imagem.h);
}

// O que fica por cima de tudo no editor 2D: furos do wire-o, elástico, ilhós, tag e ponteiras.
// No verso, o lado do wire-o fica à direita.
export function desenharAcabamento(c, escolha, face) {
  const { larguraCapa: W, alturaCapa: H } = medidas(escolha), { wireo, elastico } = modelo;
  const lado = (x) => (face === 'frente' ? x : W - x); // distância a partir do lado do wire-o
  const { furo, margem } = wireo;
  c.fillStyle = 'rgba(20,20,20,.75)';
  for (const yf of furosDoWireo(H)) c.fillRect(lado(margem) - furo / 2, yf - furo / 2, furo, furo);
  const tem = escolha.adicionais;
  if (tem.elastico) {
    // Na frente, a fita passa de cima a baixo. No verso, aparece só até os ilhós.
    const x = face === 'frente' ? W - elastico.distancia : elastico.distancia;
    c.fillStyle = elastico.hex;
    if (face === 'frente') c.fillRect(x - elastico.largura / 2, 0, elastico.largura, H);
    else for (const y of [0, H - elastico.ilhos]) c.fillRect(x - elastico.largura / 2, y, elastico.largura, elastico.ilhos);
    if (face === 'verso') for (const y of [elastico.ilhos, H - elastico.ilhos]) metal(c, () => { c.arc(x, y, 4.5, 0, 7); c.arc(x, y, 2.2, 0, 7, true); });
    if (face === 'frente' && tem.tag) metal(c, () => c.arc(x, H * 0.62, 15, 0, 7));
  }
  if (tem.ponteiras) {
    const x = lado(W), p = face === 'frente' ? -12 : 12;
    for (const [y, q] of [[0, 12], [H, -12]]) metal(c, () => { c.moveTo(x, y); c.lineTo(x + p, y); c.lineTo(x, y + q); c.closePath(); });
  }
}
// Dourado com reflexo, para tag, ilhós e ponteiras.
function metal(c, forma) {
  c.beginPath(); forma();
  const g = c.createLinearGradient(-20, -20, 260, 260);
  for (let i = 0; i <= 12; i++) g.addColorStop(i / 12, i % 2 ? '#f6e3a1' : '#b8902f');
  c.fillStyle = g; c.fill('evenodd');
}

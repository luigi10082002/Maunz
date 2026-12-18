// Desenha a arte aberta (verso e frente) em um único canvas.
const PX = 6; // unidades de desenho por milímetro
const NITIDEZ = 4 / 3; // a capa usa mais pixels, por causa das imagens e dos textos
export const PX_CAPA = PX * NITIDEZ;

function aleatorio(semente) {
  let s = semente;
  return () => ((s = (s * 16807) % 2147483647) / 2147483647);
}

// Distribui pontos em grade deslocada, com leve variação.
function espalhar(w, h, passo, variacao, fn) {
  const r = aleatorio(77);
  let linha = 0;
  for (let y = 0; y <= h + passo; y += passo * 0.86, linha++) {
    for (let x = linha % 2 ? passo / 2 : 0; x <= w + passo; x += passo) {
      fn(x + (r() - 0.5) * variacao, y + (r() - 0.5) * variacao, r);
    }
  }
}

function folha(c, comp, larg) {
  c.beginPath();
  c.moveTo(0, 0);
  c.quadraticCurveTo(larg, -comp * 0.45, 0, -comp);
  c.quadraticCurveTo(-larg, -comp * 0.45, 0, 0);
  c.fill();
}

const desenhos = {
  lisa() {},
  poa(c, w, h, cor) {
    c.fillStyle = cor.clara;
    espalhar(w, h, 84, 0, (x, y) => { c.beginPath(); c.arc(x, y, 15, 0, 7); c.fill(); });
  },
  listras(c, w, h, cor) {
    for (let x = 0; x < w; x += 72) {
      c.fillStyle = cor.clara; c.fillRect(x, 0, 24, h);
      c.fillStyle = cor.viva; c.fillRect(x + 36, 0, 5, h);
    }
  },
  flores(c, w, h, cor) {
    espalhar(w, h, 190, 46, (x, y, r) => {
      c.save(); c.translate(x, y); c.rotate(r() * 6.28);
      const t = 0.75 + r() * 0.5; c.scale(t, t);
      c.fillStyle = cor.clara;
      for (let i = 0; i < 5; i++) { c.rotate(Math.PI * 0.4); c.beginPath(); c.ellipse(0, -34, 21, 32, 0, 0, 7); c.fill(); }
      c.fillStyle = cor.viva; c.beginPath(); c.arc(0, 0, 15, 0, 7); c.fill();
      c.restore();
    });
  },
  folhas(c, w, h, cor) {
    espalhar(w, h, 230, 60, (x, y, r) => {
      c.save(); c.translate(x, y); c.rotate((r() - 0.5) * 2.4);
      const tom = r() > 0.28 ? cor.clara : cor.viva;
      c.strokeStyle = c.fillStyle = tom; c.lineWidth = 4; c.lineCap = 'round';
      c.beginPath(); c.moveTo(0, 95); c.lineTo(0, -70); c.stroke();
      c.save(); c.translate(0, -62); folha(c, 58, 22); c.restore();
      for (let i = 0; i < 4; i++) for (const lado of [-1, 1]) {
        c.save(); c.translate(0, 66 - i * 38); c.rotate(lado * 0.95); folha(c, 66 - i * 5, 22); c.restore();
      }
      c.restore();
    });
  },
};

export function arteDaCapa(canvas, estampa, cor, larguraCapa, altura) {
  const w = larguraCapa * 2 * PX, h = altura * PX;
  canvas.width = Math.round(w * NITIDEZ);
  canvas.height = Math.round(h * NITIDEZ);
  const c = canvas.getContext('2d');
  c.scale(NITIDEZ, NITIDEZ);
  c.fillStyle = cor.base; c.fillRect(0, 0, w, h);
  desenhos[estampa](c, w, h, cor);
}

export function miniatura(canvas, estampa, cor) {
  canvas.width = canvas.height = 112;
  const c = canvas.getContext('2d');
  c.fillStyle = cor.base; c.fillRect(0, 0, 112, 112);
  c.scale(0.38, 0.38);
  desenhos[estampa](c, 300, 300, cor);
}

export function pagina(canvas, pauta, largura, altura) {
  const w = canvas.width = largura * PX, h = canvas.height = altura * PX;
  const c = canvas.getContext('2d');
  c.fillStyle = '#fdfcf8'; c.fillRect(0, 0, w, h);
  if (pauta === 'pautado') {
    c.fillStyle = '#9fb0bd';
    for (let y = 22 * PX; y < h - 8 * PX; y += 7 * PX) c.fillRect(8 * PX, y, w - 16 * PX, 2);
  }
}

export function bordaDasFolhas(canvas) {
  canvas.width = 128; canvas.height = 8;
  const c = canvas.getContext('2d');
  c.fillStyle = '#f5f2ea'; c.fillRect(0, 0, 128, 8);
  c.fillStyle = '#d8d3c7';
  for (let x = 0; x < 128; x += 4) c.fillRect(x, 0, 1, 8);
}

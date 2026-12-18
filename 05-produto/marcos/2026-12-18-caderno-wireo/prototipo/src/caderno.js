import * as THREE from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js';
import { modelo, medidas, furosDoWireo } from './modelo.js';
import { pagina, bordaDasFolhas } from './estampas.js';

// 1 unidade da cena = 1 cm.
const cm = (mm) => mm / 10;
const ANGULO_ABERTO = -2.75;

const VISTAS = {
  frente: { pos: [0.42, 0.22, 1], aberto: false },
  lateral: { pos: [-1, 0.3, 0.55], aberto: false },
  verso: { pos: [-0.3, 0.16, -1], aberto: false },
  aberto: { pos: [0.02, 0.2, 1], aberto: true },
};

// haAlgoEm(x, y) diz se há um texto naquele ponto da arte aberta; aoTocarCapa(x, y) abre a edição dele.
export function criarCena(container, { aoTocarCapa, haAlgoEm }) {
  const renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true });
  renderer.setPixelRatio(Math.min(devicePixelRatio, 2));
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFShadowMap;
  container.append(renderer.domElement);

  const cena = new THREE.Scene();
  const camera = new THREE.PerspectiveCamera(30, 1, 1, 300);
  const controles = new OrbitControls(camera, renderer.domElement);
  controles.enableDamping = true;
  controles.enablePan = false;
  controles.maxPolarAngle = Math.PI * 0.54;

  cena.add(new THREE.HemisphereLight('#ffffff', '#d3d7d8', 2.3));
  const luz = new THREE.DirectionalLight('#ffffff', 2);
  luz.position.set(-13, 38, 30);
  luz.castShadow = true;
  luz.shadow.mapSize.set(2048, 2048);
  Object.assign(luz.shadow.camera, { left: -26, right: 26, top: 26, bottom: -26, near: 5, far: 90 });
  luz.shadow.bias = -0.0006;
  luz.shadow.normalBias = 0.03;
  luz.shadow.radius = 5;
  cena.add(luz);
  const luzVerso = new THREE.DirectionalLight('#ffffff', 1.5);
  luzVerso.position.set(16, 16, -24);
  cena.add(luzVerso);

  const chao = new THREE.Mesh(new THREE.PlaneGeometry(160, 160), new THREE.ShadowMaterial({ opacity: 0.16 }));
  chao.rotation.x = -Math.PI / 2;
  chao.receiveShadow = true;
  cena.add(chao);

  const textura = (canvas) => {
    const t = new THREE.CanvasTexture(canvas);
    t.colorSpace = THREE.SRGBColorSpace;
    t.anisotropy = renderer.capabilities.getMaxAnisotropy();
    return t;
  };
  const fosco = (extra) => new THREE.MeshStandardMaterial({ roughness: 0.78, ...extra });
  // Reflexo de uma sala neutra, para o metal e o brilho do BOPP terem o que refletir.
  const reflexo = new THREE.PMREMGenerator(renderer).fromScene(new RoomEnvironment(), 0.04).texture;

  const telaPagina = document.createElement('canvas');
  const telaBorda = document.createElement('canvas');
  bordaDasFolhas(telaBorda);
  // A arte da capa recebe o acabamento: BOPP brilhante ou fosco, com ou sem folha glossy.
  const matArte = new THREE.MeshPhysicalMaterial({ envMap: reflexo });
  const matCapa = fosco();
  const matGuarda = fosco({ color: '#f3efe6' });
  const matPagina = fosco({ roughness: 0.95 });
  const matBorda = fosco({ map: textura(telaBorda), roughness: 0.95 });
  const matBordaDeitada = fosco({ map: textura(telaBorda), roughness: 0.95 });
  matBordaDeitada.map.center.set(0.5, 0.5);
  matBordaDeitada.map.rotation = Math.PI / 2;
  const matElastico = fosco({ roughness: 0.9, color: modelo.elastico.hex });
  const matArame = new THREE.MeshStandardMaterial({ color: '#f4f4f2', roughness: 0.3, metalness: 0.2, envMap: reflexo, envMapIntensity: 0.6 });
  const matFuro = fosco({ color: '#2a2a2a' });
  const matDourado = new THREE.MeshStandardMaterial({ color: '#e2bf63', metalness: 1, roughness: 0.18, envMap: reflexo });
  const matEspelho = new THREE.MeshStandardMaterial({ color: '#f0d48a', metalness: 1, roughness: 0.04, envMap: reflexo });
  const matTassel = fosco({ color: '#efe4d2', roughness: 1 });
  const telaLetra = document.createElement('canvas');
  telaLetra.width = telaLetra.height = 128;
  const matLetra = new THREE.MeshStandardMaterial({ map: textura(telaLetra), transparent: true, metalness: 0.6, roughness: 0.25, envMap: reflexo, side: THREE.DoubleSide });

  const livro = new THREE.Group();
  const dobradica = new THREE.Group(); // gira em volta do wire-o
  const elastico = new THREE.Group();
  const elasticoFrente = new THREE.Group();
  const elasticoAtras = new THREE.Group(); // com o caderno aberto, o elástico fica esticado na contracapa
  const tassel = new THREE.Group();
  let argola = { xc: 0, R: 1 }; // argola do wire-o onde o tassel fica preso
// Quanto o pingente fica para fora do arame (cm): o raio da franja, 0,6, mais uma folga.
const TASSEL_FORA = 0.8;
  livro.add(dobradica, elastico, tassel);
  elastico.add(elasticoFrente, elasticoAtras);
  cena.add(livro);

  const caixa = (pai, w, h, d, x, y, z, material) => {
    const m = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), material);
    m.position.set(x, y, z);
    m.castShadow = m.receiveShadow = true;
    pai.add(m);
    return m;
  };
  const peca = (pai, geo, material, x, y, z) => {
    const m = new THREE.Mesh(geo, material);
    m.position.set(x, y, z);
    m.castShadow = true;
    pai.add(m);
    return m;
  };

  // Recorta a faixa [u0, u1] da arte aberta para uma face da caixa.
  // Ordem das faces: +x, -x, +y, -y, +z, -z (4 vértices cada).
  const recortar = (malha, face, u0, u1) => {
    const uv = malha.geometry.attributes.uv;
    for (let i = face * 4; i < face * 4 + 4; i++) uv.setX(i, u0 + uv.getX(i) * (u1 - u0));
  };

  const caneta = new THREE.Group();
  {
    const corpo = fosco({ color: '#2f6fb0', roughness: 0.4 });
    const metal = fosco({ color: '#c3c8cc', roughness: 0.35 });
    const peca = (geo, mat, y) => {
      const m = new THREE.Mesh(geo, mat); m.position.y = y; m.castShadow = true; caneta.add(m);
    };
    peca(new THREE.ConeGeometry(0.36, 1.4, 24).rotateX(Math.PI), metal, 0.7);
    peca(new THREE.CylinderGeometry(0.42, 0.36, 11.6, 24), corpo, 7.2);
    peca(new THREE.CylinderGeometry(0.3, 0.42, 1, 24), metal, 13.5);
    cena.add(caneta);
    caneta.visible = false;
  }

  let estado = null;
  let larguraDaArte = 0;
  let capas = [];
  let medidasAtuais = null;
  let aberto = false;
  let alvoCamera = null;
  let vistaAtual = 'frente';
  let pendente = false;
  const semMovimento = matchMedia('(prefers-reduced-motion: reduce)');

  function limpar(grupo, manter = []) {
    for (const filho of [...grupo.children]) {
      if (manter.includes(filho)) continue;
      if (filho.isGroup) limpar(filho); else filho.geometry.dispose();
      grupo.remove(filho);
    }
  }

  // Cantoneira de metal: triângulo que abraça a capa no canto (x, y). sx e sy apontam para dentro.
  function ponteira(pai, x, y, z, sx, sy, e) {
    const l = 1.2, forma = new THREE.Shape([new THREE.Vector2(0, 0), new THREE.Vector2(sx * l, 0), new THREE.Vector2(0, sy * l)]);
    const geo = new THREE.ExtrudeGeometry(forma, { depth: e + 0.06, bevelEnabled: false });
    geo.translate(0, 0, -(e + 0.06) / 2);
    peca(pai, geo, matDourado, x, y, z);
  }

  function desenharLetra(letra) {
    const c = telaLetra.getContext('2d');
    c.clearRect(0, 0, 128, 128);
    c.font = '700 104px Georgia, serif'; c.textAlign = 'center'; c.textBaseline = 'middle';
    c.fillStyle = '#e2bf63'; c.fillText(letra || ' ', 64, 70);
    matLetra.map.needsUpdate = true;
  }

  function montar(escolha) {
    const m = medidas(escolha), tem = escolha.adicionais;
    const W = cm(m.larguraCapa), H = cm(m.alturaCapa), T = cm(m.grossura);
    const e = cm(modelo.capa.espessura);
    const pw = cm(modelo.miolo.largura), ph = cm(modelo.miolo.altura), pt = cm(m.espessuraMiolo);
    const y = H / 2;
    limpar(livro, [dobradica, elastico, tassel]);
    limpar(dobradica);
    limpar(tassel);
    limpar(elasticoFrente);
    limpar(elasticoAtras);
    limpar(elastico, [elasticoFrente, elasticoAtras]);

    // Verso, miolo e frente alinhados no lado do wire-o (esquerda).
    const verso = caixa(livro, W, H, e, 0, y, -T / 2 + e / 2, [matCapa, matCapa, matCapa, matCapa, matGuarda, matArte]);
    recortar(verso, 5, 0, 0.5);
    caixa(livro, pw, ph, pt, -W / 2 + pw / 2, y, 0, [matBorda, matBorda, matBordaDeitada, matBordaDeitada, matPagina, matPagina]);

    // O arame passa pelos furos, a 'margem' da borda, e dá a volta por fora do caderno.
    const { wireo } = modelo, R = cm(modelo.opcoes.wireo.find((w) => w.id === escolha.wireo).diametro) / 2;
    const xFuro = -W / 2 + cm(wireo.margem);
    const xc = xFuro - Math.sqrt(Math.max(R * R - (T / 2) ** 2, 0.01));
    dobradica.position.set(xc, y, 0);
    const frente = caixa(dobradica, W, H, e, -xc, 0, T / 2 - e / 2, [matCapa, matCapa, matCapa, matCapa, matArte, matGuarda]);
    recortar(frente, 4, 0.5, 1);
    capas = [frente, verso];
    medidasAtuais = m;

    // Cada argola dupla do arame passa por um furo quadrado, na frente e no verso.
    const furo = cm(wireo.furo), arco = new THREE.TorusGeometry(R, 0.035, 8, 48);
    arco.rotateX(Math.PI / 2);
    const alturas = furosDoWireo(m.alturaCapa).map((mm) => y + H / 2 - cm(mm));
    for (const ya of alturas) {
      caixa(dobradica, furo, furo, 0.01, -xc + xFuro, ya - y, T / 2 + 0.005, matFuro);
      caixa(livro, furo, furo, 0.01, xFuro, ya, -T / 2 - 0.005, matFuro);
      for (const d of [-0.05, 0.05]) peca(livro, arco, matArame, xc, ya + d, 0);
    }
    const topo = alturas[0];

    if (tem.ponteiras) for (const [yp, sy] of [[H / 2, -1], [-H / 2, 1]]) {
      ponteira(dobradica, -xc + W / 2, yp, T / 2 - e / 2, -1, sy, e);
      ponteira(livro, W / 2, y + yp, -T / 2 + e / 2, -1, sy, e);
    }

    // Elástico na vertical: preso nos ilhós do verso, passa por cima e por baixo e cobre a frente.
    const el = modelo.elastico, f = 0.07, l = cm(el.largura), ex = W / 2 - cm(el.distancia), ilhos = cm(el.ilhos);
    caixa(elasticoFrente, l, H, f, ex, y, T / 2 + f / 2, matElastico);
    caixa(elasticoFrente, l, f, T + f * 2, ex, H + f / 2, 0, matElastico);
    caixa(elasticoFrente, l, f, T + f * 2, ex, -f / 2, 0, matElastico);
    for (const yi of [H - ilhos / 2, ilhos / 2]) caixa(elastico, l, ilhos, f, ex, yi, -T / 2 - f / 2, matElastico);
    const anel = new THREE.TorusGeometry(0.32, 0.1, 10, 24);
    for (const yi of [H - ilhos, ilhos]) peca(elastico, anel, matDourado, ex, yi, -T / 2 - 0.06);
    // Aberto: a faixa sai da frente e fica esticada na contracapa, entre os ilhós.
    caixa(elasticoAtras, l, H - ilhos * 2, f, ex, y, -T / 2 - f * 1.5, matElastico);
    if (tem.tag) {
      const disco = new THREE.CylinderGeometry(1.5, 1.5, 0.2, 48).rotateX(Math.PI / 2);
      peca(elasticoFrente, disco, matEspelho, ex, H * 0.38, T / 2 + f + 0.12).receiveShadow = true;
      peca(elasticoAtras, disco, matEspelho, ex, H * 0.38, -T / 2 - f * 2 - 0.1).receiveShadow = true;
    }
    livro.position.y = f;

    // Tassel pendurado na primeira argola, por fora do wire-o; a letra vai junto.
    if (tem.tassel) {
      // O anel abraça o arame no ponto do grupo. O eixo x do grupo aponta para fora da argola:
      // o cordão sai em diagonal e o pingente pende além do arame, sem encostar nas argolas de baixo.
      argola = { xc, R };
      const fora = TASSEL_FORA, queda = 1.2, cordao = Math.hypot(fora, queda);
      peca(tassel, new THREE.TorusGeometry(0.12, 0.03, 6, 16), matTassel, 0, topo, 0);
      peca(tassel, new THREE.CylinderGeometry(0.03, 0.03, cordao, 6), matTassel, fora / 2, topo - queda / 2, 0).rotation.z = Math.atan2(fora, queda);
      peca(tassel, new THREE.SphereGeometry(0.32, 16, 12), matDourado, fora, topo - queda - 0.3, 0);
      peca(tassel, new THREE.CylinderGeometry(0.3, 0.6, 6, 24, 1, true), matTassel, fora, topo - queda - 3.4, 0);
      if (tem.letra) {
        desenharLetra(escolha.letra);
        // Fica do lado da frente do pingente quando o caderno está fechado (o grupo gira meia volta).
        const letra = peca(tassel, new THREE.PlaneGeometry(1.8, 1.8), matLetra, fora + 0.4, topo - 2.7, -0.5);
        letra.rotation.y = Math.PI * 3 / 4;
      }
    }
    caneta.position.set(W / 2 + 2, 0, 0);
  }

  // O acabamento muda o brilho da capa. A folha glossy deixa o BOPP brilhante ainda mais liso.
  function acabar(escolha) {
    const brilho = escolha.acabamento === 'brilho', glossy = escolha.glossy === 'com';
    Object.assign(matArte, brilho
      ? { roughness: glossy ? 0.32 : 0.45, clearcoat: 1, clearcoatRoughness: glossy ? 0.05 : 0.15, envMapIntensity: 0.5 }
      : { roughness: 0.85, clearcoat: 0, clearcoatRoughness: 0, envMapIntensity: 0.15 });
  }

  function atualizar(escolha, telaCapa, arteMudou) {
    const chave = JSON.stringify([escolha.gramatura, escolha.wireo, escolha.adicionais, escolha.letra]);
    const cor = modelo.opcoes.cor.find((c) => c.id === escolha.cor);
    if (chave !== estado?.chave) montar(escolha);
    matCapa.color.set(cor.base);
    acabar(escolha);
    if (arteMudou) {
      if (larguraDaArte !== telaCapa.width) {
        larguraDaArte = telaCapa.width;
        matArte.map?.dispose();
        matArte.map = textura(telaCapa);
        matArte.needsUpdate = true;
      } else matArte.map.needsUpdate = true;
    }
    if (estado?.pauta !== escolha.pauta) {
      pagina(telaPagina, escolha.pauta, modelo.miolo.largura, modelo.miolo.altura);
      matPagina.map?.dispose();
      matPagina.map = textura(telaPagina);
      matPagina.needsUpdate = true;
    }
    elastico.visible = escolha.adicionais.elastico;
    estado = { chave, pauta: escolha.pauta };
    pedirQuadro();
  }

  function destinoDaVista(nome) {
    const v = VISTAS[nome];
    // Centraliza o que aparece: aberto ocupa mais à esquerda; com caneta, mais à direita.
    const centro = new THREE.Vector3(v.aberto ? (caneta.visible ? -4.5 : -6.3) : caneta.visible ? 1.2 : 0, v.aberto ? 10.4 : 10.8, 0);
    const largura = v.aberto ? (caneta.visible ? 43 : 37) : caneta.visible ? 23 : 19;
    const tan = Math.tan(THREE.MathUtils.degToRad(camera.fov / 2));
    const distancia = Math.max(26 / (2 * tan), largura / (2 * tan * camera.aspect)) + 4;
    return { centro, pos: new THREE.Vector3(...v.pos).normalize().multiplyScalar(distancia).add(centro) };
  }

  function irPara(nome, imediato = false) {
    vistaAtual = nome;
    aberto = VISTAS[nome].aberto;
    alvoCamera = destinoDaVista(nome);
    if (imediato || semMovimento.matches) {
      camera.position.copy(alvoCamera.pos);
      controles.target.copy(alvoCamera.centro);
      dobradica.rotation.y = aberto ? ANGULO_ABERTO : 0;
      alvoCamera = null;
    }
    pedirQuadro();
  }

  let anterior = 0;
  function quadro(agora) {
    pendente = false;
    const dt = Math.min((agora - anterior) / 1000, 0.05);
    anterior = agora;
    const k = 1 - Math.exp(-dt * 6);
    let mexendo = false;

    const alvo = aberto ? ANGULO_ABERTO : 0;
    const falta = alvo - dobradica.rotation.y;
    if (Math.abs(falta) > 0.002) { dobradica.rotation.y += falta * k; mexendo = true; } else dobradica.rotation.y = alvo;
    // O elástico só abraça a capa quando ela está praticamente fechada.
    elasticoFrente.visible = !aberto && dobradica.rotation.y > -0.03;
    elasticoAtras.visible = !elasticoFrente.visible;
    // Fechado, o tassel pende do lado de fora da argola; aberto, desliza pelo arame até o lado da contracapa.
    const ang = Math.PI * (1 + 0.5 * dobradica.rotation.y / ANGULO_ABERTO);
    tassel.position.set(argola.xc + argola.R * Math.cos(ang), 0, argola.R * Math.sin(ang));
    tassel.rotation.y = -ang;

    if (alvoCamera) {
      // Interpola em coordenadas esféricas para a câmera contornar o caderno, sem atravessá-lo.
      const de = new THREE.Spherical().setFromVector3(camera.position.clone().sub(controles.target));
      const para = new THREE.Spherical().setFromVector3(alvoCamera.pos.clone().sub(alvoCamera.centro));
      let giro = para.theta - de.theta;
      giro = Math.atan2(Math.sin(giro), Math.cos(giro));
      de.theta += giro * k; de.phi += (para.phi - de.phi) * k; de.radius += (para.radius - de.radius) * k;
      controles.target.lerp(alvoCamera.centro, k);
      camera.position.setFromSpherical(de).add(controles.target);
      if (camera.position.distanceTo(alvoCamera.pos) < 0.05) alvoCamera = null;
      mexendo = true;
    }
    if (controles.update()) mexendo = true;
    renderer.render(cena, camera);
    if (mexendo) pedirQuadro();
  }
  function pedirQuadro() {
    if (!pendente) { pendente = true; requestAnimationFrame(quadro); }
  }

  // Converte a posição do ponteiro em milímetros na arte aberta (verso e frente).
  const raio = new THREE.Raycaster();
  function pontoNaCapa(e) {
    const r = renderer.domElement.getBoundingClientRect();
    raio.setFromCamera(new THREE.Vector2(((e.clientX - r.left) / r.width) * 2 - 1, 1 - ((e.clientY - r.top) / r.height) * 2), camera);
    const toque = raio.intersectObjects(capas)[0];
    if (!toque || toque.object.material[toque.face.materialIndex] !== matArte) return null;
    const { larguraCapa, alturaCapa } = medidasAtuais;
    return [toque.uv.x * larguraCapa * 2, (1 - toque.uv.y) * alturaCapa];
  }
  // Toque sem arrastar; arrastar continua girando o caderno.
  let toque = null;
  container.addEventListener('pointerdown', (e) => { toque = e.isPrimary ? e : null; }, true);
  container.addEventListener('pointerup', (e) => {
    const parado = toque?.pointerId === e.pointerId && Math.hypot(e.clientX - toque.clientX, e.clientY - toque.clientY) < 5;
    toque = null;
    const p = parado && pontoNaCapa(e);
    if (p) aoTocarCapa(...p);
  });
  container.addEventListener('pointermove', (e) => {
    if (e.buttons || e.pointerType !== 'mouse') return;
    const p = pontoNaCapa(e);
    container.classList.toggle('sobre-texto', Boolean(p && haAlgoEm(...p)));
  });

  controles.addEventListener('start', () => { alvoCamera = null; });
  controles.addEventListener('change', pedirQuadro);

  new ResizeObserver(() => {
    const { clientWidth: w, clientHeight: h } = container;
    if (!w || !h) return;
    renderer.setSize(w, h);
    camera.aspect = w / h;
    camera.updateProjectionMatrix();
    const { pos, centro } = destinoDaVista(vistaAtual);
    const d = pos.distanceTo(centro);
    controles.minDistance = d * 0.45;
    controles.maxDistance = d * 1.6;
    irPara(vistaAtual, true);
  }).observe(container);

  return {
    atualizar,
    irPara,
    mostrarCaneta(sim) { caneta.visible = sim; irPara(vistaAtual); },
  };
}

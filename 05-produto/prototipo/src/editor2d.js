// Editor plano da capa: mover, redimensionar, girar e escrever direto na arte.
// O 3D fica parado enquanto ele está aberto. Medidas em milímetros; escala = pixels por mm.
import { modelo, medidas, novoTexto, novaImagem, faixaDaFace, FACES } from './modelo.js';
import { desenharFundo, desenharAcabamento } from './arte.js';
import { blocosDeTexto, moverTexto, desenharTextos, areaSegura, avisoDeLeitura, corDaLetra, familia, itemEm, imagens, avisoDaImagem, limitar } from './textos.js';
import { abrirFoto } from './personalizacao.js';

const $ = (s) => document.querySelector(s);
const criar = (tag, classe) => Object.assign(document.createElement(tag), { className: classe });
const CORPO = 40; // Letra do campo de escrita, ampliada ou reduzida por transform: evita o zoom automático do iPhone.
const IMA = 7; // Distância, em pixels, para o texto encaixar em uma guia.
const { texto: regras, imagem: regrasImagem, maximoPorFace } = modelo.areas;

export function criarEditor({ escolha, criarOpcoes, aoMudar }) {
  const mesa = $('#mesa'), folha = $('#folha'), fundo = $('#fundo'), camada = $('#camada');
  const escrita = $('#escrita'), margem = $('#margem'), guiaX = $('#guiaX'), guiaY = $('#guiaY');
  let face = 'frente', erroImagem = '', destino = null; // destino do arquivo: { id } troca, { face } adiciona
  let contador = 0; // os códigos não se repetem, nem depois de desfazer
  const caixas = new Map();
  let escala = 1, selecionado = null, editando = null, gesto = null, guias = {}, aberto = null, pendente = false;
  let pilha = [JSON.stringify(escolha.itens)], indice = 0;

  const corAtual = () => modelo.opcoes.cor.find((c) => c.id === escolha.cor);
  const blocos = () => blocosDeTexto(escolha, face, editando);
  const largura = () => faixaDaFace(face).largura;
  const altura = () => medidas(escolha).alturaCapa;
  const blocoDe = (id) => blocos().find((b) => b.id === id);
  const atual = () => escolha.itens[selecionado];
  const ehImagem = (id) => escolha.itens[id]?.tipo === 'imagem';

  // Histórico ----------------------------------------------------------------
  function registrar() {
    erroImagem = '';
    const agora = JSON.stringify(escolha.itens);
    if (agora !== pilha[indice]) { pilha = [...pilha.slice(0, indice + 1), agora]; indice++; aoMudar(); }
    mostrar();
  }
  function andar(passo) {
    terminarEscrita();
    if (!pilha[indice + passo]) return;
    indice += passo;
    gesto = null;
    const antes = escolha.itens, depois = JSON.parse(pilha[indice]);
    const mudou = Object.keys({ ...antes, ...depois }).find((id) => JSON.stringify(antes[id]) !== JSON.stringify(depois[id]));
    escolha.itens = depois;
    if (mudou) trocarFace((depois[mudou] ?? antes[mudou]).face); // mostra o que foi desfeito
    if (selecionado && !blocoDe(selecionado)) selecionado = null;
    aoMudar();
    mostrar();
  }
  $('#desfazer').addEventListener('click', () => andar(-1));
  $('#refazer').addEventListener('click', () => andar(1));

  function trocarFace(nova) {
    if (nova === face) return;
    terminarEscrita();
    face = nova; selecionado = null; aberto = null;
    desenhar();
  }
  for (const b of document.querySelectorAll('[data-face]')) b.addEventListener('click', () => trocarFace(b.dataset.face));

  // Desenho ------------------------------------------------------------------
  function desenhar() {
    const m = medidas(escolha);
    const w = mesa.clientWidth, h = mesa.clientHeight;
    if (!w || !h) return;
    escala = Math.max(0.5, Math.min((w - 40) / largura(), (h - 44) / m.alturaCapa));
    folha.style.width = `${largura() * escala}px`;
    folha.style.height = `${m.alturaCapa * escala}px`;
    const nitidez = escala * Math.min(devicePixelRatio, 2);
    for (const c of [fundo, camada]) { c.width = Math.round(largura() * nitidez); c.height = Math.round(m.alturaCapa * nitidez); }
    desenharFundo(fundo, escolha, face);
    // Preto e branco vale só para o que é impresso; elástico, furos e metais ficam com a cor real.
    fundo.style.filter = escolha.impressao === 'pb' ? 'grayscale(1)' : '';
    fundo.setAttribute('aria-label', `${FACES[face]} do caderno`);
    mostrar();
  }

  const posicionar = (el, b) => {
    el.style.left = `${b.x * escala}px`; el.style.top = `${b.y * escala}px`;
  };

  // Só a camada de textos é refeita durante um gesto; a estampa fica como está.
  function mostrar() {
    const c = camada.getContext('2d'), e = camada.width / largura();
    c.setTransform(1, 0, 0, 1, 0, 0);
    c.clearRect(0, 0, camada.width, camada.height);
    c.setTransform(e, 0, 0, e, 0, 0);
    c.filter = escolha.impressao === 'pb' ? 'grayscale(1)' : 'none';
    desenharTextos(c, escolha, face, corAtual(), editando);
    c.filter = 'none';
    desenharAcabamento(c, escolha, face);

    const lista = blocos();
    for (const [id, el] of caixas) {
      el.hidden = !lista.some((b) => b.id === id);
      if (!escolha.itens[id]) { el.remove(); caixas.delete(id); }
    }
    for (const [ordem, b] of lista.entries()) {
      const { id } = b, el = caixas.get(id) ?? criarCaixa(id);
      posicionar(el, b);
      el.style.width = `${b.w * escala}px`; el.style.height = `${b.h * escala}px`;
      el.style.transform = `translate(-50%,-50%) rotate(${b.rad}rad)`;
      // A imagem fica sempre embaixo dos textos. O item escolhido sobe, para as alças ficarem ao alcance.
      el.style.zIndex = (b.imagem ? 0 : 100) + (id === selecionado ? 90 : ordem);
      el.classList.toggle('ativa', id === selecionado);
      el.classList.toggle('pequena', Math.min(b.w, b.h) * escala < 34);
      el.classList.toggle('dentro', b.y + b.ch / 2 > altura() - 8); // alça de giro para dentro, para não sumir
      el.classList.toggle('escrevendo', id === editando);
      el.setAttribute('aria-label', `${b.imagem ? 'Imagem' : 'Texto'}: ${b.imagem ? '' : `${b.conteudo}. `}Setas movem, Enter ${b.imagem ? 'troca' : 'edita'}, Delete exclui.`);
    }

    const emEdicao = editando && lista.find((b) => b.id === editando);
    escrita.hidden = !emEdicao;
    if (emEdicao) {
      const k = (emEdicao.tamanho * escala) / CORPO, { t } = emEdicao;
      posicionar(escrita, emEdicao);
      Object.assign(escrita.style, {
        width: `${(emEdicao.w * escala) / k}px`, height: `${(emEdicao.h * escala) / k}px`,
        // A folga extra evita que a última letra role o campo.
        padding: { esquerda: '.15em 0 0 .45em', centro: '.15em .2em 0', direita: '.15em .45em 0 0' }[t.alinhar],
        textAlign: { esquerda: 'left', centro: 'center', direita: 'right' }[t.alinhar],
        fontFamily: familia(t.fonte), fontWeight: t.negrito ? 700 : 400, fontStyle: t.italico ? 'italic' : 'normal',
        textDecoration: t.sublinhado ? 'underline' : 'none', textTransform: t.maiusculas ? 'uppercase' : 'none',
        letterSpacing: `${t.espaco}em`, lineHeight: t.entrelinha, opacity: t.opacidade,
        color: corDaLetra(t, corAtual()),
        filter: escolha.impressao === 'pb' ? 'grayscale(1)' : '',
        transform: `translate(-50%,-50%) rotate(${emEdicao.rad}rad) scale(${k})`,
      });
    }

    const a = areaSegura(escolha, face);
    margem.hidden = !gesto?.ativo || ehImagem(gesto.id);
    Object.assign(margem.style, { left: `${a.x0 * escala}px`, top: `${a.y0 * escala}px`, width: `${(a.x1 - a.x0) * escala}px`, height: `${(a.y1 - a.y0) * escala}px` });
    guiaX.hidden = guias.x === undefined; guiaY.hidden = guias.y === undefined;
    guiaX.style.left = `${guias.x * escala}px`; guiaY.style.top = `${guias.y * escala}px`;
    mostrarBarra(lista);
  }
  function pedir() {
    if (pendente) return;
    pendente = true;
    requestAnimationFrame(() => { pendente = false; mostrar(); });
  }

  const marcar = (grupo, valor) => {
    for (const r of document.querySelectorAll(`input[name=${grupo}]`)) r.checked = r.value === String(valor);
  };

  function mostrarBarra(lista) {
    const b = lista.find((i) => i.id === selecionado);
    $('#barraTexto').hidden = !b;
    $('#barraVazia').hidden = Boolean(b);
    if (!b) aberto = null;
    $('#painelOpcoes').hidden = !aberto;
    for (const p of document.querySelectorAll('[data-painel]')) p.hidden = p.dataset.painel !== aberto;
    for (const p of document.querySelectorAll('[data-abre]')) p.setAttribute('aria-expanded', p.dataset.abre === aberto);
    for (const f of document.querySelectorAll('[data-face]')) f.setAttribute('aria-pressed', f.dataset.face === face);
    $('#desfazer').disabled = indice === 0;
    $('#refazer').disabled = indice === pilha.length - 1;

    let dica = lista.length ? 'Toque em um item para mover ou mudar.' : 'Adicione um texto.';
    let aviso = erroImagem;
    if (b) {
      const { t } = b;
      const mostra = { texto: !b.imagem, imagem: Boolean(b.imagem) };
      for (const el of document.querySelectorAll('#editor2d [data-so]')) el.hidden = !mostra[el.dataset.so];
      marcar('posicao', t.pos.tipo === 'grade' ? `${t.pos.coluna}${t.pos.linha}` : t.pos.tipo);
      for (const el of document.querySelectorAll('[data-campo]')) if (el.dataset.campo in t) el.value = t[el.dataset.campo];
      const iguais = lista.filter((o) => Boolean(o.imagem) === Boolean(b.imagem));
      $('#paraTras').disabled = iguais[0] === b;
      $('#paraFrente').disabled = iguais.at(-1) === b;
      for (const el of document.querySelectorAll('[data-liga]')) el.setAttribute('aria-pressed', Boolean(t[el.dataset.liga]));
    }
    if (b?.imagem) {
      $('#medidaImagem').textContent = `${Math.round(b.w)} × ${Math.round(b.h)} mm`;
      aviso ||= avisoDaImagem(b);
      dica = 'Arraste para mover. Os cantos mudam o tamanho, e os lados recortam.';
    } else if (b) {
      const { t } = b;
      if (document.activeElement !== $('#tamanho')) $('#tamanho').value = Math.round(b.tamanho);
      for (const grupo of ['fonte', 'giro', 'alinhar', 'efeito']) marcar(grupo, t[grupo]);
      for (const [grupo, outra, valor] of [['corTexto', '#outraCor', t.cor], ['corFundo', '#outroFundo', t.fundo]]) {
        const pronta = modelo.opcoes[grupo].find((c) => c.hex === valor);
        marcar(grupo, pronta?.id);
        $(outra).parentElement.classList.toggle('ativa', !pronta);
        if (!pronta) $(outra).value = valor;
      }
      $('#nomeFonte').textContent = modelo.opcoes.fonte.find((f) => f.id === t.fonte).nome;
      $('#nomeFonte').style.fontFamily = familia(t.fonte);
      $('#amostraCor').style.background = corDaLetra(t, corAtual());
      $('#amostraFundo').style.background = t.fundo ?? '';
      $('#amostraFundo').classList.toggle('vazia', !t.fundo);
      aviso ||= [b.reduzido && 'A letra foi reduzida para caber.', avisoDeLeitura(t, corAtual(), escolha.estampa)].filter(Boolean).join(' ');
      dica = 'Arraste para mover ou puxe os cantos. Toque de novo para escrever.';
      if (editando) dica = `Até ${regras.limite} letras. Enter pula linha; toque fora para terminar.`;
    }
    if (b && gesto?.tipo === 'girar' && gesto.ativo) { dica = `Giro de ${b.t.giro}°`; aviso = ''; }
    const linha = $('#dica');
    if (linha.textContent !== (aviso || dica)) linha.textContent = aviso || dica;
    linha.classList.toggle('alerta', Boolean(aviso));
  }

  // Seleção e escrita --------------------------------------------------------
  function selecionar(id) {
    if (editando && editando !== id) terminarEscrita();
    if (selecionado === id) return;
    selecionado = id;
    erroImagem = '';
    mostrar();
  }
  // Põe um item novo na face. A imagem só é criada depois que o arquivo abre.
  function adicionar(tipo, naFace = face) {
    trocarFace(naFace);
    terminarEscrita();
    desenhar();
    const quantos = Object.values(escolha.itens).filter((t) => t.face === face && t.tipo === tipo).length;
    if (quantos >= maximoPorFace) {
      selecionar(null);
      erroImagem = `Cada face aceita até ${maximoPorFace} ${tipo === 'texto' ? 'textos' : 'imagens'}.`;
      mostrar();
      return;
    }
    if (tipo === 'imagem') { escolherArquivo({ face }); return; }
    const id = `texto-${++contador}`;
    escolha.itens[id] = novoTexto(face, quantos ? 7 : 13);
    aoMudar();
    escrever(id);
  }
  function escolherArquivo(alvo) {
    terminarEscrita();
    destino = alvo;
    $('#arquivoImagem').click();
  }
  // Escreve no texto ou, se o item for uma imagem, troca o arquivo.
  function escrever(id) {
    trocarFace(escolha.itens[id].face);
    if (ehImagem(id)) { escolherArquivo({ id }); return; }
    selecionar(id);
    editando = id;
    aberto = null;
    escrita.maxLength = regras.limite;
    escrita.placeholder = 'Texto';
    escrita.setAttribute('aria-label', 'Texto');
    escrita.value = escolha.itens[id].conteudo;
    mostrar();
    escrita.focus({ preventScroll: true });
    escrita.select();
  }
  function terminarEscrita() {
    if (!editando) return;
    const id = editando;
    editando = null;
    escolha.itens[id].conteudo = escrita.value.trim();
    escrita.blur();
    if (!escolha.itens[id].conteudo) excluir(id);
    else registrar();
  }
  function excluir(id) {
    gesto = null;
    if (selecionado === id) selecionado = null;
    // Um texto novo que ficou vazio some sem deixar marca no histórico.
    const guardado = id in JSON.parse(pilha[indice]);
    if (guardado) fixarPosicoes(); // os outros itens não mudam de lugar
    delete escolha.itens[id];
    if (!guardado) aoMudar();
    registrar();
  }
  function duplicar(id) {
    const original = escolha.itens[id], b = blocoDe(id), { tipo } = original;
    if (Object.values(escolha.itens).filter((t) => t.face === face && t.tipo === tipo).length >= maximoPorFace) { adicionar(tipo); return; }
    const novo = `${tipo}-${++contador}`;
    fixarPosicoes();
    escolha.itens[novo] = structuredClone(original);
    moverTexto(escolha, novo, b.x + 6, b.y + 6);
    registrar();
    selecionar(novo);
  }
  // A ordem dos itens é a ordem das camadas.
  function mudarCamada(id, paraFrente) {
    fixarPosicoes();
    const { [id]: item, ...outros } = escolha.itens;
    escolha.itens = paraFrente ? { ...outros, [id]: item } : { [id]: item, ...outros };
    registrar();
  }
  $('#arquivoImagem').addEventListener('change', async (e) => {
    const [arquivo] = e.target.files, alvo = destino;
    e.target.value = '';
    if (!arquivo) return;
    try {
      const imagem = await abrirFoto(arquivo), chave = `imagem-${imagens.size + 1}`;
      imagens.set(chave, imagem);
      terminarEscrita();
      let { id } = alvo;
      // Ao trocar, a moldura continua com a mesma medida e no mesmo lugar.
      if (id && escolha.itens[id]) Object.assign(escolha.itens[id], { imagem: chave, zoom: 1, rx: 0, ry: 0, volta: 0 });
      else {
        const naFace = alvo.face ?? face;
        id = `imagem-${++contador}`;
        escolha.itens[id] = novaImagem(naFace, chave, ...medidaInicial(naFace, imagem));
      }
      registrar();
      trocarFace(escolha.itens[id].face);
      selecionar(id);
    } catch (erro) {
      console.warn(erro);
      erroImagem = 'Não foi possível abrir essa imagem. Use JPG ou PNG.';
      mostrar();
    }
  });
  function medidaInicial(naFace, { w, h }) {
    const { lado, minimo } = regrasImagem;
    const k = lado / Math.max(w, h);
    return [Math.max(minimo, w * k), Math.max(minimo, h * k)];
  }
  escrita.addEventListener('input', () => { escolha.itens[editando].conteudo = escrita.value; mostrar(); });
  escrita.addEventListener('blur', terminarEscrita);
  escrita.addEventListener('keydown', (e) => {
    if (e.key !== 'Escape' && !(e.key === 'Enter' && (e.ctrlKey || e.metaKey))) return;
    e.preventDefault();
    e.stopPropagation();
    const id = editando;
    terminarEscrita();
    caixas.get(id)?.focus();
  });

  // Gestos -------------------------------------------------------------------
  const ponto = (e) => {
    const r = folha.getBoundingClientRect();
    return { x: (e.clientX - r.left) / escala, y: (e.clientY - r.top) / escala };
  };
  // Posições automáticas viram fixas, para um texto não empurrar o outro durante o gesto.
  const fixarPosicoes = () => { for (const b of blocos()) b.t.pos = { tipo: 'livre', x: b.x, y: b.y }; };

  // Guias: centro da área e dos outros itens. A imagem também encaixa no centro e nas bordas da face.
  // Cada alvo tem o centro que o item assume e a linha que aparece.
  function encaixar(b, eixo, valor) {
    const a = areaSegura(escolha, face), lado = eixo === 'x' ? largura() : altura(), meio = (eixo === 'x' ? b.cw : b.ch) / 2;
    const centros = [(a[`${eixo}0`] + a[`${eixo}1`]) / 2, ...blocos().filter((o) => o.id !== b.id).map((o) => o[eixo])];
    if (b.imagem) centros.push(lado / 2);
    const alvos = centros.map((c) => ({ centro: c, linha: c }));
    if (b.imagem) alvos.push({ centro: meio, linha: 0 }, { centro: lado - meio, linha: lado });
    const perto = alvos.sort((p, q) => Math.abs(p.centro - valor) - Math.abs(q.centro - valor))[0];
    return Math.abs(perto.centro - valor) * escala <= IMA ? perto : undefined;
  }

  const gestos = {
    mover(g, p) {
      const x = g.b.x + p.x - g.p.x, y = g.b.y + p.y - g.p.y;
      const ex = encaixar(g.b, 'x', x), ey = encaixar(g.b, 'y', y);
      moverTexto(escolha, g.id, ex?.centro ?? x, ey?.centro ?? y);
      const b = blocoDe(g.id), linha = (alvo, v) => (alvo && Math.abs(v - alvo.centro) < 0.01 ? alvo.linha : undefined);
      guias = { x: linha(ex, b.x), y: linha(ey, b.y) };
    },
    // O canto oposto fica parado, como em editores de imagem.
    tamanho(g, p) {
      const { b, sx, sy } = g, cos = Math.cos(b.rad), sen = Math.sin(b.rad);
      const d = { x: sx * b.w * cos - sy * b.h * sen, y: sx * b.w * sen + sy * b.h * cos };
      const ancora = { x: b.x - d.x / 2, y: b.y - d.y / 2 };
      const alvo = { x: p.x - g.p.x + d.x, y: p.y - g.p.y + d.y };
      let k = (alvo.x * d.x + alvo.y * d.y) / (d.x ** 2 + d.y ** 2);
      if (b.imagem) k = ampliarImagem(g.id, b, k);
      else { definirTamanho(g.id, b.tamanho * k); k = escolha.itens[g.id].tamanho / b.tamanho; }
      moverTexto(escolha, g.id, ancora.x + d.x * k / 2, ancora.y + d.y * k / 2);
    },
    // Puxar um lado muda só aquela medida. O lado oposto fica parado.
    lado(g, p) {
      const { b, sx, sy } = g, cos = Math.cos(b.rad), sen = Math.sin(b.rad), t = escolha.itens[g.id];
      const dx = p.x - g.p.x, dy = p.y - g.p.y, { minimo, maximo } = regrasImagem;
      if (sx) t.largura = limitar(b.w + sx * (dx * cos + dy * sen), minimo, maximo);
      if (sy) t.altura = limitar(b.h + sy * (dy * cos - dx * sen), minimo, maximo);
      const mx = sx * (t.largura - b.w) / 2, my = sy * (t.altura - b.h) / 2;
      moverTexto(escolha, g.id, b.x + mx * cos - my * sen, b.y + mx * sen + my * cos);
    },
    girar(g, p) {
      const angulo = (q) => Math.atan2(q.y - g.b.y, q.x - g.b.x);
      let giro = g.giro + (angulo(p) - angulo(g.p)) * 180 / Math.PI;
      const reto = Math.round(giro / 45) * 45;
      giro = Math.abs(giro - reto) < 4 ? reto : Math.round(giro);
      escolha.itens[g.id].giro = ((giro + 540) % 360) - 180;
      // Perto da borda o texto se afasta para caber; a posição parte sempre da original.
      moverTexto(escolha, g.id, g.b.x, g.b.y);
    },
  };
  function definirTamanho(id, valor) {
    const t = escolha.itens[id];
    t.tamanho = limitar(valor, regras.tamanhoMinimo, regras.tamanhoMaximo);
    t.tamanho = Math.min(t.tamanho, blocoDe(id).tamanho);
  }
  // Mantém a proporção e devolve a ampliação que coube nos limites.
  function ampliarImagem(id, { w, h }, k) {
    const { minimo, maximo } = regrasImagem;
    const real = limitar(k, minimo / Math.min(w, h), maximo / Math.max(w, h));
    Object.assign(escolha.itens[id], { largura: w * real, altura: h * real });
    return real;
  }

  function criarCaixa(id) {
    const el = criar('div', 'caixa');
    el.tabIndex = 0;
    el.setAttribute('role', 'button');
    const imagem = ehImagem(id);
    const cantos = [[-1, -1], [1, -1], [1, 1], [-1, 1]], lados = [[0, -1], [0, 1], [-1, 0], [1, 0]];
    for (const [sx, sy] of imagem ? [...lados, ...cantos] : cantos) {
      const lado = !sx || !sy;
      const alca = criar('span', `${lado ? 'lado' : 'canto'} ${['esq', 'meioX', 'dir'][sx + 1]} ${['cima', 'meioY', 'baixo'][sy + 1]}`);
      alca.gesto = { tipo: lado ? 'lado' : 'tamanho', sx, sy };
      el.append(alca);
    }
    const giro = criar('span', 'giro');
    giro.gesto = { tipo: 'girar' };
    el.append(giro);

    el.addEventListener('focus', () => selecionar(id));
    el.addEventListener('pointerdown', (e) => {
      if (gesto || !e.isPrimary || e.button) return;
      const jaEstava = selecionado === id;
      selecionar(id);
      el.setPointerCapture(e.pointerId);
      gesto = { tipo: 'mover', ...e.target.gesto, id, jaEstava, ponteiro: e.pointerId, inicio: e, p: ponto(e), b: blocoDe(id), giro: atual().giro };
    });
    el.addEventListener('pointermove', (e) => {
      if (gesto?.ponteiro !== e.pointerId) return;
      if (!gesto.ativo) {
        if (Math.hypot(e.clientX - gesto.inicio.clientX, e.clientY - gesto.inicio.clientY) < 4) return;
        gesto.ativo = true;
        aberto = null;
        fixarPosicoes();
      }
      gestos[gesto.tipo](gesto, ponto(e));
      pedir();
    });
    const soltar = (e) => {
      if (gesto?.ponteiro !== e.pointerId) return;
      const g = gesto;
      gesto = null; guias = {};
      if (g.ativo) registrar();
      else if (e.type === 'pointerup' && g.tipo === 'mover' && g.jaEstava) {
        if (!ehImagem(id)) { escrever(id); return; }
        // A imagem escolhida cobre as outras; um toque passa para a que aparece na frente naquele ponto.
        const outro = itemEm(escolha, face, g.p.x, g.p.y, 0);
        if (outro) selecionar(outro.id);
      }
    };
    el.addEventListener('pointerup', soltar);
    el.addEventListener('pointercancel', soltar);
    el.addEventListener('keydown', (e) => {
      const n = e.shiftKey ? 5 : 1;
      const passo = { ArrowLeft: [-n, 0], ArrowRight: [n, 0], ArrowUp: [0, -n], ArrowDown: [0, n] }[e.key];
      if (passo) {
        fixarPosicoes();
        const b = blocoDe(id);
        moverTexto(escolha, id, b.x + passo[0], b.y + passo[1]);
        registrar();
      } else if (e.key === 'Enter') escrever(id);
      else if (e.key === 'Delete' || e.key === 'Backspace') excluir(id);
      else if (e.key === 'Escape') { el.blur(); selecionar(null); }
      else return;
      e.preventDefault();
    });
    caixas.set(id, el);
    folha.append(el);
    return el;
  }

  mesa.addEventListener('pointerdown', (e) => {
    if (e.target.closest('.caixa, #escrita')) return;
    terminarEscrita();
    aberto = null;
    selecionado = null;
    mostrar();
  });
  document.addEventListener('keydown', (e) => {
    if (!mesa.clientWidth || editando || !(e.ctrlKey || e.metaKey)) return;
    const tecla = e.key.toLowerCase();
    const passo = tecla === 'y' || (tecla === 'z' && e.shiftKey) ? 1 : tecla === 'z' ? -1 : 0;
    if (passo) { e.preventDefault(); andar(passo); }
    const estilo = { b: 'negrito', i: 'italico', u: 'sublinhado' }[tecla];
    if (estilo && selecionado && !ehImagem(selecionado)) { e.preventDefault(); ajustar({ [estilo]: !atual()[estilo] }); }
  });

  // Barra de opções ----------------------------------------------------------
  const ajustar = (mudanca) => { Object.assign(atual(), mudanca); registrar(); };
  const texto = (t) => Object.assign(document.createElement('span'), { textContent: t });
  criarOpcoes('fonte', (o) => {
    const t = texto(o.nome);
    t.style.fontFamily = familia(o.id);
    return [t];
  }, (o) => ajustar({ fonte: o.id }));
  criarOpcoes('giro', (o) => [texto(o.nome)], (o) => ajustar({ giro: o.id }));
  criarOpcoes('corTexto', (o) => {
    const i = document.createElement('i');
    i.style.background = o.hex ?? 'conic-gradient(#1f5560 50%, #fffdf8 0)';
    return [i, texto(o.nome)];
  }, (o) => ajustar({ cor: o.hex }));
  criarOpcoes('corFundo', (o) => {
    const i = document.createElement('i');
    if (o.hex) i.style.background = o.hex; else i.className = 'vazia';
    return [i, texto(o.nome)];
  }, (o) => ajustar({ fundo: o.hex }));
  for (const grupo of ['alinhar', 'efeito']) criarOpcoes(grupo, (o) => [texto(o.nome)], (o) => ajustar({ [grupo]: o.id }));
  for (const [id, campo] of [['#outraCor', 'cor'], ['#outroFundo', 'fundo']]) {
    $(id).addEventListener('input', (e) => { atual()[campo] = e.target.value; pedir(); });
    $(id).addEventListener('change', registrar);
  }
  // Controles deslizantes e botões de ligar e desligar dizem no HTML qual campo mudam.
  for (const el of document.querySelectorAll('[data-campo]')) {
    el.addEventListener('input', () => { atual()[el.dataset.campo] = Number(el.value); pedir(); });
    el.addEventListener('change', registrar);
  }
  for (const el of document.querySelectorAll('[data-liga]')) el.addEventListener('click', () => ajustar({ [el.dataset.liga]: !atual()[el.dataset.liga] }));

  const linhas = ['Em cima', 'No meio', 'Embaixo'], colunas = ['à esquerda', 'no centro', 'à direita'];
  linhas.forEach((l, linha) => colunas.forEach((c, coluna) => {
    const rotulo = document.createElement('label');
    rotulo.title = `${l}, ${c}`;
    const r = Object.assign(document.createElement('input'), { type: 'radio', name: 'posicao', value: `${coluna}${linha}` });
    r.setAttribute('aria-label', rotulo.title);
    r.addEventListener('change', () => ajustar({ pos: { tipo: 'grade', coluna, linha } }));
    rotulo.append(r, document.createElement('i'));
    $('#grade').append(rotulo);
  }));
  $('#posAuto').addEventListener('change', () => ajustar({ pos: { tipo: 'auto' } }));

  for (const b of document.querySelectorAll('[data-abre]')) b.addEventListener('click', () => {
    aberto = aberto === b.dataset.abre ? null : b.dataset.abre;
    // Abre do lado oposto ao texto, para não cobrir o que está sendo mudado.
    $('#painelOpcoes').classList.toggle('embaixo', blocoDe(selecionado).y < medidas(escolha).alturaCapa / 2);
    mostrar();
  });
  for (const [id, passo] of [['menor', -1], ['maior', 1]]) $(`#${id}`).addEventListener('click', () => {
    const b = blocoDe(selecionado);
    if (!b.imagem) definirTamanho(selecionado, Math.round(b.tamanho) + passo);
    else { const maior = Math.max(b.w, b.h); ampliarImagem(selecionado, b, (Math.round(maior) + passo) / maior); }
    registrar();
  });
  $('#tamanho').addEventListener('change', (e) => {
    const valor = Number(e.target.value);
    if (valor) definirTamanho(selecionado, valor);
    registrar();
    e.target.value = Math.round(blocoDe(selecionado).tamanho);
  });
  const formatos = {
    original(b) {
      const { w, h } = b.imagem, k = Math.max(b.w, b.h) / Math.max(w, h);
      return { formato: 'retangular', largura: w * k, altura: h * k, zoom: 1, volta: 0 };
    },
    quadrada: (b) => ({ formato: 'retangular', largura: Math.min(b.w, b.h), altura: Math.min(b.w, b.h) }),
    redonda: (b) => ({ formato: 'redonda', largura: Math.min(b.w, b.h), altura: Math.min(b.w, b.h) }),
    // Passa 0,5 mm de cada borda, para não sobrar um fio da estampa.
    inteira: () => ({ formato: 'retangular', moldura: false, giro: 0, largura: largura() + 1, altura: altura() + 1, pos: { tipo: 'livre', x: largura() / 2, y: altura() / 2 } }),
  };
  for (const el of document.querySelectorAll('[data-formato]')) el.addEventListener('click', () => ajustar(formatos[el.dataset.formato](blocoDe(selecionado))));
  $('#girarImagem').addEventListener('click', () => ajustar({ giro: ((atual().giro + 90 + 540) % 360) - 180 }));
  $('#trocarImagem').addEventListener('click', () => escrever(selecionado));
  $('#excluir').addEventListener('click', () => excluir(selecionado));
  $('#duplicar').addEventListener('click', () => duplicar(selecionado));
  $('#paraFrente').addEventListener('click', () => mudarCamada(selecionado, true));
  $('#paraTras').addEventListener('click', () => mudarCamada(selecionado, false));
  for (const b of document.querySelectorAll('#barraVazia button')) b.addEventListener('click', () => adicionar(b.dataset.novo));

  new ResizeObserver(desenhar).observe(mesa);

  return {
    desenhar,
    trocarFace,
    face: () => face,
    adicionar,
    abrir(id) {
      if (id) trocarFace(escolha.itens[id].face);
      desenhar();
      selecionar(id ?? null);
    },
    fechar() { terminarEscrita(); aberto = null; selecionado = null; },
  };
}

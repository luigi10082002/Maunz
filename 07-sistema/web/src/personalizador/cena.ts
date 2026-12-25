// O caderno wire-o em 3D (trazido do protótipo). Baixado só quando o personalizador abre.
import * as THREE from 'three'
import { OrbitControls } from 'three/addons/controls/OrbitControls.js'
import { RoomEnvironment } from 'three/addons/environments/RoomEnvironment.js'
import { desenharBordaDasFolhas, desenharCapa, desenharPagina } from './arte'
import { ELASTICO, furosDoWireo, medidas, type Peca } from './peca'

/** 1 unidade da cena = 1 cm. */
const cm = (mm: number) => mm / 10
const ANGULO_ABERTO = -2.75
/** Quanto o pingente do tassel fica para fora do arame (cm). */
const TASSEL_FORA = 0.8

const VISTAS = {
  frente: { pos: [0.42, 0.22, 1], aberto: false },
  lateral: { pos: [-1, 0.3, 0.55], aberto: false },
  verso: { pos: [-0.3, 0.16, -1], aberto: false },
  aberto: { pos: [0.02, 0.2, 1], aberto: true },
}
export type Vista = keyof typeof VISTAS

export type Cena = { atualizar(peca: Peca): void; irPara(vista: Vista): void; destruir(): void }

/** Lança se o navegador não der WebGL. `aoDesenhar` é chamado depois do primeiro quadro. */
export function criarCena(container: HTMLElement, aoDesenhar: () => void): Cena {
  const celular = matchMedia('(max-width: 767px)').matches
  const renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true })
  renderer.setPixelRatio(Math.min(devicePixelRatio, 2))
  renderer.shadowMap.enabled = true
  renderer.shadowMap.type = THREE.PCFShadowMap
  container.append(renderer.domElement)

  const cena = new THREE.Scene()
  const camera = new THREE.PerspectiveCamera(30, 1, 1, 300)
  const controles = new OrbitControls(camera, renderer.domElement)
  controles.enableDamping = true
  controles.enablePan = false
  controles.maxPolarAngle = Math.PI * 0.54

  cena.add(new THREE.HemisphereLight('#ffffff', '#d3d7d8', 2.3))
  const luz = new THREE.DirectionalLight('#ffffff', 2)
  luz.position.set(-13, 38, 30)
  luz.castShadow = true
  luz.shadow.mapSize.setScalar(celular ? 1024 : 2048)
  Object.assign(luz.shadow.camera, { left: -26, right: 26, top: 26, bottom: -26, near: 5, far: 90 })
  luz.shadow.bias = -0.0006
  luz.shadow.normalBias = 0.03
  luz.shadow.radius = 5
  cena.add(luz)
  const luzVerso = new THREE.DirectionalLight('#ffffff', 1.5)
  luzVerso.position.set(16, 16, -24)
  cena.add(luzVerso)

  // Tudo o que ocupa a GPU fora das malhas, para soltar ao sair da tela.
  const descartaveis: { dispose(): void }[] = [controles, luz]
  const guardar = <T extends { dispose(): void }>(x: T) => (descartaveis.push(x), x)

  const chao = new THREE.Mesh(guardar(new THREE.PlaneGeometry(160, 160)), guardar(new THREE.ShadowMaterial({ opacity: 0.16 })))
  chao.rotation.x = -Math.PI / 2
  chao.receiveShadow = true
  cena.add(chao)

  const textura = (canvas: HTMLCanvasElement) => {
    const t = guardar(new THREE.CanvasTexture(canvas))
    t.colorSpace = THREE.SRGBColorSpace
    t.anisotropy = Math.min(8, renderer.capabilities.getMaxAnisotropy())
    return t
  }
  const fosco = (extra?: THREE.MeshStandardMaterialParameters) => guardar(new THREE.MeshStandardMaterial({ roughness: 0.78, ...extra }))
  // Reflexo de uma sala neutra, para o metal e o brilho do BOPP terem o que refletir.
  const pmrem = new THREE.PMREMGenerator(renderer)
  const sala = new RoomEnvironment()
  const reflexo = guardar(pmrem.fromScene(sala, 0.04)).texture
  sala.dispose()
  pmrem.dispose()

  const telaCapa = document.createElement('canvas')
  const telaPagina = document.createElement('canvas')
  const telaBorda = document.createElement('canvas')
  const telaLetra = document.createElement('canvas')
  telaLetra.width = telaLetra.height = 128
  desenharBordaDasFolhas(telaBorda)

  // A arte da capa recebe o acabamento: BOPP brilhante ou fosco, com ou sem folha glossy.
  const matArte = guardar(new THREE.MeshPhysicalMaterial({ envMap: reflexo }))
  const matCapa = fosco()
  const matGuarda = fosco({ color: '#f3efe6' })
  const matPagina = fosco({ roughness: 0.95 })
  const matBorda = fosco({ map: textura(telaBorda), roughness: 0.95 })
  const matBordaDeitada = fosco({ map: textura(telaBorda), roughness: 0.95 })
  matBordaDeitada.map!.center.set(0.5, 0.5)
  matBordaDeitada.map!.rotation = Math.PI / 2
  const matElastico = fosco({ roughness: 0.9 })
  const matArame = fosco({ roughness: 0.3, metalness: 0.2, envMap: reflexo, envMapIntensity: 0.6 })
  const matFuro = fosco({ color: '#2a2a2a' })
  const matDourado = fosco({ color: '#e2bf63', metalness: 1, roughness: 0.18, envMap: reflexo })
  const matPonteira = fosco({ metalness: 1, roughness: 0.18, envMap: reflexo })
  const matEspelho = fosco({ metalness: 1, roughness: 0.04, envMap: reflexo })
  const matTassel = fosco({ roughness: 1 })
  const matLetra = fosco({ map: textura(telaLetra), transparent: true, metalness: 0.6, roughness: 0.25, envMap: reflexo, side: THREE.DoubleSide })

  const livro = new THREE.Group()
  const dobradica = new THREE.Group() // gira em volta do wire-o
  const elastico = new THREE.Group()
  const elasticoFrente = new THREE.Group()
  const elasticoAtras = new THREE.Group() // com o caderno aberto, o elástico fica esticado na contracapa
  const tassel = new THREE.Group()
  let argola = { xc: 0, R: 1 } // argola do wire-o onde o tassel fica preso
  livro.add(dobradica, elastico, tassel)
  elastico.add(elasticoFrente, elasticoAtras)
  cena.add(livro)

  const peca = (pai: THREE.Object3D, geo: THREE.BufferGeometry, material: THREE.Material | THREE.Material[], x: number, y: number, z: number) => {
    const m = new THREE.Mesh(geo, material)
    m.position.set(x, y, z)
    m.castShadow = m.receiveShadow = true
    pai.add(m)
    return m
  }
  const caixa = (pai: THREE.Object3D, w: number, h: number, d: number, x: number, y: number, z: number, material: THREE.Material | THREE.Material[]) =>
    peca(pai, new THREE.BoxGeometry(w, h, d), material, x, y, z)

  // Recorta a faixa [u0, u1] da arte aberta para uma face da caixa (ordem: +x, -x, +y, -y, +z, -z).
  const recortar = (malha: THREE.Mesh, face: number, u0: number, u1: number) => {
    const uv = malha.geometry.attributes.uv
    for (let i = face * 4; i < face * 4 + 4; i++) uv.setX(i, u0 + uv.getX(i) * (u1 - u0))
  }

  function esvaziar(grupo: THREE.Object3D) {
    for (const filho of [...grupo.children]) {
      if (filho instanceof THREE.Mesh) {
        filho.geometry.dispose()
        grupo.remove(filho)
      } else esvaziar(filho)
    }
  }

  // Cantoneira de metal: triângulo que abraça a capa no canto (x, y). sx e sy apontam para dentro.
  function ponteira(pai: THREE.Object3D, x: number, y: number, z: number, sx: number, sy: number, e: number) {
    const l = 1.2
    const forma = new THREE.Shape([new THREE.Vector2(0, 0), new THREE.Vector2(sx * l, 0), new THREE.Vector2(0, sy * l)])
    const geo = new THREE.ExtrudeGeometry(forma, { depth: e + 0.06, bevelEnabled: false })
    geo.translate(0, 0, -(e + 0.06) / 2)
    peca(pai, geo, matPonteira, x, y, z)
  }

  function desenharLetra(cor: string) {
    const c = telaLetra.getContext('2d')!
    c.clearRect(0, 0, 128, 128)
    c.font = '700 104px Georgia, serif'
    c.textAlign = 'center'
    c.textBaseline = 'middle'
    c.fillStyle = cor
    c.fillText('A', 64, 70) // a letra escolhida pelo cliente entra com os textos
    matLetra.map!.needsUpdate = true
  }

  let atual: Peca | null = null

  function montar(p: Peca) {
    const m = medidas(p)
    const W = cm(p.largura), H = cm(p.altura), T = cm(m.grossura), e = cm(p.espessuraCapa)
    const pw = cm(p.larguraMiolo), ph = cm(p.alturaMiolo), pt = cm(m.espessuraMiolo)
    const y = H / 2
    esvaziar(livro)

    // Verso, miolo e frente alinhados no lado do wire-o (esquerda).
    const verso = caixa(livro, W, H, e, 0, y, -T / 2 + e / 2, [matCapa, matCapa, matCapa, matCapa, matGuarda, matArte])
    recortar(verso, 5, 0, 0.5)
    caixa(livro, pw, ph, pt, -W / 2 + pw / 2, y, 0, [matBorda, matBorda, matBordaDeitada, matBordaDeitada, matPagina, matPagina])

    // O arame passa pelos furos e dá a volta por fora do caderno.
    const R = cm(p.wireo) / 2, furo = cm(p.furo)
    const xFuro = -W / 2 + cm(p.margemFuro) + furo / 2
    const xc = xFuro - Math.sqrt(Math.max(R * R - (T / 2) ** 2, 0.01))
    dobradica.position.set(xc, y, 0)
    const frente = caixa(dobradica, W, H, e, -xc, 0, T / 2 - e / 2, [matCapa, matCapa, matCapa, matCapa, matArte, matGuarda])
    recortar(frente, 4, 0.5, 1)

    // Cada argola dupla do arame passa por um furo quadrado, na frente e no verso.
    const arco = new THREE.TorusGeometry(R, 0.035, 8, 48)
    arco.rotateX(Math.PI / 2)
    const alturas = furosDoWireo(p).map((mm) => y + H / 2 - cm(mm))
    for (const ya of alturas) {
      caixa(dobradica, furo, furo, 0.01, -xc + xFuro, ya - y, T / 2 + 0.005, matFuro)
      caixa(livro, furo, furo, 0.01, xFuro, ya, -T / 2 - 0.005, matFuro)
      for (const d of [-0.05, 0.05]) peca(livro, arco, matArame, xc, ya + d, 0)
    }
    argola = { xc, R }

    if (p.ponteiras)
      for (const [yp, sy] of [[H / 2, -1], [-H / 2, 1]]) {
        ponteira(dobradica, -xc + W / 2, yp, T / 2 - e / 2, -1, sy, e)
        ponteira(livro, W / 2, y + yp, -T / 2 + e / 2, -1, sy, e)
      }

    // Elástico na vertical: preso nos ilhós do verso, passa por cima e por baixo e cobre a frente.
    const f = 0.07
    if (p.elastico) {
      const l = cm(ELASTICO.largura), ex = W / 2 - cm(ELASTICO.distancia), ilhos = cm(ELASTICO.ilhos)
      caixa(elasticoFrente, l, H, f, ex, y, T / 2 + f / 2, matElastico)
      caixa(elasticoFrente, l, f, T + f * 2, ex, H + f / 2, 0, matElastico)
      caixa(elasticoFrente, l, f, T + f * 2, ex, -f / 2, 0, matElastico)
      for (const yi of [H - ilhos / 2, ilhos / 2]) caixa(elastico, l, ilhos, f, ex, yi, -T / 2 - f / 2, matElastico)
      const anel = new THREE.TorusGeometry(0.32, 0.1, 10, 24)
      for (const yi of [H - ilhos, ilhos]) peca(elastico, anel, matDourado, ex, yi, -T / 2 - 0.06)
      caixa(elasticoAtras, l, H - ilhos * 2, f, ex, y, -T / 2 - f * 1.5, matElastico)
      if (p.tag) {
        const disco = new THREE.CylinderGeometry(1.5, 1.5, 0.2, 48).rotateX(Math.PI / 2)
        peca(elasticoFrente, disco, matEspelho, ex, H * 0.38, T / 2 + f + 0.12)
        peca(elasticoAtras, disco, matEspelho, ex, H * 0.38, -T / 2 - f * 2 - 0.1)
      }
    }
    livro.position.y = f

    // Tassel pendurado na primeira argola, por fora do wire-o; a letra vai junto.
    if (p.tassel && alturas.length > 0) {
      const topo = alturas[0], fora = TASSEL_FORA, queda = 1.2, cordao = Math.hypot(fora, queda)
      peca(tassel, new THREE.TorusGeometry(0.12, 0.03, 6, 16), matTassel, 0, topo, 0)
      peca(tassel, new THREE.CylinderGeometry(0.03, 0.03, cordao, 6), matTassel, fora / 2, topo - queda / 2, 0).rotation.z = Math.atan2(fora, queda)
      peca(tassel, new THREE.SphereGeometry(0.32, 16, 12), matDourado, fora, topo - queda - 0.3, 0)
      peca(tassel, new THREE.CylinderGeometry(0.3, 0.6, 6, 24, 1, true), matTassel, fora, topo - queda - 3.4, 0)
      if (p.letra) {
        desenharLetra(p.letra)
        peca(tassel, new THREE.PlaneGeometry(1.8, 1.8), matLetra, fora + 0.4, topo - 2.7, -0.5).rotation.y = (Math.PI * 3) / 4
      }
    }
  }

  function trocarMapa(material: THREE.MeshStandardMaterial, canvas: HTMLCanvasElement) {
    const antigo = material.map
    if (antigo) {
      antigo.dispose()
      descartaveis.splice(descartaveis.indexOf(antigo), 1)
    }
    material.map = textura(canvas)
    material.needsUpdate = true
  }

  function atualizar(p: Peca) {
    atual = p
    montar(p)
    // Textura menor no celular, e nunca maior que o aparelho aceita.
    const lado = Math.min(celular ? 1024 : 2048, renderer.capabilities.maxTextureSize)
    desenharCapa(telaCapa, p, Math.min(8, lado / Math.max(p.largura * 2, p.altura)))
    trocarMapa(matArte, telaCapa)
    desenharPagina(telaPagina, p)
    trocarMapa(matPagina, telaPagina)
    // Elástico, wire-o e metais mantêm a cor real, mesmo na impressão em preto e branco (RN31).
    matCapa.color.set(p.cor)
    if (p.pb) {
      const { r, g, b } = matCapa.color
      matCapa.color.setScalar(0.2126 * r + 0.7152 * g + 0.0722 * b)
    }
    matElastico.color.set(p.elastico ?? '#000000')
    matArame.color.set(p.corWireo)
    matTassel.color.set(p.tassel ?? '#000000')
    matEspelho.color.set(p.tag ?? '#000000')
    matPonteira.color.set(p.ponteiras ?? '#000000')
    // A folha glossy deixa o BOPP brilhante ainda mais liso.
    Object.assign(
      matArte,
      p.brilho
        ? { roughness: p.glossy ? 0.32 : 0.45, clearcoat: 1, clearcoatRoughness: p.glossy ? 0.05 : 0.15, envMapIntensity: 0.5 }
        : { roughness: 0.85, clearcoat: 0, clearcoatRoughness: 0, envMapIntensity: 0.15 },
    )
    enquadrar()
  }

  let vista: Vista = 'frente'
  let alvoCamera: { centro: THREE.Vector3; pos: THREE.Vector3 } | null = null
  const semMovimento = matchMedia('(prefers-reduced-motion: reduce)')

  function destinoDaVista() {
    const v = VISTAS[vista]
    const W = cm(atual?.largura ?? 145), H = cm(atual?.altura ?? 215)
    // Aberto, o caderno ocupa mais à esquerda.
    const centro = new THREE.Vector3(v.aberto ? -0.45 * W : 0, H / 2, 0)
    const largura = W * (v.aberto ? 2.6 : 1.35)
    const tan = Math.tan(THREE.MathUtils.degToRad(camera.fov / 2))
    const distancia = Math.max((H * 1.2) / (2 * tan), largura / (2 * tan * camera.aspect)) + 4
    return { centro, pos: new THREE.Vector3(...v.pos).normalize().multiplyScalar(distancia).add(centro) }
  }

  function enquadrar(imediato = false) {
    alvoCamera = destinoDaVista()
    const d = alvoCamera.pos.distanceTo(alvoCamera.centro)
    controles.minDistance = d * 0.45
    controles.maxDistance = d * 1.6
    if (imediato || semMovimento.matches) {
      camera.position.copy(alvoCamera.pos)
      controles.target.copy(alvoCamera.centro)
      dobradica.rotation.y = VISTAS[vista].aberto ? ANGULO_ABERTO : 0
      alvoCamera = null
    }
    pedirQuadro()
  }

  // Só redesenha quando algo muda.
  let pendente = 0
  let anterior = 0
  let desenhou = false
  function quadro(agora: number) {
    pendente = 0
    if (!atual) return
    const dt = Math.min((agora - anterior) / 1000, 0.05)
    anterior = agora
    const k = 1 - Math.exp(-dt * 6)
    let mexendo = false

    const aberto = VISTAS[vista].aberto
    const alvo = aberto ? ANGULO_ABERTO : 0
    const falta = alvo - dobradica.rotation.y
    if (Math.abs(falta) > 0.002) {
      dobradica.rotation.y += falta * k
      mexendo = true
    } else dobradica.rotation.y = alvo
    // O elástico só abraça a capa quando ela está praticamente fechada.
    elasticoFrente.visible = !aberto && dobradica.rotation.y > -0.03
    elasticoAtras.visible = !elasticoFrente.visible
    // Fechado, o tassel pende do lado de fora da argola; aberto, desliza pelo arame até a contracapa.
    const ang = Math.PI * (1 + (0.5 * dobradica.rotation.y) / ANGULO_ABERTO)
    tassel.position.set(argola.xc + argola.R * Math.cos(ang), 0, argola.R * Math.sin(ang))
    tassel.rotation.y = -ang

    if (alvoCamera) {
      // Coordenadas esféricas para a câmera contornar o caderno, sem atravessá-lo.
      const de = new THREE.Spherical().setFromVector3(camera.position.clone().sub(controles.target))
      const para = new THREE.Spherical().setFromVector3(alvoCamera.pos.clone().sub(alvoCamera.centro))
      const giro = Math.atan2(Math.sin(para.theta - de.theta), Math.cos(para.theta - de.theta))
      de.theta += giro * k
      de.phi += (para.phi - de.phi) * k
      de.radius += (para.radius - de.radius) * k
      controles.target.lerp(alvoCamera.centro, k)
      camera.position.setFromSpherical(de).add(controles.target)
      if (camera.position.distanceTo(alvoCamera.pos) < 0.05) alvoCamera = null
      mexendo = true
    }
    if (controles.update()) mexendo = true
    renderer.render(cena, camera)
    if (!desenhou) {
      desenhou = true
      aoDesenhar()
    }
    if (mexendo) pedirQuadro()
  }
  function pedirQuadro() {
    if (!pendente) pendente = requestAnimationFrame(quadro)
  }

  controles.addEventListener('start', () => (alvoCamera = null))
  controles.addEventListener('change', pedirQuadro)

  const observador = new ResizeObserver(() => {
    const { clientWidth: w, clientHeight: h } = container
    if (!w || !h) return
    renderer.setSize(w, h)
    camera.aspect = w / h
    camera.updateProjectionMatrix()
    enquadrar(true)
  })
  observador.observe(container)

  return {
    atualizar,
    irPara(nova) {
      vista = nova
      enquadrar()
    },
    destruir() {
      observador.disconnect()
      cancelAnimationFrame(pendente)
      atual = null
      esvaziar(livro)
      descartaveis.forEach((d) => d.dispose())
      renderer.dispose()
      renderer.forceContextLoss()
      renderer.domElement.remove()
    },
  }
}

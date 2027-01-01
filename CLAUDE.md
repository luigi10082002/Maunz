# Maunz

## Toda alteração entra na documentação

Uma alteração no protótipo, nas regras ou no escopo só está pronta quando a documentação acompanha. Na mesma entrega:

1. Atualize `06-documentacao/fonte/conteudo.js` nos pontos afetados: requisitos, regras, casos de uso, personalizador, telas, critérios de aceite, questões em aberto e apêndices.
2. Se a mudança afetar dados, atualize também `schema.js` e `testa-banco.mjs`.
3. Se a tela mudou, refaça as capturas com `telas.js`.
4. Registre a versão em `historico.js`: aumente o segundo número e descreva o que mudou.
5. Rode `bash 06-documentacao/fonte/gerar.sh` e confira as páginas geradas em `saida/paginas/`.
6. Atualize os `.md` relacionados, como `05-produto/prototipo/README.md`.
7. Na resposta, mande o link do arquivo alterado e o do DOCX.

Nunca edite o DOCX nem o `esquema.sql` direto: eles são gerados.

Marque como **Definido** só o que o usuário ou a papelaria decidiu. Recomendação técnica é **Proposto**. Os códigos (RF, RN, UC, CA) são permanentes: item novo recebe o próximo número livre.

## Protótipo só como site

O protótipo fica só no formato de site, servido localmente (`python3 -m http.server 8765` em `05-produto/prototipo`, endereço http://localhost:8765/caderno-3d.html). Não publique em outro lugar nem transforme em app sem o usuário pedir.

## Código do sistema

O sistema final fica em `07-sistema/` (servidor .NET 10, web React, docker-compose). Ambiente: `docker compose up -d` na pasta; testes: `dotnet test` em `07-sistema` (usa Testcontainers; veja o README da pasta). Mudanças ali também entram na documentação.

## Sprints e Git

Definido pelo usuário em 20/12/2026: uma sprint por módulo do ERP (ordem no capítulo 15 do documento), com Scrum e quadro Kanban no GitHub.

- **Sprint:** um *milestone* no GitHub (`S3 · Cadastros`, `S4 · Pedidos`...). Cada tarefa é uma *issue* com as etiquetas `modulo:*` e `tipo:*` (modelos em `.github/ISSUE_TEMPLATE/`).
- **Quadro:** projeto "Maunz · Sprints" (https://github.com/users/luigi10082002/projects/1), campo Status com Backlog, A fazer, Em andamento, Em revisão e Pronto.
- **Início da sprint:** o arquiteto detalha as issues; o usuário aprova.
- **Cada pacote de alterações** (uma issue ou um grupo pequeno): branch `sprint/sN-modulo`, commits que citam a issue (`#n`) e um *pull request* para `main` com `Closes #n`, usando `.github/pull_request_template.md`. Só entra em `main` com o GitHub Actions verde e o QA de acordo; cumpridas essas duas condições, a sessão principal faz o merge sem pedir de novo (autorizado pelo usuário em 20/12/2026).
- **Registro:** cada pacote entra no `CHANGELOG.md` e numa nova versão do documento.
- **Fim da sprint:** quando o último pacote entra em `main` (GitHub Actions verde e QA de acordo), a sessão principal cria a etiqueta `marco-AAAA-MM-DD` e fecha o milestone sem pedir de novo (autorizado pelo usuário em 31/12/2026). A revisão com o usuário vem depois, sem bloquear a próxima sprint.
- **Limpeza do Docker (definido pelo usuário em 01/01/2027):** ao fim de cada sprint e de cada defeito (BUG) corrigido, depois do merge, a sessão principal limpa o que os testes deixaram, sem pedir de novo:
  - contêineres de teste parados (rótulo `org.testcontainers`): `docker ps -aq -f label=org.testcontainers -f status=exited | xargs -r docker rm -v`;
  - volumes anônimos soltos (nome de 64 caracteres hexadecimais): `docker volume ls -qf dangling=true | grep -E '^[0-9a-f]{64}$' | xargs -r docker volume rm`;
  - volumes de ambientes montados a partir de cópias (prefixo `qa_` ou `dev_`) e as cópias de `07-sistema` no scratchpad;
  - nunca apagar volumes com nome do ambiente de dev (`07-sistema_*`) nem de outros projetos, nem imagens;
  - registrar no relatório quanto espaço foi liberado (`docker system df` antes e depois).

## Equipe de subagentes

Para demandas do Maunz com várias etapas, a sessão principal coordena três subagentes (definidos em `~/.claude-pessoal/agents/`):

| Subagente | Papel |
|---|---|
| `maunz-arquiteto` | Antes: impacto em RF, RN, UC, CA, dados e telas, e plano técnico. Depois: `conteudo.js`, `schema.js`, `historico.js`, `gerar.sh` e `.md` relacionados. |
| `maunz-dev-fullstack` | Código do protótipo (`05-produto/prototipo/src`) e, depois, do sistema final. Roda o build. |
| `maunz-qa` | Testes a partir dos critérios de aceite, Playwright no celular (360 px) e no computador (1280 px), `testa-banco.mjs`, capturas com `telas.js` e conferência das páginas do DOCX. |

Fluxo: arquiteto (plano) → QA (testes que falham) → dev (implementação) → QA (validação e capturas) → arquiteto (documentação e DOCX) → sessão principal (resposta com os links).

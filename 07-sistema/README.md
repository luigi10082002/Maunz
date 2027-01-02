# Maunz: sistema (07-sistema)

Base técnica do sistema final: servidor ASP.NET Core, banco PostgreSQL, login Keycloak e tela React. O protótipo do 3D continua em `05-produto/prototipo/`.

## Pré-requisitos

.NET SDK 10, Node 24 (npm) e Docker.

## Subir tudo

```bash
cp .env.exemplo .env            # valores só para desenvolvimento
docker compose up -d            # PostgreSQL 17, Keycloak 26.8 (importa o realm maunz), RabbitMQ 4, Mailpit e MinIO
cd servidor/Maunz.Api
dotnet run --launch-profile http   # http://localhost:5080, aplica a migração ao iniciar (só em Development)
```

Em outro terminal:

```bash
cd web
npm ci
npm run dev                     # http://localhost:5173
```

O Keycloak leva cerca de 30 segundos para ficar pronto. Endereços úteis: API `http://localhost:5080/saude`, OpenAPI `http://localhost:5080/openapi/v1.json`, Keycloak `http://localhost:8080` (admin / `admin_dev`), RabbitMQ `http://localhost:15672` (maunz / `maunz_dev`), Mailpit (caixa dos e-mails de desenvolvimento) `http://localhost:8025`.

Para derrubar: `docker compose down` (acrescente `-v` para apagar os dados).

## Usuários de desenvolvimento (SÓ PARA DESENVOLVIMENTO)

Criados pelo realm `keycloak/maunz-realm.json`. As senhas são óbvias de propósito e nunca devem ir para produção.

| Usuário | Senha | Papel |
|---|---|---|
| `cliente.dev` | `dev123` | cliente |
| `papeleiro.dev` | `dev123` | papeleiro |
| `estoque.dev` | `dev123` | estoque |

Quem já tem o Keycloak rodando: o realm só é importado quando não existe, então o `estoque.dev` não aparece sozinho. Crie-o em `http://localhost:8080` (admin / `admin_dev`, realm maunz, Users, com o papel de realm `estoque` e senha `dev123` não temporária) ou apague o banco do Keycloak para ele reimportar o realm (ver "Exclusão dos dados").

O client `maunz-web` (público, PKCE) é o do site. O client `maunz-dev-teste` existe só para obter token por senha pela linha de comando:

```bash
curl -s -d grant_type=password -d client_id=maunz-dev-teste -d username=papeleiro.dev -d password=dev123 \
  -d "scope=openid profile email" http://localhost:8080/realms/maunz/protocol/openid-connect/token
```

## Cadastro do cliente

Na tela de login do Keycloak, "Registre-se" cria a conta sem senha: a pessoa confirma o e-mail pelo link e só então define a senha (assim ninguém cria senha para o e-mail de outra pessoa e herda o cadastro dela). O Keycloak manda a confirmação de e-mail (em desenvolvimento, para o Mailpit) quando a tela de verificação abre, e não no envio do formulário. O usuário novo entra no grupo `clientes`, que dá o papel `cliente`.

No primeiro acesso, a API liga a conta ao cadastro de cliente (`ContaDoCliente`), só para quem tem o papel `cliente` e nenhum papel da equipe:

- com o e-mail confirmado: liga ao cadastro ativo de mesmo e-mail que a papelaria já tinha, ou cria um;
- sem confirmação: nada é ligado nem criado, e o cliente não faz pedidos (RN52).

O cliente vê e mexe só nos próprios pedidos (o resto é 404). Devolução, aceite, resposta de solicitação, configurações e cadastros são da papelaria.

Quem já tem o Keycloak rodando (o realm não é reimportado): em `http://localhost:8080`, realm maunz, ligue "User registration" e "Verify email" (Realm settings, Login), configure o SMTP `mailpit`, porta 1025 (Email), ligue o idioma pt-BR como padrão (Realm settings, Localization), copie para lá os textos de `localizationTexts` do arquivo do realm e crie o grupo `clientes` com o papel `cliente`, marcado como grupo padrão.

## Exclusão dos dados (conta de serviço do Keycloak)

A anonimização (`POST /api/v1/clientes/{id}/anonimizacao`) remove a conta do cliente pela Admin API, com o client `maunz-api` (client credentials, papel `manage-users` de `realm-management`). Em desenvolvimento, o realm e o segredo (`maunz_api_dev`) já vêm prontos. O Keycloak guarda os dados no banco `keycloak` do PostgreSQL e só importa o realm quando ele não existe. Para reimportar (os usuários cadastrados à mão se perdem): `docker compose rm -sf keycloak`, `docker compose exec postgres dropdb -U maunz keycloak` e `docker compose up -d keycloak`.

Em produção, crie o client no realm, com o escopo de cliente `kc-admin-api` e o papel `manage-users`, e configure `Keycloak__Administracao__ClientId` e `Keycloak__Administracao__ClientSecret` (segredo próprio, nunca o de desenvolvimento). Sem isso, a anonimização funciona, mas a conta volta como `pendente`.

## E-mails

Cada mudança de pedido grava o aviso em `notificacao`, na mesma transação. Um serviço em segundo plano da própria API (`EnvioDeAvisos`, a cada 20 s, `Avisos__IntervaloSegundos`) envia os pendentes por SMTP; uma rodada que falhe é registrada no log, e a seguinte tenta de novo. Se falhar, tenta de novo com espera crescente (1, 2, 4... minutos, até 6 horas); `tentativas` e `ultimo_erro` ficam na linha. Cliente sem conta não recebe.

Configuração (seção `Email`): `Email__Servidor`, `Email__Porta`, `Email__Seguranca` (`Auto`, `None`, `StartTls`, `SslOnConnect`), `Email__Usuario`, `Email__Senha`, `Email__Remetente` e `Email__EnderecoDoSite`. Sem `Servidor`, os avisos ficam na fila. `Avisos__Agendar=false` desliga o envio nesse processo.

## Arquivos (MinIO)

As fotos ficam num armazenamento compatível com S3, fora do banco. Em desenvolvimento é o MinIO do compose: API em `http://localhost:9000`, console em `http://localhost:9001` (maunz / `maunz_dev`), bucket privado `maunz` criado na subida. Quem já tem o compose no ar roda `docker compose up -d minio`.

- `POST /api/v1/arquivos` (multipart: `arquivo` e, opcional, `tipo` = `foto` ou `referencia`): JPEG ou PNG de até 20 MB e 64 milhões de pixels. HEIC não é aceito (o libvips distribuído não o decodifica).
- Guarda duas versões na resolução original, com a orientação aplicada e sem EXIF/GPS: a de tela (sRGB) e a de impressão (perfil ICC preservado, RF32). O original é descartado.
- `GET /api/v1/arquivos/{id}/impressao`: link da versão de impressão, só para o papeleiro.
- `GET /api/v1/arquivos/{id}/link`: link assinado que vence em 5 minutos. O cliente alcança o que enviou e o que está nos próprios pedidos; o resto é 404.
- `GET /api/v1/papelaria/fotos`: pública; só `diasRetencaoFoto`, para o aviso de prazo antes do envio.
- O site baixa a foto gravada com `fetch` no link assinado: o armazenamento precisa liberar CORS (GET) para a origem do site. O MinIO já libera por padrão.

Configuração (seção `Armazenamento`): `Armazenamento__Endereco` (o mesmo que o navegador usa para baixar), `Armazenamento__Bucket`, `Armazenamento__Usuario`, `Armazenamento__Senha`, `Armazenamento__Regiao` e `Armazenamento__ValidadeDoLinkSegundos`. O bucket precisa existir e ser privado.

Exclusão no prazo (RN64, RN73): uma rotina diária apaga as duas versões quando todos os pedidos que usam a foto venceram. Ela **começa em simulação** (só registra no log): confira o registro e ligue a exclusão com `Fotos__SimularExclusao=false`. O prazo é o da configuração da papelaria (vazio não apaga). O bucket deve ficar sem versionamento, ou a exclusão só marca o objeto.

## Cópias de segurança e restauração

O serviço `copias` (pasta `copias/`) faz uma cópia ao subir e depois uma por dia: o banco, o banco do Keycloak (usuários e senhas) e as fotos, cifrados com `gpg` (AES-256) pela senha `COPIAS_SENHA`, em uma pasta por cópia (`AAAAMMDDTHHMMSSZ`, hora UTC). Cópias com mais de 29 dias são apagadas (`COPIAS_DIAS`), para nenhuma passar de 30 (RNF08, RNF09). Cada cópia leva todas as fotos: reserve até 30 vezes o tamanho do armazenamento.

```bash
docker compose --profile copias up -d --build copias          # liga a cópia diária
docker compose --profile copias run --rm copias copiar.sh     # uma cópia agora
docker compose ps copias                                      # "unhealthy": sem cópia boa há 26 horas
docker compose logs copias
```

`COPIAS_DESTINO` escolhe onde ficam (volume ou caminho). Em produção, o destino deve estar em outra máquina ou disco, e a senha guardada fora do servidor: sem ela não há restauração. A configuração (`.env`) não entra na cópia. `docker compose down -v` apaga também o volume padrão das cópias.

### Restaurar (e testar a cada trimestre)

1. Pare a API, o Keycloak e o serviço `copias` (`docker compose stop keycloak copias`).
2. Tenha os bancos (`maunz` e `keycloak`) e o bucket **vazios**; a restauração recusa o resto. Num servidor novo: `docker compose up -d postgres minio` (o banco `keycloak` é criado no passo 3; não suba o Keycloak antes). Para ensaiar sem tocar nos dados, crie outro banco (`docker compose exec postgres createdb -U maunz maunz_ensaio`, e o mesmo para `keycloak_ensaio`) e acrescente `-e PGDATABASE=maunz_ensaio -e KEYCLOAK_BANCO=keycloak_ensaio -e S3_BUCKET=maunz-ensaio` no passo 3.
3. `docker compose --profile copias run --rm copias restaurar.sh ultima` (ou o nome da pasta).
4. Apague de novo as fotos vencidas, que a cópia trouxe de volta (RNF09), antes de reabrir. Em `servidor/Maunz.Api`, com a mesma configuração da API (no ensaio, apontando para o banco e o bucket do ensaio):
   ```bash
   Fotos__SimularExclusao=false dotnet run --launch-profile http -- apagar-fotos-vencidas
   ```
   O comando roda a rotina uma vez e sai. Em produção:
   ```bash
   Fotos__SimularExclusao=false dotnet Maunz.Api.dll apagar-fotos-vencidas
   ```
   Sem a variável vale o `appsettings` (`SimularExclusao: true`) e o comando **só registra**, sem apagar nada. Enquanto durar a fase de simulação (questão 42), rode ao menos sem a variável e confira no registro as fotos que sairiam antes de reabrir.
5. Se a restauração listar clientes anonimizados depois da cópia, anonimize-os de novo (`POST /api/v1/clientes/{id}/anonimizacao`). A lista vem de `anonimizados.txt` no destino e vai até a última cópia feita: confira também os pedidos de exclusão atendidos depois dela.
6. Suba o Keycloak (`docker compose up -d keycloak`) e a API. Avisos por e-mail que estavam pendentes na data da cópia serão enviados de novo.

## Testes

```bash
dotnet test        # na pasta 07-sistema; sobe PostgreSQL, Mailpit e MinIO reais pelo Testcontainers
```

Os testes não usam o Keycloak: geram tokens assinados com uma chave só dos testes. Se o Testcontainers falhar ao baixar a imagem do Ryuk com `unauthorized` (credenciais antigas no `~/.docker/config.json`), rode com `TESTCONTAINERS_RYUK_DISABLED=true`. Nesse caso, o PostgreSQL dos testes pode continuar ligado ao fim; remova com `docker ps -q -f label=org.testcontainers | xargs -r docker rm -fv` (com nenhuma suíte rodando).

As classes rodam em paralelo, 4 de cada vez (`xunit.runner.json`). Na rodada local, deixe o desempenho de fora com `--filter "Categoria!=Desempenho"` e meça-o sozinho com `--filter "Categoria=Desempenho"`, como faz o CI.

## Testes de ponta a ponta do front

Testes de componente (Vitest e Testing Library, sem navegador nem API): `cd web && npm test`.

Com Keycloak, API (`dotnet run --launch-profile http`) e o site na porta 5173 no ar (`npm run dev`, ou `npm run build && npm run preview -- --port 5173 --strictPort`, que envia a CSP e liga o teste `csp_sem_violacao`; o CI roda assim): `cd web && npx playwright test` (script `npm run e2e`; usa o Chrome instalado, celular 360 px e computador 1280 px). Cria registros com o prefixo `E2E ` e apaga ao fim; os de modelos, insumos e fichas (`E2E Cat `) são apagados direto no banco, por `docker compose exec postgres psql`.

## Tipos do front

Com a API rodando: `cd web && npm run gerar-tipos` (gera `src/api/esquema.d.ts` a partir do OpenAPI; o arquivo vai para o repositório). Rotas `/teste/` são retiradas, e o CI falha se o arquivo versionado não for o gerado.

## Migrações

```bash
dotnet tool install -g dotnet-ef --version 10.*
cd servidor/Maunz.Api
dotnet ef migrations add NomeDaMigracao -o Infra/Banco/Migracoes
```

Os enums do PostgreSQL, o índice por `lower(email)` e o gatilho da auditoria estão em SQL na migração `Inicial`: o EF não os gera sozinho.

## Configuração

`appsettings.json` + variáveis de ambiente (`ConnectionStrings__Maunz`, `Autenticacao__Authority`, `Cors__Origens__0`, `Banco__MigrarAoIniciar`, `Email__*`, `Armazenamento__*`, `Avisos__Agendar`). Nada da papelaria fica no código: nome, telefone e regras vêm da tabela `papelaria`.

### Produção

Fora de `Development` a API não sobe sem:

- `Autenticacao__ExigirHttps` verdadeiro (é o padrão), com `Autenticacao__Authority` em HTTPS;
- `Autenticacao__Audiencia` (por exemplo, `maunz-api`). No Keycloak, o token do site precisa trazer essa audiência: no client `maunz-web`, em Client scopes, `maunz-web-dedicated`, adicione um mapeador do tipo "Audience" com o mesmo valor, marcado em "Add to access token". O realm de desenvolvimento não tem esse mapeador.

O proxy na frente da API faz o HTTPS e redireciona o HTTP. A API envia HSTS de 1 ano (sem `includeSubDomains`).

O servidor que entrega o site (os arquivos de `web/dist`) envia este cabeçalho em todas as respostas, trocando os três endereços pelos de `VITE_API_URL`, `VITE_KEYCLOAK_URL` e `VITE_ARQUIVOS_URL` (só o esquema, o nome e a porta):

```
Content-Security-Policy: default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob: https://api.exemplo https://arquivos.exemplo; font-src 'self'; connect-src 'self' https://api.exemplo https://login.exemplo https://arquivos.exemplo; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'
```

A origem da regra é `web/csp.ts`, que o `vite preview` usa. `'unsafe-inline'` vale só para estilo: o AG Grid cria elementos `<style>`, e um nonce pediria um HTML diferente a cada resposta. Não há `unsafe-eval` nem origem de terceiros.

Limites por pessoa (seção `Limites`; `Permitidos` e `JanelaSegundos`): `Arquivos` 60 a cada 600 s, `Pedidos` 30 a cada 600 s, `Dados` 5 por hora e `Copias` 20 por hora. Exemplo: `Limites__Arquivos__Permitidos=100`. A contagem fica na memória de cada instância.

## Estrutura

```
07-sistema/
  Maunz.sln
  docker-compose.yml, .env.exemplo
  copias/                          cópia diária cifrada do banco e das fotos, e restauração
  keycloak/maunz-realm.json        realm importado no Keycloak (papéis, clients, usuários de dev)
  servidor/
    Maunz.Api/
      Modulos/Usuarios/            módulo 1: Dominio, Aplicacao, Entrega (rota /api/v1/eu)
      Modulos/Cadastros|Pedidos/     módulos 2 e 3 (README em cada um)
      Modulos/Avisos/                envio dos e-mails da fila
      Modulos/Arquivos/              envio de fotos, cópia sem metadados e link temporário
      Modulos/Receber/               vazio, com README do que vem
      Infra/                       banco (DbContext, migrações), autenticação JWT e políticas por papel
    Maunz.Api.Testes/              xUnit + Testcontainers + WebApplicationFactory
  web/                             React + TypeScript + Vite, login com oidc-client-ts
```

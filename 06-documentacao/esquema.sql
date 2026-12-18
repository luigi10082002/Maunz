-- Maunz: esquema do banco de dados (PostgreSQL)

CREATE TYPE papel_usuario AS ENUM ('cliente', 'papeleiro');
CREATE TYPE permissao_parte AS ENUM ('fixa', 'lista', 'livre');
CREATE TYPE face_peca AS ENUM ('frente', 'verso');
CREATE TYPE tipo_area AS ENUM ('texto', 'imagem');
CREATE TYPE tipo_arquivo AS ENUM ('foto', 'referencia', 'estampa', 'impressao');
CREATE TYPE status_pedido AS ENUM ('rascunho', 'enviado', 'aguardando_sinal', 'sinal_pago', 'em_producao', 'pronto', 'entregue', 'cancelado');
CREATE TYPE tipo_solicitacao AS ENUM ('alteracao', 'cancelamento');
CREATE TYPE status_solicitacao AS ENUM ('pendente', 'aguardando_cliente', 'aceita', 'negada', 'recusada_cliente', 'retirada');
CREATE TYPE tipo_pagamento AS ENUM ('sinal', 'restante', 'devolucao');

-- Contas e configuração

CREATE TABLE usuario (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  nome varchar(120) NOT NULL,
  email varchar(254) NOT NULL,
  telefone varchar(20),
  senha_hash text NOT NULL,
  papel papel_usuario NOT NULL DEFAULT 'cliente',
  ativo boolean NOT NULL DEFAULT true,
  criado_em timestamptz NOT NULL DEFAULT now()
);
CREATE UNIQUE INDEX usuario_email_unico ON usuario (lower(email));

CREATE TABLE sessao (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  usuario_id uuid NOT NULL REFERENCES usuario(id) ON DELETE CASCADE,
  token_hash char(64) NOT NULL UNIQUE,
  expira_em timestamptz NOT NULL,
  criado_em timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX sessao_usuario ON sessao (usuario_id);

CREATE TABLE token_recuperacao (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  usuario_id uuid NOT NULL REFERENCES usuario(id) ON DELETE CASCADE,
  token_hash char(64) NOT NULL UNIQUE,
  expira_em timestamptz NOT NULL,
  usado_em timestamptz,
  criado_em timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE papelaria (
  id smallint PRIMARY KEY DEFAULT 1 CHECK (id = 1),
  nome varchar(120) NOT NULL,
  telefone varchar(20),
  percentual_sinal numeric(5,2) NOT NULL DEFAULT 50 CHECK (percentual_sinal BETWEEN 0 AND 100),
  dias_retencao_foto smallint CHECK (dias_retencao_foto > 0),
  texto_confirmacao text NOT NULL
);

-- Catálogo

CREATE TABLE papel (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  nome varchar(80) NOT NULL UNIQUE,
  gramatura smallint NOT NULL CHECK (gramatura > 0),
  espessura_folha_mm numeric(5,3) NOT NULL CHECK (espessura_folha_mm > 0)
);

CREATE TABLE modelo (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  papel_id uuid NOT NULL REFERENCES papel(id),
  nome varchar(120) NOT NULL,
  descricao text,
  tipo_peca varchar(30) NOT NULL DEFAULT 'caderno',
  encadernacao varchar(30) NOT NULL DEFAULT 'wire-o',
  largura_capa_mm numeric(6,2) NOT NULL CHECK (largura_capa_mm > 0),
  altura_capa_mm numeric(6,2) NOT NULL CHECK (altura_capa_mm > 0),
  largura_miolo_mm numeric(6,2) NOT NULL CHECK (largura_miolo_mm > 0),
  altura_miolo_mm numeric(6,2) NOT NULL CHECK (altura_miolo_mm > 0),
  folhas smallint NOT NULL CHECK (folhas > 0),
  espessura_capa_mm numeric(5,2) NOT NULL CHECK (espessura_capa_mm > 0),
  maximo_furos smallint NOT NULL CHECK (maximo_furos > 0),
  lado_furo_mm numeric(4,2) NOT NULL CHECK (lado_furo_mm > 0),
  espaco_furos_mm numeric(5,2) NOT NULL CHECK (espaco_furos_mm > 0),
  margem_vertical_mm numeric(5,2) NOT NULL CHECK (margem_vertical_mm >= 0),
  margem_furo_mm numeric(4,2) NOT NULL CHECK (margem_furo_mm > 0),
  comprimento_wireo_mm numeric(6,2) NOT NULL CHECK (comprimento_wireo_mm > 0),
  sobra_dobra_mm numeric(5,2) CHECK (sobra_dobra_mm >= 0),
  preco_base_centavos integer NOT NULL CHECK (preco_base_centavos >= 0),
  prazo_dias_uteis smallint CHECK (prazo_dias_uteis > 0),
  publicado boolean NOT NULL DEFAULT false,
  criado_em timestamptz NOT NULL DEFAULT now()
);

CREATE TABLE parte (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  modelo_id uuid NOT NULL REFERENCES modelo(id) ON DELETE CASCADE,
  codigo varchar(30) NOT NULL,
  nome varchar(60) NOT NULL,
  permissao permissao_parte NOT NULL DEFAULT 'fixa',
  obrigatoria boolean NOT NULL DEFAULT false,
  ordem smallint NOT NULL DEFAULT 0,
  UNIQUE (modelo_id, codigo)
);

CREATE TABLE opcao (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  parte_id uuid NOT NULL REFERENCES parte(id) ON DELETE CASCADE,
  nome varchar(80) NOT NULL,
  valor jsonb NOT NULL,
  acrescimo_centavos integer NOT NULL DEFAULT 0,
  padrao boolean NOT NULL DEFAULT false,
  ativo boolean NOT NULL DEFAULT true,
  ordem smallint NOT NULL DEFAULT 0
);
CREATE UNIQUE INDEX opcao_padrao_unica ON opcao (parte_id) WHERE padrao;
CREATE INDEX opcao_parte ON opcao (parte_id);

CREATE TABLE incompatibilidade (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  opcao_a_id uuid NOT NULL REFERENCES opcao(id) ON DELETE CASCADE,
  opcao_b_id uuid NOT NULL REFERENCES opcao(id) ON DELETE CASCADE,
  mensagem varchar(200) NOT NULL,
  CHECK (opcao_a_id < opcao_b_id),
  UNIQUE (opcao_a_id, opcao_b_id)
);

CREATE TABLE dependencia (
  opcao_id uuid NOT NULL REFERENCES opcao(id) ON DELETE CASCADE,
  requer_opcao_id uuid NOT NULL REFERENCES opcao(id) ON DELETE CASCADE,
  PRIMARY KEY (opcao_id, requer_opcao_id),
  CHECK (opcao_id <> requer_opcao_id)
);

CREATE TABLE area_personalizavel (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  parte_id uuid NOT NULL UNIQUE REFERENCES parte(id) ON DELETE CASCADE,
  face face_peca NOT NULL DEFAULT 'frente',
  tipo tipo_area NOT NULL,
  x_mm numeric(6,2) NOT NULL,
  y_mm numeric(6,2) NOT NULL,
  largura_mm numeric(6,2) NOT NULL CHECK (largura_mm > 0),
  altura_mm numeric(6,2) NOT NULL CHECK (altura_mm > 0),
  posicao_livre boolean NOT NULL DEFAULT false,
  cor_livre boolean NOT NULL DEFAULT false,
  quantidade_maxima smallint NOT NULL DEFAULT 10 CHECK (quantidade_maxima > 0),
  limite_caracteres smallint CHECK (limite_caracteres > 0),
  tamanho_min_mm numeric(5,2),
  tamanho_max_mm numeric(5,2),
  CHECK (tamanho_max_mm >= tamanho_min_mm)
);

CREATE TABLE fonte (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  nome varchar(60) NOT NULL UNIQUE,
  arquivo text NOT NULL,
  licenca varchar(80) NOT NULL
);

CREATE TABLE area_fonte (
  area_id uuid NOT NULL REFERENCES area_personalizavel(id) ON DELETE CASCADE,
  fonte_id uuid NOT NULL REFERENCES fonte(id),
  PRIMARY KEY (area_id, fonte_id)
);

-- Arquivos

CREATE TABLE arquivo (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  usuario_id uuid NOT NULL REFERENCES usuario(id),
  tipo tipo_arquivo NOT NULL,
  chave text NOT NULL UNIQUE,
  mime varchar(60) NOT NULL,
  tamanho_bytes bigint NOT NULL CHECK (tamanho_bytes > 0),
  largura_px integer,
  altura_px integer,
  excluido_em timestamptz,
  criado_em timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX arquivo_usuario ON arquivo (usuario_id);

-- Pedidos

CREATE TABLE pedido (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  numero integer GENERATED ALWAYS AS IDENTITY UNIQUE,
  cliente_id uuid NOT NULL REFERENCES usuario(id),
  versao_vigente_id uuid,
  status status_pedido NOT NULL DEFAULT 'rascunho',
  entrega_prevista date,
  insumos_comprados_em timestamptz,
  fechado_em timestamptz,
  entregue_em timestamptz,
  criado_em timestamptz NOT NULL DEFAULT now(),
  atualizado_em timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX pedido_cliente ON pedido (cliente_id, criado_em DESC);
CREATE INDEX pedido_status ON pedido (status, atualizado_em);

CREATE TABLE pedido_versao (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  pedido_id uuid NOT NULL REFERENCES pedido(id) ON DELETE CASCADE,
  numero smallint NOT NULL CHECK (numero > 0),
  criado_por uuid NOT NULL REFERENCES usuario(id),
  ajuste_centavos integer NOT NULL DEFAULT 0,
  total_centavos integer NOT NULL CHECK (total_centavos >= 0),
  aceito_cliente_em timestamptz,
  aceito_papeleiro_em timestamptz,
  criado_em timestamptz NOT NULL DEFAULT now(),
  UNIQUE (pedido_id, numero),
  UNIQUE (id, pedido_id)
);

-- Garante que a versão vigente pertence ao próprio pedido.
ALTER TABLE pedido ADD CONSTRAINT pedido_versao_vigente_fk
  FOREIGN KEY (versao_vigente_id, id) REFERENCES pedido_versao (id, pedido_id);

CREATE TABLE item_versao (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  versao_id uuid NOT NULL REFERENCES pedido_versao(id) ON DELETE CASCADE,
  modelo_id uuid NOT NULL REFERENCES modelo(id),
  sequencia smallint NOT NULL,
  quantidade smallint NOT NULL DEFAULT 1 CHECK (quantidade > 0),
  modelo_copia jsonb NOT NULL,
  personalizacao jsonb NOT NULL DEFAULT '{}',
  grossura_mm numeric(6,2) NOT NULL CHECK (grossura_mm > 0),
  corte_elastico_mm numeric(6,1) CHECK (corte_elastico_mm > 0),
  preco_unitario_centavos integer NOT NULL CHECK (preco_unitario_centavos >= 0),
  UNIQUE (versao_id, sequencia)
);

CREATE TABLE item_opcao (
  item_id uuid NOT NULL REFERENCES item_versao(id) ON DELETE CASCADE,
  parte_codigo varchar(30) NOT NULL,
  opcao_id uuid NOT NULL REFERENCES opcao(id),
  nome_opcao varchar(80) NOT NULL,
  acrescimo_centavos integer NOT NULL DEFAULT 0,
  PRIMARY KEY (item_id, parte_codigo)
);

CREATE TABLE item_arquivo (
  item_id uuid NOT NULL REFERENCES item_versao(id) ON DELETE CASCADE,
  arquivo_id uuid NOT NULL REFERENCES arquivo(id),
  PRIMARY KEY (item_id, arquivo_id)
);

CREATE TABLE solicitacao (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  pedido_id uuid NOT NULL REFERENCES pedido(id) ON DELETE CASCADE,
  versao_base_id uuid NOT NULL REFERENCES pedido_versao(id),
  versao_proposta_id uuid REFERENCES pedido_versao(id),
  tipo tipo_solicitacao NOT NULL,
  status status_solicitacao NOT NULL DEFAULT 'pendente',
  descricao text,
  nova_entrega date,
  resposta text,
  respondido_por uuid REFERENCES usuario(id),
  respondido_em timestamptz,
  criado_em timestamptz NOT NULL DEFAULT now(),
  CHECK (status <> 'negada' OR resposta IS NOT NULL)
);
CREATE UNIQUE INDEX solicitacao_aberta_unica ON solicitacao (pedido_id) WHERE status IN ('pendente', 'aguardando_cliente');

CREATE TABLE solicitacao_arquivo (
  solicitacao_id uuid NOT NULL REFERENCES solicitacao(id) ON DELETE CASCADE,
  arquivo_id uuid NOT NULL REFERENCES arquivo(id),
  PRIMARY KEY (solicitacao_id, arquivo_id)
);

CREATE TABLE pagamento (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  pedido_id uuid NOT NULL REFERENCES pedido(id),
  tipo tipo_pagamento NOT NULL,
  valor_centavos integer NOT NULL CHECK (valor_centavos > 0),
  forma varchar(30) NOT NULL,
  pago_em date NOT NULL,
  registrado_por uuid NOT NULL REFERENCES usuario(id),
  estornado_em timestamptz,
  criado_em timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX pagamento_pedido ON pagamento (pedido_id);

CREATE TABLE comentario (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  pedido_id uuid NOT NULL REFERENCES pedido(id) ON DELETE CASCADE,
  autor_id uuid NOT NULL REFERENCES usuario(id),
  texto text NOT NULL,
  criado_em timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX comentario_pedido ON comentario (pedido_id, criado_em);

CREATE TABLE historico_status (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  pedido_id uuid NOT NULL REFERENCES pedido(id) ON DELETE CASCADE,
  de status_pedido,
  para status_pedido NOT NULL,
  usuario_id uuid REFERENCES usuario(id),
  observacao text,
  criado_em timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX historico_pedido ON historico_status (pedido_id, criado_em);

CREATE TABLE notificacao (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  usuario_id uuid NOT NULL REFERENCES usuario(id),
  pedido_id uuid REFERENCES pedido(id) ON DELETE CASCADE,
  tipo varchar(40) NOT NULL,
  tentativas smallint NOT NULL DEFAULT 0,
  enviado_em timestamptz,
  criado_em timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX notificacao_fila ON notificacao (criado_em) WHERE enviado_em IS NULL;

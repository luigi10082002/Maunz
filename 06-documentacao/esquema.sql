-- Maunz: esquema do banco de dados (PostgreSQL)

CREATE TYPE papel_acesso AS ENUM ('cliente', 'papeleiro', 'estoque', 'financeiro', 'admin');
CREATE TYPE permissao_parte AS ENUM ('fixa', 'lista', 'livre');
CREATE TYPE face_peca AS ENUM ('frente', 'verso');
CREATE TYPE tipo_area AS ENUM ('texto', 'imagem');
CREATE TYPE tipo_arquivo AS ENUM ('foto', 'referencia', 'estampa', 'impressao');
CREATE TYPE status_pedido AS ENUM ('rascunho', 'enviado', 'aguardando_sinal', 'sinal_pago', 'em_producao', 'pronto', 'entregue', 'cancelado');
CREATE TYPE tipo_solicitacao AS ENUM ('alteracao', 'cancelamento');
CREATE TYPE status_solicitacao AS ENUM ('pendente', 'aguardando_cliente', 'aceita', 'negada', 'recusada_cliente', 'retirada');
CREATE TYPE canal_pedido AS ENUM ('site', 'balcao', 'whatsapp');
CREATE TYPE unidade_medida AS ENUM ('un', 'm', 'g', 'kg', 'folha');
CREATE TYPE origem_consumo AS ENUM ('base', 'opcao');
CREATE TYPE tipo_consumo AS ENUM ('fixo', 'formula');
CREATE TYPE tipo_cobranca AS ENUM ('sinal', 'saldo');
CREATE TYPE causa_devolucao AS ENUM ('desistencia_antes_compra', 'desistencia_depois_compra', 'excedente');
CREATE TYPE forma_recebimento AS ENUM ('pix', 'dinheiro', 'cartao_debito', 'cartao_credito', 'transferencia', 'outra');
CREATE TYPE acao_auditoria AS ENUM ('criou', 'alterou', 'excluiu');
CREATE TYPE status_compra AS ENUM ('rascunho', 'enviada', 'recebida_parcial', 'recebida', 'cancelada');
CREATE TYPE tipo_movimento AS ENUM ('entrada_compra', 'saida_manual', 'perda', 'sobra', 'ajuste', 'estorno', 'saida_producao');

-- Contas e configuração

CREATE TABLE usuario (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  keycloak_sub uuid NOT NULL UNIQUE,
  nome varchar(120) NOT NULL,
  email varchar(254) NOT NULL,
  telefone varchar(20),
  ativo boolean NOT NULL DEFAULT true,
  criado_em timestamptz NOT NULL DEFAULT now(),
  atualizado_em timestamptz NOT NULL DEFAULT now()
);
CREATE UNIQUE INDEX usuario_email_unico ON usuario (lower(email));

CREATE TABLE usuario_papel (
  usuario_id uuid NOT NULL REFERENCES usuario(id) ON DELETE CASCADE,
  papel papel_acesso NOT NULL,
  atualizado_em timestamptz NOT NULL DEFAULT now(),
  PRIMARY KEY (usuario_id, papel)
);

CREATE TABLE papelaria (
  id smallint PRIMARY KEY DEFAULT 1 CHECK (id = 1),
  nome varchar(120) NOT NULL,
  telefone varchar(20),
  percentual_sinal numeric(5,2) NOT NULL DEFAULT 50 CHECK (percentual_sinal BETWEEN 0 AND 100),
  dias_retencao_foto smallint DEFAULT 90 CHECK (dias_retencao_foto > 0),
  anos_retencao_financeiro smallint NOT NULL DEFAULT 5 CHECK (anos_retencao_financeiro > 0),
  dias_lembrete_sinal smallint NOT NULL DEFAULT 3 CHECK (dias_lembrete_sinal > 0),
  versao_termos smallint NOT NULL DEFAULT 1 CHECK (versao_termos > 0),
  texto_confirmacao text NOT NULL,
  texto_termos text NOT NULL DEFAULT '',
  texto_privacidade text NOT NULL DEFAULT '',
  fuso varchar(60) NOT NULL DEFAULT 'America/Sao_Paulo',
  tema jsonb,
  logo_chave varchar(80)
);
INSERT INTO papelaria (id, nome, texto_confirmacao) VALUES (1, 'Minha papelaria', 'Conferi nomes, datas, cores e fotos, e confirmo o pedido.') ON CONFLICT (id) DO NOTHING;

CREATE TABLE auditoria (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  usuario_id uuid REFERENCES usuario(id),
  tabela varchar(60) NOT NULL,
  registro_id uuid NOT NULL,
  acao acao_auditoria NOT NULL,
  alteracoes jsonb,
  criado_em timestamptz NOT NULL DEFAULT now()
);
CREATE FUNCTION somente_insercao() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'A tabela % só aceita inclusão.', TG_TABLE_NAME; END $$;
CREATE TRIGGER auditoria_imutavel BEFORE UPDATE OR DELETE ON auditoria FOR EACH ROW EXECUTE FUNCTION somente_insercao();
CREATE INDEX auditoria_registro ON auditoria (tabela, registro_id, criado_em);

-- Catálogo

CREATE TABLE papel (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  nome varchar(80) NOT NULL UNIQUE CHECK (trim(nome) <> ''),
  gramatura smallint NOT NULL CHECK (gramatura > 0),
  espessura_folha_mm numeric(5,3) NOT NULL CHECK (espessura_folha_mm > 0)
);

CREATE TABLE modelo (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  papel_id uuid NOT NULL REFERENCES papel(id),
  nome varchar(120) NOT NULL CHECK (trim(nome) <> ''),
  descricao text CHECK (trim(descricao) <> ''),
  tipo_peca varchar(30) NOT NULL DEFAULT 'caderno' CHECK (trim(tipo_peca) <> ''),
  encadernacao varchar(30) NOT NULL DEFAULT 'wire-o' CHECK (trim(encadernacao) <> ''),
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
  preco_base numeric(12,2) NOT NULL CHECK (preco_base >= 0),
  prazo_dias_uteis smallint CHECK (prazo_dias_uteis > 0),
  publicado boolean NOT NULL DEFAULT false,
  criado_em timestamptz NOT NULL DEFAULT now(),
  criado_por uuid REFERENCES usuario(id),
  atualizado_em timestamptz NOT NULL DEFAULT now(),
  atualizado_por uuid REFERENCES usuario(id),
  versao integer NOT NULL DEFAULT 1 CHECK (versao > 0),
  excluido_em timestamptz
);

CREATE TABLE parte (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  modelo_id uuid NOT NULL REFERENCES modelo(id) ON DELETE CASCADE,
  codigo varchar(30) NOT NULL CHECK (trim(codigo) <> ''),
  nome varchar(60) NOT NULL CHECK (trim(nome) <> ''),
  permissao permissao_parte NOT NULL DEFAULT 'fixa',
  obrigatoria boolean NOT NULL DEFAULT false,
  ordem smallint NOT NULL DEFAULT 0,
  UNIQUE (modelo_id, codigo)
);

CREATE TABLE opcao (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  parte_id uuid NOT NULL REFERENCES parte(id) ON DELETE CASCADE,
  nome varchar(80) NOT NULL CHECK (trim(nome) <> ''),
  valor jsonb NOT NULL,
  acrescimo numeric(12,2) NOT NULL DEFAULT 0,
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
  mensagem varchar(200) NOT NULL CHECK (trim(mensagem) <> ''),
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
  nome varchar(60) NOT NULL UNIQUE CHECK (trim(nome) <> ''),
  arquivo text NOT NULL CHECK (trim(arquivo) <> ''),
  licenca varchar(80) NOT NULL CHECK (trim(licenca) <> '')
);

CREATE TABLE area_fonte (
  area_id uuid NOT NULL REFERENCES area_personalizavel(id) ON DELETE CASCADE,
  fonte_id uuid NOT NULL REFERENCES fonte(id),
  PRIMARY KEY (area_id, fonte_id)
);

-- Cadastros

CREATE TABLE cliente (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  usuario_id uuid UNIQUE REFERENCES usuario(id),
  nome varchar(120) NOT NULL CHECK (trim(nome) <> ''),
  email varchar(254) CHECK (trim(email) <> ''),
  telefone varchar(20) CHECK (trim(telefone) <> ''),
  cpf varchar(11) CHECK (cpf ~ '^[0-9]{11}$'),
  observacao text,
  anonimizado_em timestamptz,
  criado_em timestamptz NOT NULL DEFAULT now(),
  criado_por uuid REFERENCES usuario(id),
  atualizado_em timestamptz NOT NULL DEFAULT now(),
  atualizado_por uuid REFERENCES usuario(id),
  versao integer NOT NULL DEFAULT 1 CHECK (versao > 0),
  excluido_em timestamptz,
  CHECK (anonimizado_em IS NOT NULL OR email IS NOT NULL OR telefone IS NOT NULL)
);
CREATE UNIQUE INDEX cliente_email_unico ON cliente (lower(email)) WHERE excluido_em IS NULL;

CREATE TABLE pedido_titular (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  cliente_id uuid NOT NULL REFERENCES cliente(id),
  tipo text NOT NULL CHECK (tipo IN ('copia', 'exclusao')),
  status text NOT NULL DEFAULT 'pendente' CHECK (status IN ('pendente', 'concluido', 'recusado')),
  motivo text,
  pedido_em timestamptz NOT NULL DEFAULT now(),
  atendido_em timestamptz,
  atendido_por uuid REFERENCES usuario(id)
);
CREATE UNIQUE INDEX pedido_titular_pendente_unico ON pedido_titular (cliente_id, tipo) WHERE status = 'pendente';

CREATE TABLE fornecedor (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  nome varchar(120) NOT NULL CHECK (trim(nome) <> ''),
  contato varchar(120),
  telefone varchar(20),
  email varchar(254),
  prazo_entrega_dias integer CHECK (prazo_entrega_dias >= 0),
  condicao_pagamento varchar(120) CHECK (trim(condicao_pagamento) <> ''),
  observacao text,
  criado_em timestamptz NOT NULL DEFAULT now(),
  criado_por uuid REFERENCES usuario(id),
  atualizado_em timestamptz NOT NULL DEFAULT now(),
  atualizado_por uuid REFERENCES usuario(id),
  versao integer NOT NULL DEFAULT 1 CHECK (versao > 0),
  excluido_em timestamptz
);

CREATE TABLE insumo (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  nome varchar(120) NOT NULL CHECK (trim(nome) <> ''),
  unidade unidade_medida NOT NULL,
  custo_unitario numeric(12,4) NOT NULL DEFAULT 0 CHECK (custo_unitario >= 0),
  estoque_minimo numeric(12,3) NOT NULL DEFAULT 0 CHECK (estoque_minimo >= 0),
  criado_em timestamptz NOT NULL DEFAULT now(),
  criado_por uuid REFERENCES usuario(id),
  atualizado_em timestamptz NOT NULL DEFAULT now(),
  atualizado_por uuid REFERENCES usuario(id),
  versao integer NOT NULL DEFAULT 1 CHECK (versao > 0),
  excluido_em timestamptz
);
CREATE UNIQUE INDEX insumo_nome_unico ON insumo (lower(nome)) WHERE excluido_em IS NULL;

CREATE TABLE insumo_fornecedor (
  insumo_id uuid NOT NULL REFERENCES insumo(id) ON DELETE CASCADE,
  fornecedor_id uuid NOT NULL REFERENCES fornecedor(id) ON DELETE CASCADE,
  codigo_fornecedor varchar(40),
  ultimo_custo numeric(12,4) CHECK (ultimo_custo >= 0),
  preferido boolean NOT NULL DEFAULT false,
  quantidade_por_embalagem numeric(12,3) NOT NULL DEFAULT 1 CHECK (quantidade_por_embalagem > 0),
  PRIMARY KEY (insumo_id, fornecedor_id)
);
CREATE UNIQUE INDEX insumo_fornecedor_preferido ON insumo_fornecedor (insumo_id) WHERE preferido;

CREATE TABLE ficha_tecnica (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  modelo_id uuid NOT NULL REFERENCES modelo(id),
  numero smallint NOT NULL CHECK (numero > 0),
  vigente boolean NOT NULL DEFAULT false,
  observacao text CHECK (trim(observacao) <> ''),
  criado_em timestamptz NOT NULL DEFAULT now(),
  criado_por uuid REFERENCES usuario(id),
  atualizado_em timestamptz NOT NULL DEFAULT now(),
  atualizado_por uuid REFERENCES usuario(id),
  versao integer NOT NULL DEFAULT 1 CHECK (versao > 0),
  UNIQUE (modelo_id, numero)
);
CREATE UNIQUE INDEX ficha_vigente_unica ON ficha_tecnica (modelo_id) WHERE vigente;

CREATE TABLE ficha_tecnica_item (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  ficha_id uuid NOT NULL REFERENCES ficha_tecnica(id) ON DELETE CASCADE,
  insumo_id uuid NOT NULL REFERENCES insumo(id),
  origem origem_consumo NOT NULL,
  opcao_id uuid REFERENCES opcao(id),
  tipo_consumo tipo_consumo NOT NULL,
  quantidade numeric(12,3) CHECK (quantidade > 0),
  formula varchar(40) CHECK (formula ~ '^[a-z][a-z0-9_]*$'),
  CHECK ((origem = 'base' AND opcao_id IS NULL) OR (origem = 'opcao' AND opcao_id IS NOT NULL)),
  CHECK ((tipo_consumo = 'fixo' AND quantidade IS NOT NULL AND formula IS NULL) OR (tipo_consumo = 'formula' AND formula IS NOT NULL AND quantidade IS NULL))
);
CREATE INDEX ficha_item_ficha ON ficha_tecnica_item (ficha_id);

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
  objeto_apagado_em timestamptz,
  tentativas_exclusao smallint NOT NULL DEFAULT 0 CHECK (tentativas_exclusao >= 0),
  erro_exclusao text,
  criado_em timestamptz NOT NULL DEFAULT now(),
  CHECK (objeto_apagado_em IS NULL OR excluido_em IS NOT NULL)
);
CREATE INDEX arquivo_usuario ON arquivo (usuario_id);
CREATE INDEX arquivo_a_excluir ON arquivo (criado_em) WHERE excluido_em IS NULL;
CREATE INDEX arquivo_objeto_pendente ON arquivo (id) WHERE excluido_em IS NOT NULL AND objeto_apagado_em IS NULL;

-- Pedidos

CREATE TABLE pedido (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  numero integer GENERATED ALWAYS AS IDENTITY UNIQUE,
  cliente_id uuid NOT NULL REFERENCES cliente(id),
  canal canal_pedido NOT NULL DEFAULT 'site',
  versao_vigente_id uuid,
  status status_pedido NOT NULL DEFAULT 'rascunho',
  entrega_prevista date,
  prioridade smallint NOT NULL DEFAULT 0 CHECK (prioridade BETWEEN 0 AND 9),
  fechado_em timestamptz,
  entregue_em timestamptz,
  termos_aceitos_em timestamptz,
  termos_versao smallint,
  criado_em timestamptz NOT NULL DEFAULT now(),
  criado_por uuid REFERENCES usuario(id),
  atualizado_em timestamptz NOT NULL DEFAULT now(),
  atualizado_por uuid REFERENCES usuario(id),
  versao integer NOT NULL DEFAULT 1 CHECK (versao > 0)
);
CREATE INDEX pedido_cliente ON pedido (cliente_id, criado_em DESC);
CREATE INDEX pedido_status ON pedido (status, atualizado_em);
CREATE INDEX pedido_fila ON pedido (status, prioridade DESC, entrega_prevista) WHERE status IN ('sinal_pago', 'em_producao', 'pronto');

CREATE TABLE pedido_versao (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  pedido_id uuid NOT NULL REFERENCES pedido(id) ON DELETE CASCADE,
  numero smallint NOT NULL CHECK (numero > 0),
  criado_por uuid NOT NULL REFERENCES usuario(id),
  ajuste numeric(12,2) NOT NULL DEFAULT 0,
  total numeric(12,2) NOT NULL CHECK (total >= 0),
  aceito_cliente_em timestamptz,
  aceito_papeleiro_em timestamptz,
  percentual_sinal numeric(5,2) CHECK (percentual_sinal BETWEEN 0 AND 100),
  prazo_producao_dias smallint CHECK (prazo_producao_dias > 0),
  criado_em timestamptz NOT NULL DEFAULT now(),
  UNIQUE (pedido_id, numero),
  UNIQUE (id, pedido_id)
);
CREATE FUNCTION versao_aceita_nao_muda() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF OLD.aceito_papeleiro_em IS NOT NULL THEN RAISE EXCEPTION 'A versão aceita do pedido não muda.'; END IF; IF TG_OP = 'DELETE' THEN RETURN OLD; END IF; RETURN NEW; END $$;
CREATE TRIGGER versao_imutavel BEFORE UPDATE OR DELETE ON pedido_versao FOR EACH ROW EXECUTE FUNCTION versao_aceita_nao_muda();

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
  preco_unitario numeric(12,2) NOT NULL CHECK (preco_unitario >= 0),
  UNIQUE (versao_id, sequencia)
);

CREATE TABLE item_opcao (
  item_id uuid NOT NULL REFERENCES item_versao(id) ON DELETE CASCADE,
  parte_codigo varchar(30) NOT NULL CHECK (trim(parte_codigo) <> ''),
  opcao_id uuid NOT NULL REFERENCES opcao(id),
  nome_opcao varchar(80) NOT NULL CHECK (trim(nome_opcao) <> ''),
  acrescimo numeric(12,2) NOT NULL DEFAULT 0,
  valor jsonb,
  PRIMARY KEY (item_id, parte_codigo)
);

CREATE TABLE item_consumo (
  item_id uuid NOT NULL REFERENCES item_versao(id) ON DELETE CASCADE,
  insumo_id uuid NOT NULL REFERENCES insumo(id),
  quantidade numeric(12,3) NOT NULL CHECK (quantidade > 0),
  custo_unitario numeric(12,4) NOT NULL CHECK (custo_unitario >= 0),
  PRIMARY KEY (item_id, insumo_id)
);
CREATE FUNCTION item_de_versao_aceita_nao_muda() RETURNS trigger LANGUAGE plpgsql AS $$
DECLARE linhas jsonb[] := '{}'; linha jsonb;
BEGIN
  IF TG_OP = 'UPDATE' AND TG_TABLE_NAME = 'item_versao' AND current_user = 'maunz_anonimizacao' THEN
    IF to_jsonb(NEW) - 'personalizacao' = to_jsonb(OLD) - 'personalizacao' THEN RETURN NEW; END IF;
  END IF;
  IF TG_OP <> 'INSERT' THEN linhas := linhas || to_jsonb(OLD); END IF;
  IF TG_OP <> 'DELETE' THEN linhas := linhas || to_jsonb(NEW); END IF;
  FOREACH linha IN ARRAY linhas LOOP
    IF EXISTS (SELECT 1 FROM pedido_versao v WHERE v.aceito_papeleiro_em IS NOT NULL AND v.id = COALESCE((linha->>'versao_id')::uuid, (SELECT i.versao_id FROM item_versao i WHERE i.id = (linha->>'item_id')::uuid))) THEN
      RAISE EXCEPTION 'A versão aceita do pedido não muda.';
    END IF;
  END LOOP;
  IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
  RETURN NEW;
END $$;
CREATE TRIGGER item_versao_imutavel BEFORE INSERT OR UPDATE OR DELETE ON item_versao FOR EACH ROW EXECUTE FUNCTION item_de_versao_aceita_nao_muda();
CREATE TRIGGER item_opcao_imutavel BEFORE INSERT OR UPDATE OR DELETE ON item_opcao FOR EACH ROW EXECUTE FUNCTION item_de_versao_aceita_nao_muda();
CREATE TRIGGER item_consumo_imutavel BEFORE INSERT OR UPDATE OR DELETE ON item_consumo FOR EACH ROW EXECUTE FUNCTION item_de_versao_aceita_nao_muda();

CREATE TABLE item_arquivo (
  item_id uuid NOT NULL REFERENCES item_versao(id) ON DELETE CASCADE,
  arquivo_id uuid NOT NULL REFERENCES arquivo(id),
  PRIMARY KEY (item_id, arquivo_id)
);
CREATE INDEX item_arquivo_arquivo ON item_arquivo (arquivo_id);

CREATE TABLE solicitacao (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  pedido_id uuid NOT NULL REFERENCES pedido(id) ON DELETE CASCADE,
  versao_base_id uuid NOT NULL REFERENCES pedido_versao(id),
  versao_proposta_id uuid REFERENCES pedido_versao(id),
  tipo tipo_solicitacao NOT NULL,
  status status_solicitacao NOT NULL DEFAULT 'pendente',
  descricao text CHECK (trim(descricao) <> ''),
  nova_entrega date,
  itens jsonb,
  resposta text CHECK (trim(resposta) <> ''),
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
CREATE INDEX solicitacao_arquivo_arquivo ON solicitacao_arquivo (arquivo_id);

CREATE TABLE comentario (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  pedido_id uuid NOT NULL REFERENCES pedido(id) ON DELETE CASCADE,
  autor_id uuid NOT NULL REFERENCES usuario(id),
  texto text NOT NULL CHECK (trim(texto) <> ''),
  criado_em timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX comentario_pedido ON comentario (pedido_id, criado_em);

CREATE TABLE historico_status (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  pedido_id uuid NOT NULL REFERENCES pedido(id) ON DELETE CASCADE,
  de status_pedido,
  para status_pedido NOT NULL,
  usuario_id uuid REFERENCES usuario(id),
  observacao text CHECK (trim(observacao) <> ''),
  criado_em timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX historico_pedido ON historico_status (pedido_id, criado_em);
CREATE FUNCTION historico_somente_insercao() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF TG_OP = 'UPDATE' AND current_user = 'maunz_anonimizacao' THEN IF NEW.observacao IS NULL AND to_jsonb(NEW) - 'observacao' = to_jsonb(OLD) - 'observacao' THEN RETURN NEW; END IF; END IF; IF TG_OP = 'DELETE' AND OLD.de IS NULL AND OLD.para = 'rascunho' AND NOT EXISTS (SELECT 1 FROM pedido WHERE id = OLD.pedido_id) THEN RETURN OLD; END IF; RAISE EXCEPTION 'A tabela % só aceita inclusão.', TG_TABLE_NAME; END $$;
CREATE TRIGGER historico_imutavel BEFORE UPDATE OR DELETE ON historico_status FOR EACH ROW EXECUTE FUNCTION historico_somente_insercao();
CREATE TRIGGER historico_sem_truncate BEFORE TRUNCATE ON historico_status FOR EACH STATEMENT EXECUTE FUNCTION somente_insercao();

CREATE TABLE notificacao (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  usuario_id uuid NOT NULL REFERENCES usuario(id),
  pedido_id uuid REFERENCES pedido(id) ON DELETE CASCADE,
  tipo varchar(40) NOT NULL CHECK (trim(tipo) <> ''),
  tentativas smallint NOT NULL DEFAULT 0 CHECK (tentativas >= 0),
  ultimo_erro text,
  proxima_tentativa_em timestamptz NOT NULL DEFAULT now(),
  enviado_em timestamptz,
  criado_em timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX notificacao_fila ON notificacao (proxima_tentativa_em) WHERE enviado_em IS NULL;

-- Contas a receber

CREATE TABLE forma_pagamento (
  forma forma_recebimento PRIMARY KEY,
  nome varchar(40) NOT NULL,
  ativo boolean NOT NULL DEFAULT true,
  maximo_parcelas smallint NOT NULL DEFAULT 1 CHECK (maximo_parcelas BETWEEN 1 AND 24),
  CHECK (maximo_parcelas = 1 OR forma = 'cartao_credito')
);
INSERT INTO forma_pagamento (forma, nome) VALUES ('pix', 'Pix'), ('dinheiro', 'Dinheiro'), ('cartao_debito', 'Cartão de débito'), ('cartao_credito', 'Cartão de crédito'), ('transferencia', 'Transferência'), ('outra', 'Outra');

CREATE TABLE conta_receber (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  pedido_id uuid NOT NULL REFERENCES pedido(id),
  tipo tipo_cobranca NOT NULL,
  valor numeric(12,2) NOT NULL CHECK (valor > 0),
  vencimento date,
  cancelada_em timestamptz,
  criado_em timestamptz NOT NULL DEFAULT now(),
  criado_por uuid REFERENCES usuario(id),
  atualizado_em timestamptz NOT NULL DEFAULT now(),
  atualizado_por uuid REFERENCES usuario(id),
  versao integer NOT NULL DEFAULT 1 CHECK (versao > 0)
);
CREATE UNIQUE INDEX conta_receber_tipo_unica ON conta_receber (pedido_id, tipo) WHERE cancelada_em IS NULL;
CREATE INDEX conta_receber_vencimento ON conta_receber (vencimento) WHERE cancelada_em IS NULL;
CREATE INDEX conta_receber_pedido ON conta_receber (pedido_id);

CREATE TABLE recebimento (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  conta_id uuid NOT NULL REFERENCES conta_receber(id),
  valor numeric(12,2) NOT NULL CHECK (valor > 0),
  forma forma_recebimento NOT NULL REFERENCES forma_pagamento(forma),
  parcelas smallint NOT NULL DEFAULT 1 CHECK (parcelas BETWEEN 1 AND 24),
  recebido_em date NOT NULL,
  chave_idempotencia varchar(64) NOT NULL UNIQUE,
  estornado_por uuid REFERENCES usuario(id),
  estornado_em timestamptz,
  motivo_estorno text,
  criado_em timestamptz NOT NULL DEFAULT now(),
  criado_por uuid REFERENCES usuario(id),
  CHECK (parcelas = 1 OR forma = 'cartao_credito'),
  CHECK ((estornado_em IS NULL) = (estornado_por IS NULL)),
  CHECK (estornado_em IS NULL OR coalesce(trim(motivo_estorno), '') <> '')
);
CREATE INDEX recebimento_conta ON recebimento (conta_id);
CREATE INDEX recebimento_data ON recebimento (recebido_em);
CREATE FUNCTION recebimento_so_estorno() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF TG_OP = 'UPDATE' AND current_user = 'maunz_anonimizacao' THEN IF NEW.motivo_estorno = 'Removido.' AND OLD.motivo_estorno IS NOT NULL AND to_jsonb(NEW) - 'motivo_estorno' = to_jsonb(OLD) - 'motivo_estorno' THEN RETURN NEW; END IF; END IF; IF TG_OP = 'UPDATE' THEN IF OLD.estornado_em IS NULL AND NEW.estornado_em IS NOT NULL AND to_jsonb(NEW) - '{estornado_em,estornado_por,motivo_estorno}'::text[] = to_jsonb(OLD) - '{estornado_em,estornado_por,motivo_estorno}'::text[] THEN RETURN NEW; END IF; END IF; RAISE EXCEPTION 'O recebimento não muda nem se apaga: só se estorna, uma vez.'; END $$;
CREATE TRIGGER recebimento_imutavel BEFORE UPDATE OR DELETE ON recebimento FOR EACH ROW EXECUTE FUNCTION recebimento_so_estorno();
CREATE TRIGGER recebimento_sem_truncate BEFORE TRUNCATE ON recebimento FOR EACH STATEMENT EXECUTE FUNCTION somente_insercao();

CREATE TABLE devolucao (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  pedido_id uuid NOT NULL REFERENCES pedido(id),
  valor numeric(12,2) NOT NULL CHECK (valor > 0),
  forma forma_recebimento NOT NULL REFERENCES forma_pagamento(forma),
  devolvido_em date NOT NULL,
  causa causa_devolucao NOT NULL,
  custo_retido numeric(12,2) NOT NULL DEFAULT 0 CHECK (custo_retido >= 0),
  motivo text NOT NULL,
  chave_idempotencia varchar(64) NOT NULL UNIQUE,
  criado_em timestamptz NOT NULL DEFAULT now(),
  criado_por uuid REFERENCES usuario(id),
  CHECK (causa = 'desistencia_depois_compra' OR custo_retido = 0)
);
CREATE INDEX devolucao_pedido ON devolucao (pedido_id);
CREATE FUNCTION devolucao_somente_insercao() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF TG_OP = 'UPDATE' AND current_user = 'maunz_anonimizacao' THEN IF NEW.motivo = 'Removido.' AND to_jsonb(NEW) - 'motivo' = to_jsonb(OLD) - 'motivo' THEN RETURN NEW; END IF; END IF; RAISE EXCEPTION 'A tabela % só aceita inclusão.', TG_TABLE_NAME; END $$;
CREATE TRIGGER devolucao_imutavel BEFORE UPDATE OR DELETE ON devolucao FOR EACH ROW EXECUTE FUNCTION devolucao_somente_insercao();
CREATE TRIGGER devolucao_sem_truncate BEFORE TRUNCATE ON devolucao FOR EACH STATEMENT EXECUTE FUNCTION somente_insercao();
DO $$ BEGIN IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'maunz_anonimizacao') THEN CREATE ROLE maunz_anonimizacao NOLOGIN; END IF; EXCEPTION WHEN duplicate_object OR unique_violation THEN NULL; END $$;
GRANT USAGE ON SCHEMA public TO maunz_anonimizacao;
GRANT SELECT, UPDATE ON item_versao, historico_status, recebimento, devolucao TO maunz_anonimizacao;
GRANT SELECT ON pedido, pedido_versao, conta_receber, cliente TO maunz_anonimizacao;
CREATE FUNCTION anonimizar_textos_protegidos(p_cliente uuid) RETURNS void
LANGUAGE plpgsql SECURITY DEFINER SET search_path = public, pg_temp AS $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM cliente WHERE id = p_cliente AND anonimizado_em IS NOT NULL) THEN
    RAISE EXCEPTION 'Só se limpam os textos de um cliente anonimizado.';
  END IF;
  UPDATE item_versao SET personalizacao = jsonb_strip_nulls(jsonb_build_object('versao_formato', personalizacao->'versao_formato'))
  WHERE versao_id IN (SELECT v.id FROM pedido_versao v JOIN pedido p ON p.id = v.pedido_id WHERE p.cliente_id = p_cliente);
  UPDATE historico_status SET observacao = NULL
  WHERE observacao IS NOT NULL AND pedido_id IN (SELECT id FROM pedido WHERE cliente_id = p_cliente);
  UPDATE recebimento SET motivo_estorno = 'Removido.'
  WHERE motivo_estorno IS NOT NULL
    AND conta_id IN (SELECT c.id FROM conta_receber c JOIN pedido p ON p.id = c.pedido_id WHERE p.cliente_id = p_cliente);
  UPDATE devolucao SET motivo = 'Removido.' WHERE pedido_id IN (SELECT id FROM pedido WHERE cliente_id = p_cliente);
END $$;
ALTER FUNCTION anonimizar_textos_protegidos(uuid) OWNER TO maunz_anonimizacao;
REVOKE EXECUTE ON FUNCTION anonimizar_textos_protegidos(uuid) FROM PUBLIC;
GRANT EXECUTE ON FUNCTION anonimizar_textos_protegidos(uuid) TO CURRENT_USER;

-- Compras

CREATE TABLE compra (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  numero integer GENERATED ALWAYS AS IDENTITY UNIQUE,
  fornecedor_id uuid NOT NULL REFERENCES fornecedor(id),
  status status_compra NOT NULL DEFAULT 'rascunho',
  previsao date,
  observacao text,
  enviada_em timestamptz,
  criado_em timestamptz NOT NULL DEFAULT now(),
  criado_por uuid REFERENCES usuario(id),
  atualizado_em timestamptz NOT NULL DEFAULT now(),
  atualizado_por uuid REFERENCES usuario(id),
  versao integer NOT NULL DEFAULT 1 CHECK (versao > 0)
);
CREATE INDEX compra_status ON compra (status, previsao);
CREATE INDEX compra_fornecedor ON compra (fornecedor_id);

CREATE TABLE compra_item (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  compra_id uuid NOT NULL REFERENCES compra(id) ON DELETE CASCADE,
  insumo_id uuid NOT NULL REFERENCES insumo(id),
  embalagens numeric(12,3) NOT NULL CHECK (embalagens > 0),
  quantidade_por_embalagem numeric(12,3) NOT NULL CHECK (quantidade_por_embalagem > 0),
  quantidade_total numeric(12,3) NOT NULL CHECK (quantidade_total > 0),
  preco_total numeric(12,2) NOT NULL CHECK (preco_total >= 0),
  UNIQUE (compra_id, insumo_id)
);
CREATE INDEX compra_item_insumo ON compra_item (insumo_id);

CREATE TABLE compra_item_pedido (
  compra_item_id uuid NOT NULL REFERENCES compra_item(id) ON DELETE CASCADE,
  pedido_id uuid NOT NULL REFERENCES pedido(id),
  quantidade numeric(12,3) NOT NULL CHECK (quantidade > 0),
  PRIMARY KEY (compra_item_id, pedido_id)
);
CREATE INDEX compra_item_pedido_pedido ON compra_item_pedido (pedido_id);

CREATE TABLE compra_recebimento (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  compra_id uuid NOT NULL REFERENCES compra(id),
  recebido_em date NOT NULL,
  chave_idempotencia varchar(64) NOT NULL,
  criado_por uuid REFERENCES usuario(id),
  criado_em timestamptz NOT NULL DEFAULT now()
);
CREATE UNIQUE INDEX compra_recebimento_chave_unica ON compra_recebimento (chave_idempotencia);
CREATE INDEX compra_recebimento_compra ON compra_recebimento (compra_id);

CREATE TABLE inventario (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  contado_em timestamptz NOT NULL DEFAULT now(),
  observacao text,
  criado_por uuid REFERENCES usuario(id),
  chave varchar(64) NOT NULL
);
CREATE UNIQUE INDEX inventario_chave_unica ON inventario (chave);

CREATE TABLE inventario_item (
  inventario_id uuid NOT NULL REFERENCES inventario(id) ON DELETE CASCADE,
  insumo_id uuid NOT NULL REFERENCES insumo(id),
  saldo_sistema numeric(12,3) NOT NULL,
  contado numeric(12,3) NOT NULL CHECK (contado >= 0),
  PRIMARY KEY (inventario_id, insumo_id)
);
CREATE INDEX inventario_item_insumo ON inventario_item (insumo_id);

CREATE TABLE movimento_estoque (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  insumo_id uuid NOT NULL REFERENCES insumo(id),
  tipo tipo_movimento NOT NULL,
  quantidade numeric(12,3) NOT NULL CHECK (quantidade <> 0),
  custo_unitario numeric(12,4) NOT NULL CHECK (custo_unitario >= 0),
  compra_recebimento_id uuid REFERENCES compra_recebimento(id),
  compra_item_id uuid REFERENCES compra_item(id),
  estorna_id uuid REFERENCES movimento_estoque(id),
  inventario_id uuid REFERENCES inventario(id),
  chave_idempotencia varchar(64) UNIQUE,
  item_id uuid REFERENCES item_versao(id),
  observacao text,
  criado_por uuid REFERENCES usuario(id),
  criado_em timestamptz NOT NULL DEFAULT now(),
  CHECK (CASE WHEN tipo::text IN ('entrada_compra', 'sobra') THEN quantidade > 0 WHEN tipo::text IN ('saida_manual', 'perda', 'saida_producao') THEN quantidade < 0 ELSE true END),
  CHECK (tipo::text NOT IN ('saida_manual', 'perda', 'ajuste', 'estorno') OR btrim(coalesce(observacao, '')) <> ''),
  CHECK ((tipo::text = 'estorno') = (estorna_id IS NOT NULL)),
  CHECK ((tipo::text = 'saida_producao') = (item_id IS NOT NULL))
);
CREATE UNIQUE INDEX movimento_estoque_estorno_unico ON movimento_estoque (estorna_id) WHERE estorna_id IS NOT NULL;
CREATE INDEX movimento_estoque_saldo ON movimento_estoque (insumo_id) INCLUDE (quantidade);
CREATE UNIQUE INDEX movimento_estoque_baixa_unica ON movimento_estoque (item_id, insumo_id) WHERE item_id IS NOT NULL AND estorna_id IS NULL;
CREATE INDEX movimento_estoque_insumo ON movimento_estoque (insumo_id, criado_em);
CREATE UNIQUE INDEX movimento_estoque_recebimento_item ON movimento_estoque (compra_recebimento_id, compra_item_id);
CREATE TRIGGER movimento_estoque_imutavel BEFORE UPDATE OR DELETE ON movimento_estoque FOR EACH ROW EXECUTE FUNCTION somente_insercao();
CREATE TRIGGER movimento_estoque_sem_truncate BEFORE TRUNCATE ON movimento_estoque FOR EACH STATEMENT EXECUTE FUNCTION somente_insercao();

-- Contas a pagar e caixa

CREATE TABLE categoria_despesa (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  nome varchar(60) NOT NULL,
  ativo boolean NOT NULL DEFAULT true
);
CREATE UNIQUE INDEX categoria_despesa_nome_unico ON categoria_despesa (lower(nome)) WHERE ativo;
INSERT INTO categoria_despesa (id, nome) VALUES ('0192a000-0000-7000-8000-000000000001', 'Compras');

CREATE TABLE conta_pagar (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  fornecedor_id uuid REFERENCES fornecedor(id),
  compra_id uuid REFERENCES compra(id),
  categoria_id uuid NOT NULL REFERENCES categoria_despesa(id),
  descricao varchar(200) NOT NULL,
  parcela smallint NOT NULL,
  total_parcelas smallint NOT NULL,
  valor numeric(12,2) NOT NULL CHECK (valor > 0),
  vencimento date NOT NULL,
  cancelada_em timestamptz,
  criado_em timestamptz NOT NULL DEFAULT now(),
  criado_por uuid REFERENCES usuario(id),
  atualizado_em timestamptz NOT NULL DEFAULT now(),
  atualizado_por uuid REFERENCES usuario(id),
  versao integer NOT NULL DEFAULT 1 CHECK (versao > 0),
  CHECK (parcela BETWEEN 1 AND total_parcelas)
);
CREATE UNIQUE INDEX conta_pagar_compra_parcela ON conta_pagar (compra_id, parcela) WHERE cancelada_em IS NULL;
CREATE INDEX conta_pagar_vencimento ON conta_pagar (vencimento) WHERE cancelada_em IS NULL;

CREATE TABLE pagamento (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  conta_id uuid NOT NULL REFERENCES conta_pagar(id),
  valor numeric(12,2) NOT NULL CHECK (valor > 0),
  forma forma_recebimento NOT NULL REFERENCES forma_pagamento(forma),
  pago_em date NOT NULL,
  chave_idempotencia varchar(64) NOT NULL UNIQUE,
  estornado_por uuid REFERENCES usuario(id),
  estornado_em timestamptz,
  motivo_estorno text,
  criado_em timestamptz NOT NULL DEFAULT now(),
  criado_por uuid REFERENCES usuario(id),
  CHECK ((estornado_em IS NULL) = (estornado_por IS NULL)),
  CHECK (estornado_em IS NULL OR coalesce(trim(motivo_estorno), '') <> '')
);
CREATE INDEX pagamento_conta ON pagamento (conta_id);
CREATE INDEX pagamento_data ON pagamento (pago_em);
CREATE FUNCTION pagamento_so_estorno() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF TG_OP = 'UPDATE' THEN IF OLD.estornado_em IS NULL AND NEW.estornado_em IS NOT NULL AND to_jsonb(NEW) - '{estornado_em,estornado_por,motivo_estorno}'::text[] = to_jsonb(OLD) - '{estornado_em,estornado_por,motivo_estorno}'::text[] THEN RETURN NEW; END IF; END IF; RAISE EXCEPTION 'O pagamento não muda nem se apaga: só se estorna, uma vez.'; END $$;
CREATE TRIGGER pagamento_imutavel BEFORE UPDATE OR DELETE ON pagamento FOR EACH ROW EXECUTE FUNCTION pagamento_so_estorno();
CREATE TRIGGER pagamento_sem_truncate BEFORE TRUNCATE ON pagamento FOR EACH STATEMENT EXECUTE FUNCTION somente_insercao();

CREATE TABLE lancamento_caixa (
  id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
  data date NOT NULL,
  valor numeric(12,2) NOT NULL CHECK (valor <> 0),
  descricao varchar(200) NOT NULL CHECK (btrim(descricao) <> ''),
  categoria_id uuid REFERENCES categoria_despesa(id),
  chave_idempotencia varchar(64) NOT NULL UNIQUE,
  estorna_id uuid REFERENCES lancamento_caixa(id),
  criado_em timestamptz NOT NULL DEFAULT now(),
  criado_por uuid REFERENCES usuario(id)
);
CREATE UNIQUE INDEX lancamento_caixa_estorno_unico ON lancamento_caixa (estorna_id) WHERE estorna_id IS NOT NULL;
CREATE INDEX lancamento_caixa_data ON lancamento_caixa (data);
CREATE TRIGGER lancamento_caixa_imutavel BEFORE UPDATE OR DELETE ON lancamento_caixa FOR EACH ROW EXECUTE FUNCTION somente_insercao();
CREATE TRIGGER lancamento_caixa_sem_truncate BEFORE TRUNCATE ON lancamento_caixa FOR EACH STATEMENT EXECUTE FUNCTION somente_insercao();

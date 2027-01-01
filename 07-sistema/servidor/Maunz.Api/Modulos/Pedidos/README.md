# Pedidos (módulo 3)

Mesma divisão de `Usuarios`. O P1 (#17) traz as tabelas e o domínio (`Dominio/`); o P2 (#18), as rotas `/api/v1/pedidos` do papeleiro; o P4 (#21, #22), resumo, envio, devolução e aceite; o P5 (#23), solicitações, cancelamento e comentários (só servidor).

- **Rascunho (Proposto):** segue o catálogo atual até o envio. A leitura recalcula o preço e marca com `motivo` o item que não vale mais (fica fora do total). Cada gravação refaz a cópia e o preço dos itens que valem, na versão 1; o que não vale fica como está se vier com o `id` e sem mudança. Só o rascunho nunca enviado pode ser apagado (CA86).
- **Personalização:** `{ "versao_formato": 1, "quero_algo_diferente": "...", "fundos": { "frente": { "arquivo_id", "zoom", "x", "y", "cobrir" }, "verso": null } }`; o resto do Apêndice B (textos) ainda não entra.

- **Preço (RN02, RN56):** centavos arredondados em cada preço unitário e no ajuste, para longe do zero; o total soma os valores já arredondados.
- **Envio:** exige a conferência e o total visto no resumo (se o preço mudou, 409); remonta os itens pelo catálogo de agora e congela (RN57).
- **Devolução:** a versão enviada fica como registro; o rascunho segue numa versão nova.
- **Aceite:** trava a linha do pedido; grava consumo, cobranças e a data de entrega; repetido devolve o pedido sem gravar. Daí em diante o banco recusa mudar a versão (RN07).
- **Produção e entrega (S5 P4):** `POST /{id}/situacao` (papeleiro) leva a `em_producao`, `pronto` ou `entregue`; a cobertura vem do líquido (RN69) e a recusa é 422 em `situacao`, com o que falta. Repetir a situação atual devolve o pedido sem gravar. Avisa o cliente com conta.
- **Avisos:** só a linha em `notificacao` (o envio do e-mail é o P6). Cliente sem conta não recebe.
- **Sinal (Proposto):** o % é copiado na versão no envio (`pedido_versao.percentual_sinal`); o aceite cobra por ele, e mudar a configuração depois não afeta o pedido enviado.
- **Prazo e saldo (Proposto):** o aceite recebe `prazoProducaoDias` (dias corridos), guardado em `pedido_versao.prazo_producao_dias`. O saldo nasce sem vencimento. **Módulo 4:** ao quitar o sinal, usar `Pedido.EntregaAPartirDe(dataDoPagamento, versao.PrazoProducaoDias)` e gravar o resultado em `pedido.entrega_prevista` (`PreverEntrega`) e no vencimento do saldo. Sem sinal (0%), isso já acontece no aceite, a partir dele. Por isso o banco não exige mais vencimento no saldo.
- **Datas de negócio:** contadas no fuso da papelaria (`papelaria.fuso`, IANA, padrão `America/Sao_Paulo`), por `Papelaria.Hoje`; o módulo 4 usa o mesmo para "hoje".
- **Ajuste na devolução (UC07):** `ajuste` opcional entra na versão nova; o cliente confirma reenviando.
- **Cliente (P6):** entra nas rotas de pedido só nos próprios (`Entrega/Dono.cs`; o resto é 404). Cria sempre para si, com canal `site`; o rascunho aceita os itens já no POST (CA97). Envio e cancelamento por ele avisam a papelaria.
- **Avisos (P6):** o envio é do `Modulos/Avisos`. Cliente sem conta não tem aviso (nem a linha).
- **Solicitação (P5):** uma aberta por pedido; só em Aguardando sinal ou Sinal pago. Criar, responder, confirmar e retirar sobem a `versao` do pedido. Aceite sem preço nem prazo novos encerra na hora, sem versão nova (Proposto).
- **Proposta (P5):** a resposta com preço ou prazo grava uma versão não vigente (`versao_proposta_id`); a confirmação a torna vigente, repete o consumo e refaz o saldo. Em `aguardando_cliente`, a leitura traz `itensPropostos`, que hoje repetem os itens atuais (BUG30). O sinal cobrado não muda, e o total não desce abaixo dele. **Módulo 4:** `solicitacao.nova_entrega` aceita prevalece sobre a conta pelo prazo ao pagar o sinal.
- **Cancelamento (P5):** motivo sempre obrigatório. Rascunho ou Enviado cancelam na hora (Rascunho → Cancelado não está na 7.2); fechado vira solicitação, ou cancela com `direto` (decisão da papelaria).
- **Foto de fundo (P7):** só na face com área de tipo imagem; o tamanho impresso é o `largura_mm` x `altura_mm` dessa área, copiado no item (a papelaria a cadastra do tamanho da capa). `item_arquivo` sai da personalização, então toda cópia do item leva o vínculo.
- **Duas versões (P7, RF32):** as duas com orientação aplicada, resolução original e sem EXIF/GPS. A de tela (sRGB, `arquivo.chave`) é a do link comum; a de impressão (perfil ICC original, `impressao/<chave>`) só pelo papeleiro, em `GET /arquivos/{id}/impressao`. O original não é guardado. O dpi usa a resolução original.
- **PUT sem `fundos` (P7):** mantém a foto do item (pelo `id`); `fundos: {}` ou face nula remove; com `fundos` presente, vale o objeto inteiro. Na troca de modelo, a foto mantida só segue nas faces que o novo aceita.
- **Que foto vale (P7):** a de quem grava, a que já está no pedido e, para o papeleiro, a enviada pela conta do cliente.
- **200 dpi (CA100):** conferido no envio: `25,4 x min(larguraPx/larguraMm, alturaPx/alturaMm) / zoom` (`Dominio/QualidadeDaFoto.cs`). Entre 200 e 299 o aviso é da tela.
- **Referências (P7):** `arquivos` (até 10, enviados por quem solicita) na criação da solicitação.

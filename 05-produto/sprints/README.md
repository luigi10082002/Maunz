# Sprints de servidor que faltam

Planejamento de 26/12/2026, para começar cada sprint sem replanejar. São **rascunhos**: não há issues no GitHub nem mudança no `schema.js`.

O documento **1.38** registra o que o usuário decidiu em 26/12/2026: RN63 a RN68 e questões 34 e 35.

O documento **1.39** registra o aceite de todas as recomendações: RN69 a RN94, UC19 a UC24 e CA101 a CA143. Só segue em aberto o que está marcado assim na seção 8 de cada arquivo.

| Sprint | Arquivo | Pacotes | Depende de |
|---|---|---|---|
| S5 · Contas a receber | [S5-contas-a-receber.md](S5-contas-a-receber.md) | 5 | S4 |
| S6 · Privacidade | [S6-privacidade.md](S6-privacidade.md) | 5 | S5 P4 (`entregue_em`) |
| S7 · Compras | [S7-compras.md](S7-compras.md) | 4 | S5 (sinal pago) |
| S8 · Estoque | [S8-estoque.md](S8-estoque.md) | 3 | S7 (`movimento_estoque`) |
| S9 · Produção | [S9-producao.md](S9-producao.md) | 4 | S5 (situação), S8 |
| S10 · Contas a pagar e caixa | [S10-contas-a-pagar-e-caixa.md](S10-contas-a-pagar-e-caixa.md) | 3 ou 4 | S5, S7 |
| S11 · Painel e relatórios | [S11-painel-e-relatorios.md](S11-painel-e-relatorios.md) | 3 | todas |

**Total:** 27 ou 28 pacotes, um pull request cada. Sem prazo em dias (cap. 15). Os maiores: S5 P2 e P3, S6 P3, S9 P1.

```
S4 -> S5 -> S6
       |--> S7 -> S8 -> S9
       |    S7 -> S10
       +--------------> S11 (por último)
```

S6 é a condição para usar fotos reais de clientes; nada depende dela.

## Como começar uma sprint

1. Responder as questões em aberto da seção 8 do arquivo.
2. Conferir o arquivo contra o código atual.
3. Criar as issues no milestone a partir da seção 5, com as etiquetas indicadas; o usuário aprova.
4. Os códigos já são os definitivos. Próximos livres: RF82, RN95, UC25, CA144.

## Comum a todos os pacotes

- Padrões de `Modulos/Cadastros` e `Modulos/Pedidos`: Problem Details, 422 por campo, 409 de versão (`If-Match` ou `versao`), 503 de banco ocupado, exclusão lógica, auditoria.
- Migração aditiva e reversível; atualizar `schema.js` e `testa-banco.mjs` (um teste que aceita e um que recusa por restrição).
- Testes de API por critério (xUnit e Testcontainers), com papel certo e errado.
- Entrega: documento (nova versão), `CHANGELOG.md`, README do módulo.

## Pendências sem sprint definida

- `GET /pedidos/{id}/versoes` está no documento e não no código: Definido em 26/12/2026: vai para a sprint Front.
- Questões 32 (conta do cliente, ligação manual) e 33 (servidor de e-mail).
- Textos da capa no servidor: está na S9 P1, mas o editor de textos da sprint Front precisa dele antes. Definido: se a Front vier antes, antecipar esse pacote.
- Hangfire: a pilha o prevê; o documento propõe `BackgroundService`. As rotinas de S5 e S6 seguem a proposta, até o usuário decidir.

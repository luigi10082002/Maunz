# PB19 · BUG25: linha de base (antes da correção)

Medida do QA em 02/01/2027, na branch `correcao/pb19-suite`, sobre uma cópia de `07-sistema` sem os testes novos.
Máquina: WSL com 12 CPUs e 3 GB de RAM, `docker compose` parado, `TESTCONTAINERS_RYUK_DISABLED=true`.

## Suíte .NET

| Passo | Testes | Falhas | Tempo total do comando | Duração informada pelo `dotnet test` |
|---|---|---|---|---|
| `dotnet build` | - | - | 14 s | - |
| Metade A | 166 | 0 | 325 s (5 min 25 s) | 5 min 19 s |
| Metade B | 533 | 0 | 1109 s (18 min 29 s) | 18 min 15 s |
| **Total** | **699** | **0** | **1448 s (24 min 8 s)** | 23 min 34 s (A + B) |

- A = `FullyQualifiedName~Pedidos|FullyQualifiedName~ModelosTestes|FullyQualifiedName~FichasTestes`; B = o complemento. Rodadas com `--no-build`, uma depois da outra.
- É uma rodada só. A ficha cita cerca de 55 min no local e 697 casos: compare o "depois" com os números desta tabela, na mesma máquina.

## `painel_volume` (3 rodadas só dele, 5 amostras cada)

| Rodada | Amostras ordenadas (ms) | Mediana (ms) | Resultado | Tempo do comando |
|---|---|---|---|---|
| 1 | 204, 210, 211, 213, 219 | 211 | passou | 49 s |
| 2 | 211, 217, 220, 228, 231 | 220 | passou | 27 s |
| 3 | 209, 217, 222, 225, 234 | 222 | passou | 17 s |

- Variação: mediana de 211 a 222 ms; amostras de 204 a 234 ms. Limite: 500 ms. O p95 não é calculado hoje.
- A instabilidade (até 1007 ms, relatada pelo QA no S11) **não se reproduziu** com a máquina livre.

## Testes novos (`ApoioTestes.cs`)

`bancos_de_teste_nao_se_misturam` e `bancos_em_paralelo`, rodados na cópia contra o código atual: `ApoioTestes` com 4 casos, 0 falhas.
Eles **passam hoje**, como esperado: protegem o isolamento na correção e não reproduzem o defeito.

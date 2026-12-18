# Fontes do documento

O DOCX e o `esquema.sql` da pasta de cima são gerados a partir daqui. Não edite os dois à mão.

| Arquivo | Conteúdo |
|---|---|
| `conteudo.js` | Texto do documento, capítulo por capítulo |
| `schema.js` | Tabelas do banco: gera o dicionário, o SQL e os diagramas |
| `historico.js` | Versões do documento. A capa usa a última |
| `diagramas.mjs` | Figuras dos casos de uso, situações, banco e arquitetura |
| `telas.js` | Captura as telas do protótipo em `imagens/`, pelo Playwright |
| `testa-banco.mjs` | Cria o banco em um PostgreSQL de teste e confere as restrições |
| `gerar.sh` | Faz tudo e copia o resultado |

## Atualizar

1. Altere `conteudo.js` e, se mudar o banco, `schema.js` e `testa-banco.mjs`.
2. Acrescente uma linha em `historico.js`.
3. Se a tela do protótipo mudou, sirva a pasta do protótipo na porta 8765 e rode `telas.js`.
4. Rode `bash gerar.sh`. Precisa do Word no Windows.
5. Confira as páginas em `saida/paginas/`.

Se o DOCX tiver sido alterado direto no Word, o script para e avisa, para não apagar as mudanças.

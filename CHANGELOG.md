# Changelog

## 1.2.0 — 2026-12-13
- **Limpeza:** botão "Fechar programas abertos" fecha, após confirmação, os navegadores e o VS Code dos itens
  marcados que estão abertos, para o cache deles poder ser limpo. Primeiro pede para as janelas fecharem
  (o programa salva a sessão); o que continuar rodando depois de 4 segundos é encerrado à força.

## 1.1.1 — 2026-12-13
- **Correção:** o cache de um navegador (Chrome, Edge, Brave, Firefox) ou do VS Code não é mais limpo enquanto o
  programa está aberto. Antes, o navegador aberto ficava com o cache pela metade e os sites seguintes abriam sem
  estilo até serem baixados de novo. Agora o item aparece como "Programa aberto: feche para limpar" e é pulado.

## 1.1.0 — 2026-12-12
- **Limpeza:** as subpastas que ficam vazias depois da limpeza também são removidas (nunca a pasta raiz do alvo,
  nem pastas que já estavam vazias, em uso ou que sejam junctions). O resumo informa quantas foram removidas.
- **Limpeza:** botão "Exportar relatório" salva em um arquivo de texto o que a última limpeza removeu, por alvo:
  arquivos removidos com tamanho, arquivos pulados e totais.

## 1.0.0 — 2026-12-11
Primeira versão completa.

### Recursos
- **Limpeza:** temporários do usuário e do Windows (mais de 1 dia), relatórios de erro (WER), cache de miniaturas,
  caches de Chrome/Edge/Brave/Firefox.
- **Limpeza — caches de desenvolvimento** (desmarcados por padrão): cache HTTP do NuGet, npm, Yarn, pip,
  compilação do Go, crates do Cargo e cache do VS Code.
- **Duplicados:** busca por tamanho → hash parcial → SHA-256; remoção para a Lixeira com nova conferência do conteúdo,
  sempre mantendo uma cópia.
- **Mapa de disco:** treemap "squarified" navegável com tabela; somente leitura.
- **Inicialização:** listar e ativar/desativar programas (chaves Run e pastas Inicializar), de forma reversível.
- **Memória:** uso de RAM por aplicativo (conjunto de trabalho privado), atualizado enquanto a aba está aberta.
- **Atualizações:** lista programas com versão nova pelo `winget` e atualiza os marcados, um por vez,
  com status por programa e opção de parar a fila.

### Acabamento
- Versão exibida na janela; ícone próprio.
- Erros inesperados não fecham o app: são mostrados e gravados em `%LocalAppData%\Broomstick\erros.log`.
- `publish.ps1` gera um executável único que não depende do .NET instalado.

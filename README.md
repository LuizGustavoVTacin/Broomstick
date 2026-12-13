<p align="center">
  <img src="docs/icon.png" width="96" alt="Ícone do Broomstick">
</p>

<h1 align="center">Broomstick</h1>

<p align="center">
  Otimizador de PC para Windows 10/11 que <b>mostra antes de agir</b>: limpeza, duplicados, mapa de disco,
  inicialização, memória e atualizações, num app só, sem placebo.
</p>

<p align="center">
  <img alt="Versão 1.2.0" src="https://img.shields.io/badge/vers%C3%A3o-1.2.0-blue">
  <img alt="Windows 10/11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4">
  <img alt="WPF" src="https://img.shields.io/badge/UI-WPF-5C2D91">
  <a href="LICENSE"><img alt="Licença MIT" src="https://img.shields.io/badge/licen%C3%A7a-MIT-green"></a>
</p>

---

## Por que o Broomstick?
Muitos "otimizadores" apagam coisas sem mostrar o quê, limpam o Registro sem motivo ou prometem "liberar RAM" à força.
O Broomstick faz o contrário:

- **Mostrar antes de agir:** sempre **Analisar → Revisar → Confirmar**.
- **Seguro por padrão:** recusa raízes de unidade e pastas do sistema e do usuário, não segue junctions, pula
  arquivos em uso e só limpa o cache de um navegador ou do VS Code com o programa fechado.
- **Reversível quando possível:** desativar um programa de inicialização não apaga a entrada; duplicados vão
  para a Lixeira.
- **Opt-in para o que custa refazer:** caches de desenvolvimento e atualizações vêm desmarcados.
- **Sem placebo:** nada de limpador de Registro nem "liberar RAM" forçado.

## Recursos
| Aba | O que faz | Altera o sistema? |
|---|---|---|
| 🧹 **Limpeza** | Temporários, relatórios de erro (WER), miniaturas, caches de Chrome/Edge/Brave/Firefox e caches de desenvolvimento (NuGet HTTP, npm, Yarn, pip, Go, Cargo, VS Code) | Apaga só o que você marcar, após confirmação. Subpastas que ficarem vazias também saem. O relatório pode ser exportado. |
| 📑 **Duplicados** | Arquivos idênticos (tamanho → hash parcial → SHA-256) | Envia para a Lixeira, sempre mantendo uma cópia |
| 🗺️ **Mapa de disco** | Treemap navegável e tabela de quanto cada pasta ocupa | Não (só abre no Explorer) |
| 🚀 **Inicialização** | Ativa e desativa programas que iniciam com o Windows | Reversível (mesmo mecanismo do Gerenciador de Tarefas) |
| 🧠 **Memória** | Uso de RAM agrupado por aplicativo | Não |
| ⬆️ **Atualizações** | Programas com versão nova, via `winget` | Instala só o que você marcar, após confirmação |

## Requisitos
- Windows 10 ou 11, 64 bits.
- Permissão de administrador (o Windows pede ao abrir, porque várias limpezas exigem).
- `winget` para a aba Atualizações (vem com o "Instalador de Aplicativo" da Microsoft Store e já está no Windows 11).

O executável publicado é autocontido: **não precisa instalar o .NET**.

## Como gerar e usar
Com o [SDK do .NET 10](https://dotnet.microsoft.com/download) instalado:

```powershell
git clone https://github.com/LuizGustavoVTacin/Broomstick.git
cd Broomstick
powershell -File publish.ps1
```

O script roda os testes e gera `artifacts\Broomstick-1.2.0-win-x64\Broomstick.exe` (~65 MB), um arquivo único
que pode ser copiado para qualquer lugar.

Para criar (ou atualizar) um atalho na Área de Trabalho apontando para essa versão:

```powershell
powershell -File tools\criar-atalho.ps1
```

Erros inesperados não fecham o app: são mostrados na tela e gravados em `%LocalAppData%\Broomstick\erros.log`.

## Desenvolvimento
```
src/Broomstick.Core/          lógica (scanners, limpeza, winget), sem UI
src/Broomstick.App/           interface WPF (MVVM + WPF-UI), roda como administrador
tests/Broomstick.Core.Tests/  testes xUnit (pastas temporárias e executores falsos; nunca o disco real nem o winget)
tools/make-icon.ps1           gera o ícone do app
tools/criar-atalho.ps1        cria o atalho na Área de Trabalho
publish.ps1                   gera o executável único de distribuição
Directory.Build.props         versão do produto (fonte única)
```

```powershell
dotnet build
dotnet test
```

Para abrir a versão de desenvolvimento: `src\Broomstick.App\bin\Debug\net10.0-windows\Broomstick.exe`.
`dotnet run` só funciona num terminal já elevado (administrador).

## Histórico de versões
Veja o [CHANGELOG](CHANGELOG.md).

## Licença
Distribuído sob a licença [MIT](LICENSE): pode usar, copiar, modificar e redistribuir, mantendo o aviso de
copyright. O software é fornecido "como está", sem garantias.

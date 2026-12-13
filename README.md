# Broomstick

Otimizador de PC pessoal para Windows 10/11, feito só com ferramentas gratuitas (C# / .NET 10 / WPF).
Versão atual: **1.2.0** — veja o [CHANGELOG](CHANGELOG.md).

## O que faz
| Aba | Função | Altera o sistema? |
|---|---|---|
| **Limpeza** | Temporários, relatórios de erro (WER), miniaturas, caches de Chrome/Edge/Brave/Firefox e caches de desenvolvimento (NuGet HTTP, npm, Yarn, pip, Go, Cargo, VS Code) | Apaga só o que você marcar, após confirmação; subpastas que ficarem vazias também saem; o relatório pode ser exportado |
| **Duplicados** | Arquivos idênticos (tamanho → hash parcial → SHA-256) | Envia para a Lixeira, sempre mantendo uma cópia |
| **Mapa de disco** | Treemap navegável + tabela de quanto cada pasta ocupa | Não (só abre no Explorer) |
| **Inicialização** | Ativar/desativar programas que iniciam com o Windows | Reversível (mesmo mecanismo do Gerenciador de Tarefas) |
| **Memória** | Uso de RAM agrupado por aplicativo | Não |
| **Atualizações** | Programas com versão nova, via `winget` | Instala só o que você marcar, após confirmação |

## Princípios
- **Mostrar antes de agir:** sempre Analisar → Revisar → Confirmar.
- **Seguro por padrão:** `SafetyGuard` recusa raízes de unidade e pastas do sistema/usuário; junctions não são seguidas; arquivos em uso são pulados; cache de navegador ou do VS Code só é limpo com o programa fechado (há um botão para fechá-lo, com confirmação).
- **Reversível quando possível:** desativar um programa de inicialização não apaga a entrada; duplicados vão para a Lixeira.
- **Opt-in para o que custa refazer:** caches de desenvolvimento e atualizações vêm desmarcados.
- **Sem placebo:** nada de limpador de Registro nem "liberar RAM" forçado.

## Usar
Execute `Broomstick.exe` (o Windows pede confirmação de administrador — várias limpezas exigem).
Para gerar o executável único, que roda sem instalar o .NET:
```
powershell -File publish.ps1
```
Saída: `artifacts\Broomstick-1.2.0-win-x64\Broomstick.exe` (~65 MB).

Para criar (ou atualizar) o atalho na Área de Trabalho apontando para essa versão:
```
powershell -File tools\criar-atalho.ps1
```

A aba Atualizações precisa do `winget` (vem com o "Instalador de Aplicativo" da Microsoft Store, já incluso no Windows 11).
Erros inesperados são gravados em `%LocalAppData%\Broomstick\erros.log`.

## Desenvolver
```
src/Broomstick.Core/        lógica (scanners, limpeza, winget) — sem UI
src/Broomstick.App/         interface WPF (MVVM + WPF-UI), roda como administrador
tests/Broomstick.Core.Tests testes xUnit (pastas temporárias e executores falsos; nunca o disco real nem o winget)
tools/make-icon.ps1         gera o ícone do app
tools/criar-atalho.ps1      cria o atalho na Área de Trabalho
Directory.Build.props       versão do produto (única fonte)
```
```
dotnet build
dotnet test
```
Para abrir a versão de desenvolvimento: `src\Broomstick.App\bin\Debug\net10.0-windows\Broomstick.exe`.
`dotnet run` só funciona em um terminal já elevado.

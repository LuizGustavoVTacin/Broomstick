using Microsoft.Win32;

namespace Broomstick.Core.Startup;

/// <summary>
/// Um lugar de onde o Windows inicia programas (chave Run ou pasta Inicializar), junto com a
/// chave StartupApproved que guarda se cada item está ativado — o mesmo mecanismo do Gerenciador de Tarefas.
/// </summary>
/// <param name="Id">Identificador estável.</param>
/// <param name="Label">Nome exibido (ex.: "Registro (usuário)").</param>
/// <param name="Hive">Raiz do Registro (HKCU, HKLM, ou uma chave de teste).</param>
/// <param name="ApprovedKeyPath">Subchave StartupApproved correspondente, relativa a <paramref name="Hive"/>.</param>
/// <param name="RunKeyPath">Chave Run relativa a <paramref name="Hive"/>, para fontes do Registro.</param>
/// <param name="FolderPath">Pasta Inicializar, para fontes de pasta.</param>
public sealed record StartupSource(
    string Id,
    string Label,
    RegistryKey Hive,
    string ApprovedKeyPath,
    string? RunKeyPath = null,
    string? FolderPath = null);

/// <param name="Source">De onde vem.</param>
/// <param name="Key">Nome do valor no Registro, ou nome do arquivo na pasta (usado em StartupApproved).</param>
/// <param name="Name">Nome exibido.</param>
/// <param name="Command">Linha de comando (Registro) ou caminho do atalho (pasta).</param>
/// <param name="IsEnabled">Se inicia com o Windows.</param>
/// <param name="TargetExists">False quando o executável apontado não existe mais (sobra de desinstalação).</param>
public sealed record StartupEntry(
    StartupSource Source,
    string Key,
    string Name,
    string Command,
    bool IsEnabled,
    bool TargetExists);

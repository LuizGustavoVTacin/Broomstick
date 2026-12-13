namespace Broomstick.Core.Updates;

/// <summary>Um programa instalado para o qual o winget tem versão mais nova.</summary>
/// <param name="Name">Nome exibido.</param>
/// <param name="Id">Identificador do pacote no winget (ex.: "Git.Git"); é o que identifica a atualização.</param>
/// <param name="CurrentVersion">Versão instalada, como o winget mostra (pode vir como "&lt; 1.2.3").</param>
/// <param name="AvailableVersion">Versão disponível.</param>
public sealed record UpgradablePackage(string Name, string Id, string CurrentVersion, string AvailableVersion);

/// <param name="Success">True se o winget terminou com código 0.</param>
/// <param name="ExitCode">Código de saída do winget.</param>
/// <param name="Message">Última linha útil da saída do winget (motivo da falha, quando houver).</param>
public sealed record UpgradeResult(bool Success, int ExitCode, string Message);

/// <summary>O winget não está instalado ou não pôde ser iniciado.</summary>
public sealed class WingetUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>O winget rodou, mas falhou (sem rede, fonte indisponível...).</summary>
public sealed class WingetException(int exitCode, string message) : Exception(message)
{
    public int ExitCode { get; } = exitCode;
}

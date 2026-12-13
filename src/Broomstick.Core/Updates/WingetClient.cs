using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Broomstick.Core.Updates;

public sealed record WingetRunResult(int ExitCode, string Output);

/// <summary>Executa o winget com os argumentos dados e devolve código de saída + saída de texto.</summary>
public delegate Task<WingetRunResult> WingetRunner(IReadOnlyList<string> arguments, CancellationToken ct);

/// <summary>
/// Lista e aplica atualizações de programas pelo winget (Gerenciador de Pacotes do Windows).
/// Usa só a fonte "winget": apps da Microsoft Store já se atualizam sozinhos, e a fonte da Store
/// exigiria aceitar um contrato em nome do usuário.
/// </summary>
public sealed class WingetClient(WingetRunner? runner = null)
{
    private const string Source = "winget";
    private readonly WingetRunner _run = runner ?? RunProcessAsync;

    /// <summary>Somente leitura: consulta o que tem versão nova.</summary>
    /// <exception cref="WingetUnavailableException">winget não instalado.</exception>
    /// <exception cref="WingetException">winget falhou (ex.: sem rede).</exception>
    public async Task<IReadOnlyList<UpgradablePackage>> ListUpgradesAsync(CancellationToken ct = default)
    {
        var result = await _run(["upgrade", "--source", Source, "--disable-interactivity"], ct).ConfigureAwait(false);
        var packages = WingetParser.ParseUpgrades(result.Output);
        if (packages.Count == 0 && result.ExitCode != 0)
            throw new WingetException(result.ExitCode, WingetParser.LastMeaningfulLine(result.Output));
        return packages;
    }

    /// <summary>
    /// Atualiza um pacote, identificado pelo ID exato. Não é cancelável de propósito:
    /// interromper um instalador no meio pode deixar o programa quebrado.
    /// </summary>
    public async Task<UpgradeResult> UpgradeAsync(UpgradablePackage package)
    {
        var result = await _run(UpgradeArguments(package), CancellationToken.None).ConfigureAwait(false);
        return new UpgradeResult(result.ExitCode == 0, result.ExitCode, WingetParser.LastMeaningfulLine(result.Output));
    }

    public static IReadOnlyList<string> UpgradeArguments(UpgradablePackage package) =>
    [
        "upgrade", "--id", package.Id, "--exact", "--source", Source,
        "--silent", "--accept-package-agreements", "--disable-interactivity",
    ];

    private static async Task<WingetRunResult> RunProcessAsync(IReadOnlyList<string> arguments, CancellationToken ct)
    {
        var info = new ProcessStartInfo("winget")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var argument in arguments) info.ArgumentList.Add(argument);

        using var process = new Process { StartInfo = info };
        try { process.Start(); }
        catch (Win32Exception ex)
        {
            throw new WingetUnavailableException(
                "O winget não foi encontrado. Ele vem com o \"Instalador de Aplicativo\" da Microsoft Store.", ex);
        }

        // Lê as duas saídas em paralelo: ler uma só pode travar o winget se a outra encher o buffer.
        var stdout = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var stderr = process.StandardError.ReadToEndAsync(CancellationToken.None);
        try
        {
            await process.WaitForExitAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { /* já terminou */ }
            throw;
        }

        var output = await stdout.ConfigureAwait(false);
        var errors = await stderr.ConfigureAwait(false);
        return new WingetRunResult(process.ExitCode, errors.Length > 0 ? output + "\n" + errors : output);
    }
}

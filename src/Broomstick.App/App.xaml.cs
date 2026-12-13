using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace Broomstick.App;

public partial class App : Application
{
    private static readonly string LogFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Broomstick", "erros.log");

    protected override void OnStartup(StartupEventArgs e)
    {
        // Erro inesperado numa operação não derruba o app: registra, avisa e segue.
        DispatcherUnhandledException += OnUnhandledException;
        base.OnStartup(e);
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        bool logged = TryLog(e.Exception);
        MessageBox.Show(
            $"Algo deu errado e a operação foi interrompida:\n\n{e.Exception.Message}" +
            (logged ? $"\n\nDetalhes gravados em:\n{LogFile}" : ""),
            "Broomstick", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private static bool TryLog(Exception ex)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogFile)!);
            File.AppendAllText(LogFile, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}{Environment.NewLine}{Environment.NewLine}");
            return true;
        }
        catch (Exception logError) when (logError is IOException or UnauthorizedAccessException) { return false; }
    }
}

namespace Broomstick.Core.Startup;

public static class CommandLine
{
    /// <summary>
    /// Extrai o executável de uma linha de comando de inicialização, expandindo variáveis de ambiente.
    /// Lida com caminho entre aspas e com caminho sem aspas contendo espaços (corta após ".exe").
    /// </summary>
    public static string? ExtractExecutable(string command)
    {
        var cmd = Environment.ExpandEnvironmentVariables(command).Trim();
        if (cmd.Length == 0) return null;

        if (cmd[0] == '"')
        {
            var end = cmd.IndexOf('"', 1);
            var quoted = end < 0 ? cmd[1..] : cmd[1..end];
            return quoted.Length == 0 ? null : quoted;
        }

        var exe = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (exe >= 0) return cmd[..(exe + 4)];

        var space = cmd.IndexOf(' ');
        return space < 0 ? cmd : cmd[..space];
    }
}

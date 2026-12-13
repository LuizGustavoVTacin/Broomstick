namespace Broomstick.Core.Updates;

/// <summary>
/// Interpreta a tabela de texto do <c>winget upgrade</c>. O winget não tem saída estruturada para esse comando,
/// e os títulos das colunas mudam com o idioma; por isso as colunas são localizadas pela posição
/// (linha de título + linha de traços), nunca pelo nome. Linhas que não encaixam na tabela são descartadas:
/// é melhor deixar de listar um pacote do que atualizar o pacote errado.
/// </summary>
public static class WingetParser
{
    public static IReadOnlyList<UpgradablePackage> ParseUpgrades(string output)
    {
        var lines = CleanLines(output);
        var packages = new List<UpgradablePackage>();

        // Só a primeira tabela: a segunda, quando existe, lista pacotes que o winget pede para não atualizar em lote.
        int separator = lines.FindIndex(1, IsSeparator);
        if (separator < 1) return packages;

        var starts = ColumnStarts(lines[separator - 1]);
        // Nome, ID, Versão, Disponível e, sem --source, também Origem.
        if (starts.Count is not (4 or 5)) return packages;

        for (int i = separator + 1; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.Length == 0) break;
            if (ParseRow(line, starts) is { } package) packages.Add(package);
        }
        return packages;
    }

    /// <summary>
    /// Linhas sem os restos da animação de progresso: o winget redesenha a mesma linha com '\r',
    /// então vale só o que vem depois do último '\r'. Espaços à esquerda são mantidos (as colunas dependem deles).
    /// </summary>
    public static List<string> CleanLines(string output) =>
        output.Split('\n')
            .Select(l => l.TrimEnd('\r'))
            .Select(l => l[(l.LastIndexOf('\r') + 1)..].TrimEnd())
            .ToList();

    /// <summary>Última linha com texto de verdade (ignora barras de progresso e o "girador").</summary>
    public static string LastMeaningfulLine(string output) =>
        CleanLines(output).Select(l => l.Trim()).LastOrDefault(l => l.Any(char.IsLetterOrDigit)) ?? "";

    private static bool IsSeparator(string line) => line.Length >= 10 && line.All(c => c == '-');

    private static List<int> ColumnStarts(string header)
    {
        var starts = new List<int>();
        int column = 0;
        for (int i = 0; i < header.Length; i++)
        {
            if (header[i] != ' ' && (i == 0 || header[i - 1] == ' ')) starts.Add(column);
            column += DisplayWidth(header[i]);
        }
        return starts;
    }

    private static UpgradablePackage? ParseRow(string line, List<int> starts)
    {
        // Posição de cada caractere em colunas de tela (caracteres largos, como CJK, ocupam duas).
        var columns = new int[line.Length + 1];
        for (int i = 0; i < line.Length; i++) columns[i + 1] = columns[i] + DisplayWidth(line[i]);

        var cells = new string[starts.Count];
        for (int k = 0; k < starts.Count; k++)
        {
            int from = Array.IndexOf(columns, starts[k]);
            if (from < 0 || from >= line.Length) return null; // linha curta (rodapé) ou desalinhada
            // Toda coluna depois da primeira tem de começar logo após um espaço; senão a linha não é da tabela.
            if (k > 0 && line[from - 1] != ' ') return null;

            int to = k + 1 < starts.Count ? Array.IndexOf(columns, starts[k + 1]) : line.Length;
            if (to < 0) to = line.Length;
            cells[k] = line[from..to].Trim();
        }

        var (name, id, version, available) = (cells[0], cells[1], cells[2], cells[3]);
        if (name.Length == 0 || version.Length == 0 || available.Length == 0) return null;
        // ID com espaço = texto solto (rodapé); ID terminado em "…" = cortado pelo winget, não serve para atualizar.
        if (id.Length == 0 || id.Any(char.IsWhiteSpace) || id.EndsWith('…')) return null;
        if (available.Any(char.IsWhiteSpace)) return null;

        return new UpgradablePackage(name, id, version, available);
    }

    private static int DisplayWidth(char c) =>
        c is (>= 'ᄀ' and <= 'ᅟ') or (>= '⺀' and <= '꓏') or (>= '가' and <= '힣')
            or (>= '豈' and <= '﫿') or (>= '︰' and <= '﹏') or (>= '＀' and <= '｠')
            or (>= '￠' and <= '￦')
            ? 2 : 1;
}

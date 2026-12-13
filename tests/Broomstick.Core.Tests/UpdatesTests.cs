using Broomstick.Core.Updates;

namespace Broomstick.Core.Tests;

/// <summary>Nenhum teste executa o winget de verdade: a saída é texto fixo e o executor é falso.</summary>
public sealed class UpdatesTests
{
    // Formato real do winget 1.30 em pt-BR com --source winget (sem coluna Origem), incluindo os dois rodapés.
    private const string PortugueseOutput =
        "   - \r   \\ \r   | \r                                                                                \r" +
        "Nome                                    ID                          Versão        Disponível\r\n" +
        "--------------------------------------------------------------------------------------------\r\n" +
        "AnyDesk                                 AnyDesk.AnyDesk             ad 9.8.3      9.8.5\r\n" +
        "Git                                     Git.Git                     2.46.0        2.56.1.2\r\n" +
        "Microsoft Visual C++ 2015-2022 (x64)    Microsoft.VCRedist.2015+    14.44.35211.0 14.52.37029.0\r\n" +
        "Ubisoft Connect                         Ubisoft.Connect             < 175.4.0     175.4.0.13459\r\n" +
        "4 atualizações disponíveis.\r\n" +
        "3 pacotes têm números de versão que não podem ser determinados. Use --include-unknown para ver todos os resultados.\r\n";

    private const string EnglishOutputWithSource =
        "Name            Id              Version Available Source\n" +
        "--------------------------------------------------------\n" +
        "7-Zip 23.01     7zip.7zip       23.01   24.08     winget\n" +
        "Node.js         OpenJS.NodeJS   20.1.0  22.3.0    winget\n" +
        "2 upgrades available.\n" +
        "\n" +
        "The following packages have an upgrade available, but require explicit targeting for upgrade:\n" +
        "Name    Id              Version Available Source\n" +
        "------------------------------------------------\n" +
        "Discord Discord.Discord 1.0.9   1.0.10    winget\n";

    [Fact]
    public void Parse_ReadsColumnsByPosition_RegardlessOfLanguage()
    {
        var packages = WingetParser.ParseUpgrades(PortugueseOutput);

        Assert.Equal(["AnyDesk.AnyDesk", "Git.Git", "Microsoft.VCRedist.2015+", "Ubisoft.Connect"],
            packages.Select(p => p.Id));
        Assert.Equal(new UpgradablePackage("Git", "Git.Git", "2.46.0", "2.56.1.2"), packages[1]);
    }

    [Fact]
    public void Parse_KeepsVersionsThatContainSpaces()
    {
        var packages = WingetParser.ParseUpgrades(PortugueseOutput);

        Assert.Equal("ad 9.8.3", packages[0].CurrentVersion);
        Assert.Equal("< 175.4.0", packages[3].CurrentVersion);
        Assert.Equal("175.4.0.13459", packages[3].AvailableVersion);
    }

    [Fact]
    public void Parse_IgnoresFooterLines()
    {
        var packages = WingetParser.ParseUpgrades(PortugueseOutput);

        Assert.Equal(4, packages.Count);
        Assert.DoesNotContain(packages, p => p.Name.Contains("atualizações") || p.Name.Contains("pacotes"));
    }

    [Fact]
    public void Parse_WithSourceColumn_ReadsOnlyFirstTable()
    {
        var packages = WingetParser.ParseUpgrades(EnglishOutputWithSource);

        Assert.Equal(
            [new("7-Zip 23.01", "7zip.7zip", "23.01", "24.08"), new("Node.js", "OpenJS.NodeJS", "20.1.0", "22.3.0")],
            packages);
    }

    [Fact]
    public void Parse_WideCharactersInName_StillFindsTheRightId()
    {
        // "微信" ocupa 4 colunas de tela com 2 caracteres: as colunas seguintes ficam 2 caracteres à esquerda.
        var output =
            "Name        Id             Version Available\n" +
            "--------------------------------------------\n" +
            "微信        Tencent.WeChat 3.9.0   3.9.12\n" +
            "Git         Git.Git        2.46.0  2.56.1\n";

        var packages = WingetParser.ParseUpgrades(output);

        Assert.Equal(["Tencent.WeChat", "Git.Git"], packages.Select(p => p.Id));
        Assert.Equal("微信", packages[0].Name);
    }

    [Fact]
    public void Parse_SkipsRowsWithTruncatedId()
    {
        var output =
            "Name        Id             Version Available\n" +
            "--------------------------------------------\n" +
            "Some App    Publisher.Lon… 1.0     2.0\n" +
            "Git         Git.Git        2.46.0  2.56.1\n";

        Assert.Equal(["Git.Git"], WingetParser.ParseUpgrades(output).Select(p => p.Id));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Nenhum pacote instalado encontrado que corresponda aos critérios de entrada.\r\n")]
    [InlineData("----------------\nsem cabeçalho antes dos traços\n")]
    [InlineData("Name Id\n----------------\nGit Git.Git\n")]
    public void Parse_WithoutUpgradeTable_ReturnsEmpty(string output)
    {
        Assert.Empty(WingetParser.ParseUpgrades(output));
    }

    [Fact]
    public void LastMeaningfulLine_SkipsProgressBarsAndSpinner()
    {
        var output = "Baixando https://example.com/setup.exe\r\n" +
                     "  ██████▒▒▒▒  60%\r  ██████████  100%\r\n" +
                     "Instalado com êxito\r\n   - \r   \\ \r\n\r\n";

        Assert.Equal("Instalado com êxito", WingetParser.LastMeaningfulLine(output));
    }

    [Fact]
    public async Task ListUpgrades_QueriesOnlyWingetSource_AndNeverInstalls()
    {
        IReadOnlyList<string>? seen = null;
        var client = new WingetClient((args, _) =>
        {
            seen = args;
            return Task.FromResult(new WingetRunResult(0, PortugueseOutput));
        });

        var packages = await client.ListUpgradesAsync();

        Assert.Equal(4, packages.Count);
        Assert.Equal(["upgrade", "--source", "winget", "--disable-interactivity"], seen);
    }

    [Fact]
    public async Task ListUpgrades_NothingToUpgrade_ReturnsEmpty()
    {
        var client = new WingetClient((_, _) => Task.FromResult(new WingetRunResult(0, "Nenhuma atualização.\r\n")));

        Assert.Empty(await client.ListUpgradesAsync());
    }

    [Fact]
    public async Task ListUpgrades_WingetFails_ThrowsWithItsMessage()
    {
        var client = new WingetClient((_, _) =>
            Task.FromResult(new WingetRunResult(-1978335212, "Falha ao abrir a fonte.\r\n")));

        var ex = await Assert.ThrowsAsync<WingetException>(() => client.ListUpgradesAsync());

        Assert.Equal(-1978335212, ex.ExitCode);
        Assert.Equal("Falha ao abrir a fonte.", ex.Message);
    }

    [Fact]
    public async Task Upgrade_TargetsExactIdSilently()
    {
        IReadOnlyList<string>? seen = null;
        var client = new WingetClient((args, _) =>
        {
            seen = args;
            return Task.FromResult(new WingetRunResult(0, "Instalado com êxito\r\n"));
        });

        var result = await client.UpgradeAsync(new UpgradablePackage("Git", "Git.Git", "2.46.0", "2.56.1"));

        Assert.True(result.Success);
        Assert.Equal("Instalado com êxito", result.Message);
        Assert.Equal(
            ["upgrade", "--id", "Git.Git", "--exact", "--source", "winget",
             "--silent", "--accept-package-agreements", "--disable-interactivity"],
            seen);
    }

    [Fact]
    public async Task Upgrade_NonZeroExitCode_IsReportedAsFailure()
    {
        var client = new WingetClient((_, _) =>
            Task.FromResult(new WingetRunResult(1603, "O instalador falhou com o código de saída: 1603\r\n")));

        var result = await client.UpgradeAsync(new UpgradablePackage("Git", "Git.Git", "2.46.0", "2.56.1"));

        Assert.False(result.Success);
        Assert.Equal(1603, result.ExitCode);
        Assert.Contains("1603", result.Message);
    }
}

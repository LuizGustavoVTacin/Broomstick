# Gera a versão de distribuição: um único Broomstick.exe que roda sem instalar o .NET.
# Uso: powershell -File publish.ps1      Saída: artifacts\Broomstick-<versão>-win-x64\Broomstick.exe
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

[xml]$props = Get-Content Directory.Build.props
$version = $props.Project.PropertyGroup.Version
$out = "artifacts\Broomstick-$version-win-x64"

dotnet test -c Release
if ($LASTEXITCODE -ne 0) { throw 'Testes falharam: nada foi publicado.' }

if (Test-Path $out) { Remove-Item $out -Recurse -Force }
dotnet publish src\Broomstick.App -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true -p:DebugType=none -o $out
if ($LASTEXITCODE -ne 0) { throw 'Falha ao publicar.' }

$exe = Get-Item "$out\Broomstick.exe"
Write-Host ("Pronto: {0} ({1:N0} MB)" -f $exe.FullName, ($exe.Length / 1MB))

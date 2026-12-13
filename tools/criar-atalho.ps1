# Cria (ou atualiza) o atalho "Broomstick" na Área de Trabalho, apontando para a versão publicada atual.
# Uso: powershell -File tools\criar-atalho.ps1      (rode depois do publish.ps1)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

[xml]$props = Get-Content (Join-Path $root 'Directory.Build.props')
$version = $props.Project.PropertyGroup.Version
$exe = Join-Path $root "artifacts\Broomstick-$version-win-x64\Broomstick.exe"
if (-not (Test-Path $exe)) { throw "Executável não encontrado: $exe. Rode publish.ps1 primeiro." }

$desktop = [Environment]::GetFolderPath('Desktop')
$lnkPath = Join-Path $desktop 'Broomstick.lnk'

$shell = New-Object -ComObject WScript.Shell
$lnk = $shell.CreateShortcut($lnkPath)
$lnk.TargetPath = $exe
$lnk.WorkingDirectory = Split-Path $exe
$lnk.IconLocation = "$exe,0"
$lnk.Description = "Broomstick $version - otimizador de PC"
$lnk.Save()

Write-Host "Atalho criado: $lnkPath -> $exe"

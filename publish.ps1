# Собирает в папку publish два варианта программы:
#   TaskbarClockWidget.exe            — без сжатия: файл больше, памяти в работе вдвое меньше;
#   TaskbarClockWidget-compressed.exe — со сжатием: файл вдвое меньше, памяти в работе больше.
# Запуск: .\publish.ps1
param([string]$Output = (Join-Path $PSScriptRoot 'publish'))

$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'TaskbarClockWidget.csproj'
$temp = Join-Path ([IO.Path]::GetTempPath()) "TaskbarClockWidget-publish-$([Guid]::NewGuid().ToString('N'))"

foreach ($variant in @(@{ Name = 'plain'; Compress = 'false' }, @{ Name = 'compressed'; Compress = 'true' })) {
    dotnet publish $project -c Release -o (Join-Path $temp $variant.Name) "-p:EnableCompressionInSingleFile=$($variant.Compress)" --nologo -v q
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

New-Item -ItemType Directory -Force $Output | Out-Null
Copy-Item (Join-Path $temp 'plain\TaskbarClockWidget.exe') (Join-Path $Output 'TaskbarClockWidget.exe') -Force
Copy-Item (Join-Path $temp 'compressed\TaskbarClockWidget.exe') (Join-Path $Output 'TaskbarClockWidget-compressed.exe') -Force
Remove-Item $temp -Recurse -Force
Get-ChildItem $Output -Filter 'TaskbarClockWidget*.exe' | ForEach-Object { '{0}: {1} МБ' -f $_.Name, [math]::Round($_.Length / 1MB) }

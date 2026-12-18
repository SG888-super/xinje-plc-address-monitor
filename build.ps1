$ErrorActionPreference = 'Stop'
$taskCompiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Force -Path 'build', 'release' | Out-Null

    & $taskCompiler /nologo /target:winexe /out:build\PLCGuard.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xml.dll /r:System.Core.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /win32icon:src\app.ico src\Engine.cs src\App.cs src\Tests.cs src\ModelCatalog.cs src\UiTheme.cs
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }

    & $taskCompiler /nologo /target:exe /out:build\PLCGuard.Check.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xml.dll /r:System.Core.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /win32icon:src\app.ico src\Engine.cs src\App.cs src\Tests.cs src\ModelCatalog.cs src\UiTheme.cs
    if ($LASTEXITCODE -ne 0) { throw 'Check build failed' }

    $uiaDir = 'C:\Windows\Microsoft.NET\assembly\GAC_MSIL'
    & $taskCompiler /nologo /target:exe /platform:x86 /out:build\XdpCommentSync.exe /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:"$uiaDir\UIAutomationClient\v4.0_4.0.0.0__31bf3856ad364e35\UIAutomationClient.dll" /r:"$uiaDir\UIAutomationTypes\v4.0_4.0.0.0__31bf3856ad364e35\UIAutomationTypes.dll" /r:"$uiaDir\WindowsBase\v4.0_4.0.0.0__31bf3856ad364e35\WindowsBase.dll" src\XdpCommentSync.cs
    if ($LASTEXITCODE -ne 0) { throw 'XDP sync helper build failed' }

    & .\build\PLCGuard.Check.exe --self-test
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }

    # Keep the repository path ASCII so this script also works without a BOM.
    $exeName = (-join ([char[]](0x4FE1, 0x6377, 0x5B9E, 0x65F6, 0x76D1, 0x63A7, 0x52A9, 0x624B))) + '.exe'
    Copy-Item -LiteralPath 'build\PLCGuard.exe' -Destination (Join-Path 'release' $exeName) -Force
    Copy-Item -LiteralPath 'build\XdpCommentSync.exe' -Destination 'release\XdpCommentSync.exe' -Force
    Copy-Item -LiteralPath 'src\app.ico' -Destination 'release\app.ico' -Force
    Write-Host "Built release\$exeName"
} finally {
    Pop-Location
}

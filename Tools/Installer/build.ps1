param([switch]$Test,[switch]$BuildChecks)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $shared=@('/nologo','/optimize+','/nowarn:0649','/r:System.IO.Compression.dll','/r:System.Runtime.Serialization.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll')
    New-Item -ItemType Directory -Force bin | Out-Null
    & $compiler @shared /target:winexe /out:bin\UnitedFront-Setup.exe Setup.cs
    if($LASTEXITCODE){throw 'Installer build failed'}
    if($Test -or $BuildChecks){
        & $compiler @shared /target:exe /main:UnitedFrontSetup.Checks /out:bin\Checks.exe Setup.cs Checks.cs
        if($LASTEXITCODE){throw 'Test build failed'}
        if(!$Test){return}
        & .\bin\Checks.exe
        if($LASTEXITCODE){throw 'Installer checks failed'}
    }
}finally{Pop-Location}

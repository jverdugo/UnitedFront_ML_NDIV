param([switch]$Test,[switch]$BuildChecks,[string]$Bundle)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    $compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $shared=@('/nologo','/optimize+','/nowarn:0649','/r:System.IO.Compression.dll','/r:System.Runtime.Serialization.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll')
    New-Item -ItemType Directory -Force bin | Out-Null
    $output='bin\UnitedFront-Setup.exe'
    if($Bundle){
        if(-not [System.IO.Path]::IsPathRooted($Bundle)){throw 'Use an absolute path to the player ZIP'}
        $shared+="/resource:$Bundle,UnitedFront.Player.zip"
        $output='bin\UnitedFront-Setup-NDIV08-Offline.exe'
    }
    & $compiler @shared /target:winexe "/out:$output" Setup.cs
    if($LASTEXITCODE){throw 'Installer build failed'}
    if($Test -or $BuildChecks){
        & $compiler @shared /target:exe /main:UnitedFrontSetup.Checks /out:bin\Checks.exe Setup.cs Checks.cs
        if($LASTEXITCODE){throw 'Test build failed'}
        if(!$Test){return}
        & .\bin\Checks.exe
        if($LASTEXITCODE){throw 'Installer checks failed'}
    }
}finally{Pop-Location}

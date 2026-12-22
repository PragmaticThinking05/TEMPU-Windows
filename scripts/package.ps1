param([switch]$SkipBuild, [string]$Archive='TEMPU-win-x64.zip')
$ErrorActionPreference='Stop'
$env:DebugType='none'
$env:DebugSymbols='false'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    & (Join-Path $PSScriptRoot "restore-bank.ps1")
    if (!$SkipBuild) {
        if (Test-Path dist) {throw 'Use a clean checkout or move the previous dist directory aside.'}
        dotnet restore TEMPU.Windows.sln --locked-mode -p:SelfContained=true
        if ($LASTEXITCODE) {throw 'Restore failed'}
        dotnet build TEMPU.Windows.sln --no-restore -m:1 -c Release -p:SelfContained=true
        if ($LASTEXITCODE) {throw 'Build failed'}
        foreach ($project in 'Desktop','CLI') {
            dotnet publish "src/$project" -c Release --no-build -r win-x64 --self-contained -o dist
            if ($LASTEXITCODE) {throw 'Publish failed'}
        }
    }
    $cache=if ($env:NUGET_PACKAGES) {$env:NUGET_PACKAGES} else {Join-Path $HOME '.nuget/packages'}
    $frameworks=(Get-Content dist/tempu.runtimeconfig.json -Raw | ConvertFrom-Json).runtimeOptions.includedFrameworks
    foreach ($framework in $frameworks) {
        $pack=Join-Path $cache ($framework.name.ToLowerInvariant()+'.runtime.win-x64/'+$framework.version)
        Get-ChildItem $pack -File | Where-Object Name -Match '^(LICENSE|THIRD-PARTY-NOTICES)' | ForEach-Object {
            Copy-Item -LiteralPath $_.FullName -Destination ("dist/"+$framework.name+"-"+$_.Name)
        }
    }
    Copy-Item *.md dist/
    Copy-Item examples dist/ -Recurse -Force
    New-Item -ItemType Directory -Force dist/scripts | Out-Null
    Copy-Item scripts/studio_link.py,scripts/setup-vocals.ps1 dist/scripts/
    foreach($name in 'LICENSE','WebView2-LICENSE.txt','WebView2-NOTICE.txt','Microsoft.NETCore.App-LICENSE.TXT','Microsoft.NETCore.App-THIRD-PARTY-NOTICES.TXT','Microsoft.WindowsDesktop.App-LICENSE','Orchestra/index.json','Orchestra/VSCO-LICENSE.txt','Orchestra/violin.pcm','SoundFonts/FluidR3_GM.sf2','SoundFonts/FluidR3-LICENSE.txt','SoundFonts/MeltySynth-LICENSE.txt','MeltySynth.dll','TEMPU.Windows.exe','tempu.exe','Web/index.html') {
        if (!(Test-Path "dist/$name")) {throw "Missing $name"}
    }
    if ((Get-FileHash dist/SoundFonts/FluidR3_GM.sf2).Hash -ne (Get-FileHash src/SoundFonts/FluidR3_GM.sf2).Hash) {throw "Packaged SoundFont mismatch"}
    [System.IO.Compression.ZipFile]::CreateFromDirectory((Resolve-Path dist).Path, (Join-Path $PWD $Archive))
    Get-FileHash $Archive
} finally {Pop-Location}

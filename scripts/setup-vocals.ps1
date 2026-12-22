param([string]$Archive)
$ErrorActionPreference='Stop'
$homeDir=Join-Path $env:LOCALAPPDATA 'TEMPU.Windows\Vocals'
New-Item -ItemType Directory -Force $homeDir | Out-Null
if (!$Archive) {
    $Archive=Join-Path $homeDir 'Chiaki.zip'
    if (!(Test-Path $Archive)) {
        Invoke-WebRequest 'https://huggingface.co/chiakic/chiaki-diffsinger/resolve/2f157b5dcdea1ce7f67715dd80c3a7d870b4afe5/Chiaki.zip' -OutFile "$Archive.part"
        Move-Item -LiteralPath "$Archive.part" -Destination $Archive
    }
}
if ((Get-FileHash -LiteralPath $Archive).Hash -ne 'E14B743A197293626A57791DDD7FC0705291EA8D33BA6C3E42E08CA326096087') {throw 'Unexpected CHiAKi archive hash'}
python -m venv "$homeDir\venv"
if ($LASTEXITCODE) {throw 'Python venv creation failed'}
$py=Join-Path $homeDir 'venv\Scripts\python.exe'
& $py -m pip install --disable-pip-version-check --quiet onnxruntime==1.32.0 numpy==2.5.5 scipy==1.18.1
if ($LASTEXITCODE) {throw 'Vocal dependencies failed'}
& $py -m zipfile -e $Archive $homeDir
if ($LASTEXITCODE) {throw 'Voicebank extraction failed'}
Write-Output 'CHiAKi v1.8.2 installed. Include Vocal: CHiAKi (DiffSinger) in credits.'


$ErrorActionPreference='Stop'
$bank=Join-Path $PSScriptRoot '../src/SoundFonts/FluidR3_GM.sf2'
$sha='74594E8F4250680ADF590507A306655A299935343583256F3B722C48A1BC1CB0'
if (Test-Path -LiteralPath $bank) {
    if ((Get-FileHash $bank).Hash -ne $sha) {throw 'Existing bank differs. Move it aside before restoring.'}
    return
}
$temp=[System.IO.Directory]::CreateTempSubdirectory('tempu-sf2-')
try {
    $deb=Join-Path $temp.FullName 'fluid.deb'
    Invoke-WebRequest 'https://deb.debian.org/debian/pool/main/f/fluid-soundfont/fluid-soundfont-gm_3.1-6_all.deb' -OutFile $deb
    if ((Get-FileHash $deb).Hash -ne '9965FBCC6ACEE17D6F72B685D28C7F968EC64EBA14645445B476D5C6CC2EEE4C') {throw 'Package checksum mismatch'}
    tar.exe -xf $deb -C $temp.FullName data.tar.xz
    if ($LASTEXITCODE) {throw 'Cannot unpack Debian archive'}
    tar.exe -xf (Join-Path $temp.FullName 'data.tar.xz') -C $temp.FullName ./usr/share/sounds/sf2/FluidR3_GM.sf2
    if ($LASTEXITCODE) {throw 'Cannot extract bank'}
    $file=Join-Path $temp.FullName 'usr/share/sounds/sf2/FluidR3_GM.sf2'
    if ((Get-FileHash $file).Hash -ne $sha) {throw 'SoundFont checksum mismatch'}
    Copy-Item -LiteralPath $file -Destination $bank
} finally { $temp.Delete($true) }

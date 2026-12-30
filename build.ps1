param([switch]$Test, [switch]$Installer)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sha = 'b37740a72a7a9706216df9f0134894bb7a850b356fd149398c67d874cbcfacb4'
if (!(Test-Path 'SDL2.dll')) {
  New-Item -Path 'out' -ItemType Directory -Force | Out-Null
  Invoke-WebRequest -UseBasicParsing 'https://www.libsdl.org/release/SDL2-devel-2.32.10-VC.zip' -OutFile 'out/sdl.zip'
  if ((Get-FileHash 'out/sdl.zip').Hash -ne 'af347939395a58b365846aaea27391e69f9ec9d4dd650d6ac40802159b418a6e') {throw 'SDL archive mismatch'}
  Expand-Archive 'out/sdl.zip' 'out/dep' -Force
  Copy-Item 'out/dep/SDL2-2.32.10/lib/x64/SDL2.dll' .
}
if ((Get-FileHash 'SDL2.dll').Hash -ne $sha) {throw 'SDL binary mismatch'}
$common = @('/nologo','/platform:x64','/codepage:65001','/r:System.dll','/r:System.Core.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/resource:assets/Glifo.png,Glifo.png','Fonte/PadLink.cs','Fonte/Native.cs')
& $csc @common /target:winexe /win32icon:assets/PadLink.ico /out:PadLink.exe
if ($LASTEXITCODE) {throw 'Build failed'}
if ($Test) {
  foreach ($t in 'TestePS4','TestePS5','TesteVia','TesteEntradas','TesteRGB','TesteMemoria','TesteLab') {
    & $csc @common "/main:$t" "/out:$t.exe" "Fonte/$t.cs"
    if ($LASTEXITCODE) {throw "Compile failed $t"}
    & ".\$t.exe"
    if ($LASTEXITCODE) {throw "Test failed $t"}
  }
}
if ($Installer) {
  $make = Join-Path ${env:ProgramFiles(x86)} 'NSIS\makensis.exe'
  & $make /INPUTCHARSET UTF8 PadLink.nsi
  if ($LASTEXITCODE) {throw 'Installer failed'}
}

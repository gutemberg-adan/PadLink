Unicode True
!include "MUI2.nsh"
!include "x64.nsh"
Name "PadLink"
OutFile "PadLink_1.0.1_Setup_x64.exe"
InstallDir "$LOCALAPPDATA\Programs\Glifo\PadLink"
RequestExecutionLevel user
SetCompressor /SOLID lzma
BrandingText "Glifo Works  /  PadLink 1.0.1"
VIProductVersion "1.0.1.0"
VIAddVersionKey "ProductName" "PadLink"
VIAddVersionKey "FileDescription" "Instalador do PadLink"
VIAddVersionKey "FileVersion" "1.0.1"
VIAddVersionKey "CompanyName" "Glifo Works"
VIAddVersionKey "LegalCopyright" "Glifo Works"
!define MUI_ICON "assets\PadLink.ico"
!define MUI_UNICON "assets\PadLink.ico"
!define MUI_ABORTWARNING
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\PadLink.exe"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "PortugueseBR"
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\Glifo.PadLink"
!macro Check
 System::Call 'kernel32::OpenMutexW(i 0x100000,i 0,w "Local\Glifo.PadLink") p.r0'
 ${If} $0 != 0
  System::Call 'kernel32::CloseHandle(p r0)'
  MessageBox MB_OK "Feche o PadLink pelo ícone na bandeja e tente novamente." /SD IDOK
  Abort
 ${EndIf}
!macroend
Function .onInit
 ${IfNot} ${RunningX64}
   MessageBox MB_OK "O PadLink precisa do Windows de 64 bits." /SD IDOK
   Abort
 ${EndIf}
 ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
 ${If} $0 < 528040
  MessageBox MB_OK "Instale o .NET Framework 4.8 antes de continuar." /SD IDOK
  Abort
 ${EndIf}
 !insertmacro Check
FunctionEnd
Function un.onInit
 !insertmacro Check
FunctionEnd
Section "PadLink para Windows" Main
 SectionIn RO
 SetOutPath "$INSTDIR"
 File "PadLink.exe"
 File "gamecontrollerdb.txt"
 File "SDL2.dll"
 File "LICENSE-SDL2.txt"
 File "LICENSE-DB.txt"
 File "LEIA-ME.txt"
 WriteUninstaller "$INSTDIR\Desinstalar.exe"
 CreateShortcut "$SMPROGRAMS\PadLink.lnk" "$INSTDIR\PadLink.exe"
 WriteRegStr HKCU "${KEY}" "DisplayName" "PadLink"
 WriteRegStr HKCU "${KEY}" "DisplayVersion" "1.0.1"
 WriteRegStr HKCU "${KEY}" "Publisher" "Glifo Works"
 WriteRegStr HKCU "${KEY}" "DisplayIcon" "$INSTDIR\PadLink.exe"
 WriteRegStr HKCU "${KEY}" "UninstallString" '$\"$INSTDIR\Desinstalar.exe$\"'
 WriteRegDWORD HKCU "${KEY}" "NoModify" 1
 WriteRegDWORD HKCU "${KEY}" "NoRepair" 1
SectionEnd
Section "Atalho na área de trabalho"
 CreateShortcut "$DESKTOP\PadLink.lnk" "$INSTDIR\PadLink.exe"
SectionEnd
Section /o "Iniciar na bandeja ao entrar no Windows"
 CreateShortcut "$SMSTARTUP\PadLink.lnk" "$INSTDIR\PadLink.exe" "--tray"
SectionEnd
Section "Uninstall"
 Delete "$SMSTARTUP\PadLink.lnk"
 Delete "$DESKTOP\PadLink.lnk"
 Delete "$SMPROGRAMS\PadLink.lnk"
 Delete "$INSTDIR\PadLink.exe"
 Delete "$INSTDIR\gamecontrollerdb.txt"
 Delete "$INSTDIR\SDL2.dll"
 Delete "$INSTDIR\LICENSE-DB.txt"
 Delete "$INSTDIR\LICENSE-SDL2.txt"
 Delete "$INSTDIR\LEIA-ME.txt"
 Delete "$INSTDIR\Desinstalar.exe"
 RMDir "$INSTDIR"
 DeleteRegKey HKCU "${KEY}"
 DeleteRegValue HKCU "Software\Glifo\PadLink" "Alerts"
 DeleteRegKey HKCU "Software\Glifo\PadLink\OriginalRGB"
 DeleteRegKey HKCU "Software\Glifo\PadLink\ActiveRGB"
 DeleteRegKey /ifempty HKCU "Software\Glifo\PadLink"
SectionEnd

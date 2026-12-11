Unicode true
RequestExecutionLevel user
!include MUI2.nsh
!include LogicLib.nsh

Name "WinApp Craft"
OutFile "${OUTPUT}"
InstallDir "$LOCALAPPDATA\WinAppCraft"
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\WinAppCraft"
InstallDirRegKey HKCU "${UNINSTALL_KEY}" "InstallLocation"

!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

Var parentPid
Var quiet
Function .onInit
    ; Use the Windows argument parser for quoted custom directories from older clients.
    System::Call 'kernel32::GetCommandLineW() p.r0'
    System::Call 'shell32::CommandLineToArgvW(p r0, *i .r1) p.r2'
    StrCpy $3 $2
    ${While} $1 > 1
        IntOp $3 $3 + ${NSIS_PTR_SIZE}
        System::Call '*$3(p .r4)'
        System::Call '*$4(&w${NSIS_MAX_STRLEN} .r5)'
        StrCpy $6 $5 5
        StrCpy $7 $5 9
        ${If} $5 == "/quiet"
            StrCpy $quiet 1
            SetSilent silent
        ${ElseIf} $6 == "/dir="
            StrCpy $INSTDIR $5 "" 5
        ${ElseIf} $7 == "/waitpid="
            StrCpy $parentPid $5 "" 9
            SetSilent silent
        ${EndIf}
        IntOp $1 $1 - 1
    ${EndWhile}
    System::Call 'kernel32::LocalFree(p r2)'
    ${If} $parentPid != ""
        System::Call 'kernel32::OpenProcess(i 0x100000, i 0, i $parentPid) p.r0 ?e'
        Pop $1
        ${If} $0 != 0
            System::Call 'kernel32::WaitForSingleObject(p r0, i 30000) i.r1'
            System::Call 'kernel32::CloseHandle(p r0)'
            ${If} $1 != 0
                Abort
            ${EndIf}
        ${ElseIf} $1 != 87
            Abort
        ${EndIf}
    ${EndIf}
FunctionEnd

Section
    SetOutPath "$INSTDIR"
    File /r "${PAYLOAD}\*"
    CreateDirectory "$INSTDIR\apps"
    WriteUninstaller "$INSTDIR\Uninstall.exe"
    CreateShortcut "$SMPROGRAMS\WinApp Craft.lnk" "$INSTDIR\Platform.exe"
    WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayName" "WinApp Craft"
    WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayIcon" "$INSTDIR\Platform.exe"
    WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoModify" 1
    WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoRepair" 1
    WriteRegStr HKCU "${UNINSTALL_KEY}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "${UNINSTALL_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    ${If} $parentPid != ""
    ${AndIf} $quiet != 1
        Exec '"$INSTDIR\Platform.exe"'
    ${EndIf}
SectionEnd

Section "Uninstall"
    !include "${CLEANUP}"
    Delete "$INSTDIR\Uninstall.exe"
    RMDir "$INSTDIR\apps"
    RMDir "$INSTDIR"
    ReadRegStr $0 HKCU "${UNINSTALL_KEY}" "InstallLocation"
    ${If} $0 == $INSTDIR
        Delete "$SMPROGRAMS\WinApp Craft.lnk"
        DeleteRegKey HKCU "${UNINSTALL_KEY}"
    ${EndIf}
SectionEnd

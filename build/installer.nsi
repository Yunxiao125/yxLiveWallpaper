!include "MUI2.nsh"
Unicode true

!define APP_VERSION "3.4.1"

Name "yxLiveWallpaper v${APP_VERSION}"
OutFile "..\dist\yxLiveWallpaper Setup ${APP_VERSION}.exe"
InstallDir "$LOCALAPPDATA\Programs\yxLiveWallpaper"
InstallDirRegKey HKCU "Software\yxLiveWallpaper" "InstallDir"
RequestExecutionLevel user
SetCompressor /SOLID lzma

VIProductVersion "3.4.1.0"
VIAddVersionKey "ProductName" "yxLiveWallpaper"
VIAddVersionKey "FileDescription" "yxLiveWallpaper 安装程序"
VIAddVersionKey "ProductVersion" "${APP_VERSION}"
VIAddVersionKey "FileVersion" "3.4.1.0"

!define MUI_ICON "icon.ico"
!define MUI_UNICON "icon.ico"
!define MUI_ABORTWARNING

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\yxLiveWallpaper.exe"
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

Section "yxLiveWallpaper" SecMain
  SetOutPath "$INSTDIR"
  ExecWait 'taskkill /F /IM yxLiveWallpaper.exe' $0
  File "out\yxLiveWallpaper.exe"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  WriteRegStr HKCU "Software\yxLiveWallpaper" "InstallDir" "$INSTDIR"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\yxLiveWallpaper" "DisplayName" "yxLiveWallpaper"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\yxLiveWallpaper" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\yxLiveWallpaper" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\yxLiveWallpaper" "DisplayIcon" "$INSTDIR\yxLiveWallpaper.exe"
  CreateDirectory "$SMPROGRAMS\yxLiveWallpaper"
  CreateShortcut "$SMPROGRAMS\yxLiveWallpaper\yxLiveWallpaper.lnk" "$INSTDIR\yxLiveWallpaper.exe"
  CreateShortcut "$SMPROGRAMS\yxLiveWallpaper\卸载 yxLiveWallpaper.lnk" "$INSTDIR\Uninstall.exe"
  CreateShortcut "$DESKTOP\yxLiveWallpaper.lnk" "$INSTDIR\yxLiveWallpaper.exe"
SectionEnd

Section "Uninstall"
  ExecWait 'taskkill /F /IM yxLiveWallpaper.exe' $0
  Delete "$DESKTOP\yxLiveWallpaper.lnk"
  Delete "$SMPROGRAMS\yxLiveWallpaper\yxLiveWallpaper.lnk"
  Delete "$SMPROGRAMS\yxLiveWallpaper\卸载 yxLiveWallpaper.lnk"
  RMDir "$SMPROGRAMS\yxLiveWallpaper"
  Delete "$INSTDIR\yxLiveWallpaper.exe"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "yxLiveWallpaper"
  DeleteRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\yxLiveWallpaper"
  DeleteRegKey HKCU "Software\yxLiveWallpaper"
SectionEnd

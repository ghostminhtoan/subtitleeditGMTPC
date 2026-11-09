@echo off
setlocal enabledelayedexpansion
chcp 65001 >nul

:: ========================================================
:: BAT BUOC LUON LUON HIEN THI TRONG CUA SO COMMAND PROMPT
:: Giup nguoi dung truc tiep quan sat tien do tung giay
:: ========================================================
set "NO_PAUSE="
for %%I in (%*) do (
    if /I "%%~I"=="--no-pause" set "NO_PAUSE=1"
    if /I "%%~I"=="--skip-pause" set "NO_PAUSE=1"
)

if not "%IN_VISIBLE_CMD%"=="1" (
    if not defined NO_PAUSE (
        where python >nul 2>&1
        if !ERRORLEVEL! EQU 0 (
            if exist "%~dp0build_in_cmd.py" (
                python "%~dp0build_in_cmd.py" --target "upload beta.cmd" %*
                exit /b !ERRORLEVEL!
            )
        )
    )
)

title Upload Release Beta (Direct-to-S3) - Subtitle Edit GMTPC

cd /d "%~dp0"

:: Tu dong vo hieu hoa QuickEdit Mode tren Windows Console chong freeze tien trinh
powershell -NoProfile -Command "Add-Type -TypeDefinition 'using System;using System.Runtime.InteropServices;public class C{[DllImport(\"kernel32.dll\")]public static extern IntPtr GetStdHandle(int n);[DllImport(\"kernel32.dll\")]public static extern bool GetConsoleMode(IntPtr h,out uint m);[DllImport(\"kernel32.dll\")]public static extern bool SetConsoleMode(IntPtr h,uint m);public static void F(){IntPtr p=GetStdHandle(-10);uint m;GetConsoleMode(p,out m);SetConsoleMode(p,(m&~0x0040u)|0x0080u);}}';[C]::F();" >nul 2>&1

echo ========================================================
echo   Subtitle Edit GMTPC - GitHub Release Beta Uploader
echo   Phuong thuc: Microsoft Edge Direct-to-S3 (~100+ Mbps)
echo   Target: ghostminhtoan/subtitleeditGMTPC
echo   Release Tag: beta
echo   Speed Guard: ^>= 10 Mbps sau 7 giay (Retry vo han)
echo   Backup: Tu dong rename file cu thanh zbackup.SubtitleEdit.exe
echo ========================================================
echo.

:: Kiem tra neu chua build thi tu dong build vao thu muc publish
if not exist "%~dp0Subtitle Edit GMTPC\publish\SubtitleEdit.exe" (
    echo [BUILD] Chua tim thay SubtitleEdit.exe trong publish. Dang tien hanh build...
    dotnet publish "%~dp0Subtitle Edit GMTPC\src\ui\UI.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugSymbols=false -p:DebugType=none -o "%~dp0Subtitle Edit GMTPC\publish\"
    if !ERRORLEVEL! NEQ 0 (
        echo [LOI] Build that bai!
        exit /b 1
    )
)

:: Don dep file lock ton dong neu co truoc khi khoi dong
del /f /q "%~dp0.edge_profile\lockfile" 2>nul
del /f /q "%~dp0.edge_profile\Singleton*" 2>nul
del /f /q "%~dp0.edge_profile\Default\lockfile" 2>nul
del /f /q "%~dp0.edge_profile\Default\Singleton*" 2>nul

where python >nul 2>&1
if %ERRORLEVEL% NEQ 0 (
    echo [LOI] Khong tim thay Python! Vui long cai dat Python.
    exit /b 1
)

echo [INFO] Khoi chay tien trinh Microsoft Edge Direct-to-S3...
python "%~dp0upload_beta_browser.py" %*
set UPLOAD_EXIT=%ERRORLEVEL%

if %UPLOAD_EXIT% NEQ 0 (
    echo.
    echo [CANH BAO] Upload gap su co (Exit code: %UPLOAD_EXIT%).
)

:FINISHED
echo.
if defined NO_PAUSE goto END_OF_SCRIPT
echo Nhan phim bat ky de dong cua so nay...
pause >nul

:END_OF_SCRIPT
exit /b %UPLOAD_EXIT%

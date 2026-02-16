@echo off
REM ============================================================================
REM Quick Installation Helper
REM Helps set up test scripts in your project structure
REM Run this from the directory containing all the test script files
REM ============================================================================

echo ============================================================================
echo STM32 USB DFU CLI - Test Scripts Installation Helper
echo ============================================================================
echo.

REM Detect if we're already in a test directory
if exist "%~dp0find_cli.bat" (
    echo Detected test scripts in current directory: %~dp0
    echo.
    
    REM Try to detect project root
    if exist "%~dp0..\..\src\Stm32.DfuUsb.Cli" (
        echo Detected project structure - already in /test/cli/ directory
        echo.
        echo Running setup verification...
        echo.
        call "%~dp0verify_setup.bat"
        goto :END
    ) else if exist "%~dp0..\Stm32.DfuUsb.Cli" (
        echo Detected flat structure - already in test directory
        echo.
        echo Running setup verification...
        echo.
        call "%~dp0verify_setup.bat"
        goto :END
    )
)

echo This helper will guide you through setting up test scripts.
echo.
echo Where are your test scripts currently located?
echo   1. Already in /test/cli/ directory (verify setup)
echo   2. In downloads/temp folder (need to copy to project)
echo   3. Not sure / need help
echo   0. Cancel
echo.
set /p CHOICE="Enter choice (0-3): "

if "%CHOICE%"=="0" goto :END
if "%CHOICE%"=="1" goto :VERIFY
if "%CHOICE%"=="2" goto :COPY
if "%CHOICE%"=="3" goto :HELP

echo Invalid choice
goto :END

:VERIFY
echo.
echo Running setup verification...
echo.
if exist "%~dp0verify_setup.bat" (
    call "%~dp0verify_setup.bat"
) else (
    echo ERROR: verify_setup.bat not found
    echo Please ensure all test files are in the current directory.
)
goto :END

:COPY
echo.
echo ============================================================================
echo Copy Test Scripts to Project
echo ============================================================================
echo.
echo Please provide the full path to your project root directory.
echo Example: C:\Projects\Stm32.DfuUsb
echo.
set /p PROJECT_ROOT="Project root path: "

if not exist "%PROJECT_ROOT%" (
    echo ERROR: Directory does not exist: %PROJECT_ROOT%
    goto :END
)

REM Check if src\Stm32.DfuUsb.Cli exists
if not exist "%PROJECT_ROOT%\src\Stm32.DfuUsb.Cli" (
    echo WARNING: Could not find src\Stm32.DfuUsb.Cli in %PROJECT_ROOT%
    echo.
    set /p CONTINUE="Continue anyway? (Y/N): "
    if /i not "%CONTINUE%"=="Y" goto :END
)

REM Create test\cli directory
set "TARGET_DIR=%PROJECT_ROOT%\test\cli"
echo.
echo Target directory: %TARGET_DIR%
echo.

if exist "%TARGET_DIR%" (
    echo Directory already exists.
    set /p OVERWRITE="Overwrite existing files? (Y/N): "
    if /i not "%OVERWRITE%"=="Y" goto :END
) else (
    echo Creating directory...
    mkdir "%TARGET_DIR%"
    if %ERRORLEVEL% NEQ 0 (
        echo ERROR: Failed to create directory
        goto :END
    )
)

echo.
echo Copying test scripts...
copy "%~dp0*.bat" "%TARGET_DIR%\" >nul
copy "%~dp0*.md" "%TARGET_DIR%\" >nul
if exist "%~dp0.gitignore" copy "%~dp0.gitignore" "%TARGET_DIR%\" >nul

echo.
echo Done! Files copied to: %TARGET_DIR%
echo.
echo Next steps:
echo   1. cd %TARGET_DIR%
echo   2. verify_setup.bat
echo   3. smoke_test.bat
echo.
goto :END

:HELP
echo.
echo ============================================================================
echo Help - Where to Install Test Scripts
echo ============================================================================
echo.
echo Recommended project structure:
echo.
echo YourProject\
echo   src\
echo     Stm32.DfuUsb.Cli\
echo       bin\
echo         Debug\
echo           net48\
echo             dfu.exe
echo   test\
echo     cli\              ^<-- Put test scripts here
echo       find_cli.bat
echo       RUN_TESTS.bat
echo       smoke_test.bat
echo       (other scripts)
echo.
echo Steps:
echo   1. Navigate to your project root
echo   2. Create test\cli directory:  mkdir test\cli
echo   3. Copy all .bat and .md files to test\cli\
echo   4. Run: test\cli\verify_setup.bat
echo.
echo For alternative structures, see README_SETUP.md
echo.
goto :END

:END
echo.
pause
exit /b 0

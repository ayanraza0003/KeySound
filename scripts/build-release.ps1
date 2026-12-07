param(
    [string]$Version = "1.0.1"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root

function Invoke-Checked([scriptblock]$Command) {
    & $Command
    if ($LASTEXITCODE -ne 0) {
        throw "Command exited with code $LASTEXITCODE"
    }
}

try {
    Write-Host "Running tests..."
    Invoke-Checked { dotnet test KeySound.sln -c Release --verbosity minimal }

    Write-Host "Publishing self-contained win-x64 single-file executable..."
    Invoke-Checked { dotnet publish KeySound.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:Version=$Version -o publish\win-x64 }

    Write-Host "Creating portable zip..."
    Compress-Archive -Path "publish\win-x64\*" -DestinationPath "publish\KeySound-$Version-win-x64-portable.zip" -Force

    $iscc = "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
    if (Test-Path $iscc) {
        Write-Host "Compiling Windows installer with Inno Setup..."
        Invoke-Checked { & $iscc "/DAppVersion=$Version" "installer\KeySound.iss" }
    } else {
        Write-Warning "Inno Setup 6 (ISCC.exe) not found; skipped installer compilation."
    }

    Write-Host "Release artifacts ready under publish\."
}
finally {
    Pop-Location
}

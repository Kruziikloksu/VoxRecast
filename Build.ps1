$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    & .\PrepareAssets.ps1
    dotnet restore Desktop/VoxRecast.csproj --locked-mode
    if ($LASTEXITCODE) {throw 'Failed to restore NuGet dependencies'}
    dotnet build Desktop/VoxRecast.csproj -c Release --no-restore -v:minimal
    if ($LASTEXITCODE) {throw 'Failed to build VoxRecast'}

    $version=([xml](Get-Content Desktop/VoxRecast.csproj -Raw -Encoding UTF8)).Project.PropertyGroup.Version
    $app='dist/VoxRecast'
    $out='Desktop/bin/Release/net48'
    $archive="dist/VoxRecast-$version-win-x64.zip"
    New-Item -ItemType Directory -Force -Path $app,"$app/SenseVoice","$app/notices" | Out-Null
    $files=@(
        'VoxRecast.exe','VoxRecast.exe.config',
        'NAudio.WinForms.dll','NAudio.WinMM.dll','NAudio.Core.dll',
        'Microsoft.Win32.Registry.dll','System.Security.AccessControl.dll','System.Security.Principal.Windows.dll',
        'sherpa-onnx.dll','sherpa-onnx-c-api.dll','onnxruntime.dll'
    )
    foreach($file in $files) { Copy-Item -LiteralPath "$out/$file" -Destination $app -Force }
    Copy-Item -LiteralPath 'assets/model.int8.onnx','assets/tokens.txt' -Destination "$app/SenseVoice" -Force
    Get-ChildItem notices -File | Copy-Item -Destination "$app/notices" -Force
    Copy-Item -LiteralPath 'LICENSE','THIRD-PARTY.md','Desktop/使用说明.txt' -Destination $app -Force

    # Only archive known artifacts, even when users keep other files in dist.
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $target=Join-Path $PSScriptRoot $archive
    $stream=[IO.File]::Create($target)
    try {
        $zip=New-Object IO.Compression.ZipArchive($stream,[IO.Compression.ZipArchiveMode]::Create)
        try {
            $files+=@('LICENSE','THIRD-PARTY.md','使用说明.txt','SenseVoice/model.int8.onnx','SenseVoice/tokens.txt')
            $files+=@(Get-ChildItem notices -File | ForEach-Object {"notices/$($_.Name)"})
            foreach($name in $files) {
                $path=(Resolve-Path -LiteralPath "$app/$name").Path
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$path,$name,[IO.Compression.CompressionLevel]::Fastest)
            }
        } finally { $zip.Dispose() }
    } finally { $stream.Dispose() }
    $hash=(Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$target.sha256" -Encoding ascii -Value "$hash  $([IO.Path]::GetFileName($target))"
    Write-Host "Created $target"
} finally { Pop-Location }
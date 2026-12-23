$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Path assets -Force | Out-Null
    function Get-VoiceAsset([string]$Url,[string]$File,[string]$Hash) {
        if (!(Test-Path -LiteralPath $File -PathType Leaf)) {
            curl.exe -fsSL --retry 3 --max-time 600 "$Url" -o "$File.download"
            if ($LASTEXITCODE) { throw "Download failed: $Url" }
            if ((Get-FileHash -LiteralPath "$File.download").Hash -ne $Hash) { throw "Unexpected download: $File" }
            Move-Item -LiteralPath "$File.download" -Destination $File
        }
        if ((Get-FileHash -LiteralPath $File).Hash -ne $Hash) { throw "Unexpected file: $File" }
    }
    if (!(Test-Path 'assets\model.int8.onnx') -or !(Test-Path 'assets\tokens.txt')) {
        Get-VoiceAsset 'https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/sherpa-onnx-sense-voice-zh-en-ja-ko-yue-int8-2024-07-17.tar.bz2' 'assets\sense.tar.bz2' '7D1EFA2138A65B0B488DF37F8B89E3D91A60676E416F515B952358D83DFD347E'
        tar.exe -xf assets\sense.tar.bz2 -C assets --strip-components 1
        if ($LASTEXITCODE) {throw 'Cannot extract SenseVoice'}
    }
    if ((Get-FileHash 'assets\model.int8.onnx').Hash -ne 'C71F0CE00BEC95B07744E116345E33D8CBBE08CEF896382CF907BF4B51A2CD51' -or
        (Get-FileHash 'assets\tokens.txt').Hash -ne 'F449EB28DC567533D7FA59BE34E2ABCA8784F771850C78A47FB731A31429A1DC') {throw 'Check SenseVoice assets'}
    $feed='https://api.nuget.org/v3-flatcontainer'
    Get-VoiceAsset "$feed/org.k2fsa.sherpa.onnx/1.12.23/org.k2fsa.sherpa.onnx.1.12.23.nupkg" 'assets\org.k2fsa.sherpa.onnx.nupkg' '24BCD3DC91B6A442D32AB9951EE15A0EDBF76695FF0F209D3505FA481130D121'
    tar.exe -xf assets\org.k2fsa.sherpa.onnx.nupkg -C assets lib/net45/sherpa-onnx.dll
    if ($LASTEXITCODE) {throw 'Cannot extract sherpa-onnx'}

    # Avoid the all-features native NuGet binary. TTS uses the Windows API.
    New-Item -ItemType Directory -Path native-build -Force | Out-Null
    Get-VoiceAsset 'https://codeload.github.com/k2-fsa/sherpa-onnx/tar.gz/refs/tags/v1.12.23' 'native-build/sherpa.tar.gz' 'F7C7B0CC8A547B6B5653A67D206AB5963CCD509790C85B8939267685E3855A8E'
    $sourceDir='native-build/sherpa-onnx-1.12.23'
    $buildDir='native-build/vs'
    if (!(Test-Path "$sourceDir/CMakeLists.txt")) {
        tar.exe -xzf native-build/sherpa.tar.gz -C native-build
        if ($LASTEXITCODE) {throw 'Cannot extract sherpa-onnx source'}
    }
    # Do not let MSBuild import C# project properties into CMake compiler probes.
    Set-Content -LiteralPath 'native-build/Directory.Build.props' -Value '<Project />' -Encoding ascii
    Copy-Item -LiteralPath Native.targets -Destination native-build/Directory.Build.targets -Force
    $options=@(
        '-DCMAKE_Fortran_COMPILER=NOTFOUND', '-DBUILD_TESTING=OFF', '-DEIGEN_BUILD_DOC=OFF',
        '-DBUILD_SHARED_LIBS=ON', '-DSHERPA_ONNX_ENABLE_C_API=ON',
        '-DSHERPA_ONNX_ENABLE_TTS=OFF', '-DSHERPA_ONNX_ENABLE_SPEAKER_DIARIZATION=OFF',
        '-DSHERPA_ONNX_ENABLE_BINARY=OFF', '-DSHERPA_ONNX_BUILD_C_API_EXAMPLES=OFF',
        '-DSHERPA_ONNX_ENABLE_PORTAUDIO=OFF', '-DSHERPA_ONNX_ENABLE_WEBSOCKET=OFF',
        '-DSHERPA_ONNX_USE_PRE_INSTALLED_ONNXRUNTIME_IF_AVAILABLE=OFF'
    )
    cmake -S $sourceDir -B $buildDir -G 'Visual Studio 17 2022' -A x64 @options
    if ($LASTEXITCODE) {throw 'Cannot configure sherpa-onnx'}
    cmake --build $buildDir --config Release --target sherpa-onnx-c-api --parallel 6
    if ($LASTEXITCODE) {throw 'Cannot build sherpa-onnx'}
} finally { Pop-Location }

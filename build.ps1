$ErrorActionPreference = "Stop"
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Force .deps,dist/Homestead | Out-Null
    function Get-HomesteadReference($name,$url,$sha,$pattern) {
        $archive = ".deps/$name.zip"
        if (!(Test-Path -LiteralPath $archive)) {
            Invoke-WebRequest -Uri $url -OutFile $archive
        }
        if ((Get-FileHash -LiteralPath $archive).Hash -ne $sha) {
            throw "Unexpected archive hash for $name"
        }
        tar.exe -xf $archive -C .deps $pattern
        if ($LASTEXITCODE) { throw "Extraction failed for $name" }
    }
    Get-HomesteadReference 'pfhoenix.valheim.modprojectreferences' 'https://api.nuget.org/v3-flatcontainer/pfhoenix.valheim.modprojectreferences/1.0.26/pfhoenix.valheim.modprojectreferences.1.0.26.nupkg' '8372AD480EB304A7413446D3F3A7604AAB1EDF867D5FDF3A9CEF120714996EF5' 'lib/net46/*'
    Get-HomesteadReference 'bep-5.4.2360' 'https://thunderstore.io/package/download/denikson/BepInExPack_Valheim/5.4.2360/' '6BCA77B1016ACFE0FFAEBB6534C84B12AE8D12E5A96ABBF59EC6E4526204FC6F' 'BepInExPack_Valheim/BepInEx/core/*'
    dotnet build src -c Release
    if ($LASTEXITCODE) { throw "Plugin build failed" }
    dotnet run --project tests -c Release
    if ($LASTEXITCODE) { throw "Transfer checks failed" }
    $dll = 'src/bin/Release/net471/Homestead.dll'
    $version = [Reflection.AssemblyName]::GetAssemblyName((Resolve-Path $dll).Path).Version.ToString(3)
    if (!(Select-String -LiteralPath src/Plugin.cs -SimpleMatch ('[BepInPlugin(Id, "Homestead", "' + $version + '")]') -Quiet)) {
        throw "Plugin version must match the built assembly ($version)"
    }
    # Fail the release if a local debug path or source revision reappears.
    $bytes = [IO.File]::ReadAllBytes((Resolve-Path $dll).Path)
    foreach ($encoding in [Text.Encoding]::ASCII, [Text.Encoding]::Unicode) {
        $text = $encoding.GetString($bytes)
        if ($text.Contains($PSScriptRoot) -or $text -match '(?i)Homestead\.pdb|[0-9]+\.[0-9]+\.[0-9]+\+[0-9a-f]{40}') {
            throw 'Release DLL contains build-machine metadata.'
        }
    }
    $files = @($dll, 'LICENSE', 'THIRD-PARTY-NOTICES.md', 'README.md', 'CHANGELOG.md')
    Copy-Item -LiteralPath $files -Destination dist/Homestead/
    # Never ship stray files left in the output directory by an earlier build.
    $stream = [IO.File]::Create("$PSScriptRoot/dist/Homestead-$version.zip")
    $package = [IO.Compression.ZipArchive]::new($stream, 'Create')
    try {
        foreach ($source in $files) {
            $file = Split-Path -Leaf $source
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $package, "$PSScriptRoot/dist/Homestead/$file", "Homestead/$file") | Out-Null
        }
    } finally {
        $package.Dispose()
    }
} finally {
    Pop-Location
}

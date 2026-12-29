# Builds the two release assets in release\: the package, with a native EXE that needs no .NET runtime, and its checksum.
# Needs the .NET 8 SDK and the Visual Studio C++ build tools.
# Keep the ZIP name fixed. The installation guide uses the release tag to find the matching checksum.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot

# Keep the previous release intact if the documentation no longer matches the server.
dotnet run --project (Join-Path $root 'tests\RyzenPboStudio.Mcp.Tests') -- --check-docs $root
if ($LASTEXITCODE -ne 0) { throw 'Documentation checks failed' }

$release = Join-Path $root 'release'
$folder = Join-Path $release 'RyzenPboStudio-MCP'
if (Test-Path -LiteralPath $release) {
    if ((Get-Item -LiteralPath $release).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Refusing to replace a linked release folder.' }
    Remove-Item -LiteralPath $release -Recurse -Force
}

# The native linker step looks for vswhere.exe on the PATH.
$env:PATH += ";${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer"
dotnet publish (Join-Path $root 'src\RyzenPboStudio.Mcp') -c Release -r win-x64 `
    -p:DebugType=None -p:DebugSymbols=false -warnaserror -v q --nologo -o $folder
if ($LASTEXITCODE -ne 0) { throw 'Publishing failed' }

foreach ($item in 'skills', 'docs', 'README.md', 'README.zh-CN.md', 'LICENSE', 'THIRD-PARTY-NOTICES.txt') {
    Copy-Item (Join-Path $root $item) $folder -Recurse
}
$zip = Join-Path $release 'RyzenPboStudio-MCP_Windows_x86_64.zip'
Compress-Archive $folder $zip

$version = (Get-Item (Join-Path $folder 'RyzenPboStudio.Mcp.exe')).VersionInfo.ProductVersion
$sums = Join-Path $release "RyzenPboStudio-MCP_${version}_checksums.txt"
"{0}  {1}`n" -f (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower(), (Split-Path $zip -Leaf) | Set-Content $sums -Encoding ascii -NoNewline   # LF, for sha256sum -c
'{0}  {1:N1} MB' -f $zip, ((Get-Item $zip).Length / 1MB)

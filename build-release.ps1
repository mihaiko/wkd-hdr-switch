# Builds both release zips from the files in this folder:
#   fdd       small, needs the .NET Desktop Runtime on the PC
#   portable  full, with the latest .NET patch inside
#
# GitHub runs this for every version tag. On your own PC:
#   powershell -ExecutionPolicy Bypass -File build-release.ps1

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

[xml]$project = Get-Content src\WkdHdrSwitch.csproj -Raw
$version = $project.SelectSingleNode('//Version').InnerText
$target  = $project.SelectSingleNode('//TargetFramework').InnerText
$channel = $target -replace '^net(\d+\.\d+).*$', '$1'

[xml]$manifest = Get-Content src\app.manifest -Raw
$manifestVersion = $manifest.assembly.assemblyIdentity.version
if ($manifestVersion -ne "$version.0") {
    throw "The project is version $version, but src\app.manifest says $manifestVersion."
}

# Without this the portable zip gets the patch that came with the installed SDK,
# which can be missing security fixes.
$metadata = "https://builds.dotnet.microsoft.com/dotnet/release-metadata/$channel/releases.json"
$runtime  = (Invoke-RestMethod $metadata).'latest-runtime'
Write-Host "WKD HDR Switch $version, .NET $runtime"

function Build-Zip($flavour, $options) {
    # dotnet publish doesn't remove old files, so start empty.
    $folder = "publish\$flavour-$version"
    if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }

    # Several files instead of one EXE: antivirus tools flag a single file more often.
    dotnet publish src\WkdHdrSwitch.csproj -c Release -r win-x64 -p:PublishSingleFile=false $options -o $folder | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "Building the $flavour version failed." }

    $zip = "WKD-HDR-Switch-$version-$flavour.zip"
    Compress-Archive -Path "$folder\*" -DestinationPath $zip -Force
    "SHA256($flavour): $((Get-FileHash $zip -Algorithm SHA256).Hash)"
}

$checksums = @(
    Build-Zip 'fdd'      @('-p:SelfContained=false')
    Build-Zip 'portable' @('-p:SelfContained=true', '-p:PublishReadyToRun=true', "-p:RuntimeFrameworkVersion=$runtime")
)

# Make sure the portable zip really has that patch inside.
$config = Get-Content "publish\portable-$version\WkdHdrSwitch.runtimeconfig.json" -Raw | ConvertFrom-Json
foreach ($framework in $config.runtimeOptions.includedFrameworks) {
    if ($framework.version -ne $runtime) { throw "$($framework.name) is $($framework.version), not $runtime." }
}

$checksums | Set-Content publish\checksums.txt
$checksums

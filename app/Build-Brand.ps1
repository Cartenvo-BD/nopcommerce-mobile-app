<#
.SYNOPSIS
  Builds one store's app from its build manifest (A12): the same code for every store, with that store's name, app
  ID, colour, icon, store URL and link host.

.DESCRIPTION
  A brand is a folder with:
    manifest.json   nopapp.manifest/1, as the store's GET /app/v1/manifest returns it (admin page → Native App → The app)
    icon.png|svg    optional: the icon; -From downloads the one the admin page has
    firebase.json   optional: the Firebase app for this package (projectId, applicationId, apiKey, senderId, or the
                    google-services.json the Firebase console downloads); without
                    it the app has no push notifications
  The script turns the manifest into MSBuild properties (ApplicationTitle, ApplicationId, StoreHost, BrandColor,
  BrandIcon, BrandSplash, BrandStoreJson) and builds in bin\brand-<app id> and obj\brand-<app id>, so brands don't
  share build output. It also writes review-notes.md into the brand folder (A13), from app\review\.

.EXAMPLE
  .\app\Build-Brand.ps1 -Brand .\app\brands\northwind -From https://localhost:59596/
  Downloads the store's manifest and icon into the folder, then builds a debug APK.

.EXAMPLE
  $env:CARTENVO_KEY_PASS = '…'; .\app\Build-Brand.ps1 -Brand .\app\brands\shop -Configuration Release -KeyStore .\shop.keystore -KeyAlias shop -BuildNumber 7
  A signed Android App Bundle for Google Play.
#>
param(
    [Parameter(Mandatory)][string]$Brand,
    # The store (or its manifest URL): download manifest.json and the icon into the brand folder first.
    [string]$From,
    [ValidateSet('android', 'ios')][string]$Platform = 'android',
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug',
    [string]$DisplayVersion = '1.0',
    [int]$BuildNumber = 1,
    # Release on Android: the upload key. Its password is read from $env:CARTENVO_KEY_PASS (never on the command line).
    [string]$KeyStore,
    [string]$KeyAlias,
    # Release on Android: also a signed APK, for installing without Google Play (testers, a preview download).
    [switch]$Apk,
    # Debug only: install and start on the USB-connected phone.
    [switch]$Run
)
$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot 'Cartenvo.NativeApp.Mobile'
New-Item -ItemType Directory -Force $Brand | Out-Null
$Brand = (Resolve-Path $Brand).Path
$manifestFile = Join-Path $Brand 'manifest.json'

function Get-Store([string]$url, [string]$outFile) {
    # Development stores answer on localhost with the ASP.NET development certificate.
    $local = ([Uri]$url).Host -in 'localhost', '127.0.0.1'
    Invoke-WebRequest $url -OutFile $outFile -SkipCertificateCheck:$local -PassThru
}

if ($From) {
    $url = if ($From -match '/app/v1/manifest$') { $From } else { $From.TrimEnd('/') + '/app/v1/manifest' }
    Get-Store $url $manifestFile | Out-Null
    $m = Get-Content $manifestFile -Raw | ConvertFrom-Json
    # The store's icon replaces the folder's; without one the folder's icon (or the default) stays.
    if ($m.iconUrl) {
        Get-ChildItem $Brand -Filter 'icon.*' | Remove-Item
        $tmp = Join-Path $Brand 'icon.download'
        $response = Get-Store $m.iconUrl $tmp
        $ext = switch -Wildcard ("$($response.Headers['Content-Type'])") { 'image/png*' { 'png' } 'image/svg*' { 'svg' } default { throw "The icon must be PNG or SVG; the store sent $_ ($($m.iconUrl))." } }
        Move-Item $tmp (Join-Path $Brand "icon.$ext") -Force
    }
    "manifest saved from $url"
}

if (-not (Test-Path $manifestFile)) { throw "No manifest.json in $Brand. Pass -From <store URL> to download it." }
$m = Get-Content $manifestFile -Raw | ConvertFrom-Json
if ($m.schema -ne 'nopapp.manifest/1') { throw "manifest.json: schema '$($m.schema)' is not nopapp.manifest/1." }
$storeUrl = [Uri]$m.storeUrl
if (-not $storeUrl.IsAbsoluteUri) { throw "manifest.json: storeUrl '$($m.storeUrl)' is not an absolute URL." }
if (-not $m.appName) { throw 'manifest.json: appName is empty.' }
$appId = if ($Platform -eq 'android') { $m.android.package } else { $m.ios.bundleId }
if (-not $appId) {
    throw "manifest.json has no $Platform app ID. Fill in the $(if ($Platform -eq 'android') { 'Android package name' } else { 'iOS bundle ID' }) on the store's admin page (Native App → Store links open the app) and download it again."
}
$color = if ($m.color -match '^#[0-9A-Fa-f]{6}$') { $m.color } else { '#512BD4' }
$host_ = if ($m.storeHost) { $m.storeHost } else { $storeUrl.Host }

# Generated inputs, inside the brand's own obj folder. Forward slashes: the script also runs on Linux (GitHub Actions).
$obj = "obj/brand-$appId/"
$bin = "bin/brand-$appId/"
$work = Join-Path $project "${obj}brand"
New-Item -ItemType Directory -Force $work | Out-Null
Get-ChildItem $work | Remove-Item -Recurse -Force

$props = [ordered]@{
    ApplicationTitle = $m.appName
    ApplicationId = $appId
    ApplicationDisplayVersion = $DisplayVersion
    ApplicationVersion = $BuildNumber
    StoreHost = $host_
    BrandColor = $color
}
$icon = Get-ChildItem $Brand -File | Where-Object { $_.Name -in 'icon.png', 'icon.svg' } | Select-Object -First 1
if ($icon) {
    # Resource names: lower case letters, digits and underscores.
    Copy-Item $icon.FullName (Join-Path $work "appiconfg$($icon.Extension)")
    Copy-Item $icon.FullName (Join-Path $work "splash$($icon.Extension)")
    $props.BrandIcon = Join-Path $work "appiconfg$($icon.Extension)"
    $props.BrandSplash = Join-Path $work "splash$($icon.Extension)"
}
$store = [ordered]@{ storeUrl = $storeUrl.AbsoluteUri; color = $color }
# The header the top bar shows until the first screen brings the store's latest.
if ($m.header) { $store.header = $m.header }
$firebaseFile = Join-Path $Brand 'firebase.json'
if (Test-Path $firebaseFile) {
    $fb = Get-Content $firebaseFile -Raw | ConvertFrom-Json
    # Firebase's own google-services.json works too: take this package's Android app from it.
    if ($fb.project_info) {
        $client = @($fb.client) | Where-Object { $_.client_info.android_client_info.package_name -eq $appId } | Select-Object -First 1
        if (-not $client) { throw "firebase.json (google-services.json) has no Android app with the package name $appId. In the Firebase console add an Android app with that package name and download its google-services.json again." }
        $fb = [ordered]@{
            projectId = $fb.project_info.project_id
            applicationId = $client.client_info.mobilesdk_app_id
            apiKey = @($client.api_key)[0].current_key
            senderId = $fb.project_info.project_number
        }
    }
    $store.firebase = $fb
}
$props.BrandStoreJson = Join-Path $work 'store.json'
[IO.File]::WriteAllText($props.BrandStoreJson, ($store | ConvertTo-Json -Depth 5), [Text.UTF8Encoding]::new($false))

# The review notes for this store's submission (A13).
$template = Join-Path $PSScriptRoot 'review\App-Review-Notes.template.md'
if (Test-Path $template) {
    $notes = (Get-Content $template -Raw).
        Replace('{{AppName}}', $m.appName).
        Replace('{{StoreUrl}}', $storeUrl.AbsoluteUri).
        Replace('{{DeleteAccountUrl}}', "$($m.deleteAccountUrl)").
        Replace('{{AppId}}', $appId)
    [IO.File]::WriteAllText((Join-Path $Brand 'review-notes.md'), $notes, [Text.UTF8Encoding]::new($false))
}

# MSBuild reads ; and , in -p values as separators: escape them (and %) in names.
function Escape([string]$v) { $v.Replace('%', '%25').Replace(';', '%3B').Replace(',', '%2C') }
$tfm = "net10.0-$Platform"
$args_ = @(if ($Configuration -eq 'Release') { 'publish' } else { 'build' })
$args_ += '-f', $tfm, '-c', $Configuration, "-p:BaseIntermediateOutputPath=$obj", "-p:BaseOutputPath=$bin"
$props.GetEnumerator() | ForEach-Object { $args_ += "-p:$($_.Key)=$(Escape "$($_.Value)")" }
if ($Platform -eq 'android') {
    # Windows keeps JAVA_HOME in the machine environment; Linux and the GitHub runners have it (and ANDROID_HOME) set.
    if (-not $env:JAVA_HOME -and $IsWindows) { $env:JAVA_HOME = [Environment]::GetEnvironmentVariable('JAVA_HOME', 'Machine') }
    $sdk = @($env:ANDROID_HOME, $env:ANDROID_SDK_ROOT, $(if ($IsWindows) { Join-Path $env:LOCALAPPDATA 'Android/Sdk' })) |
        Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
    if ($sdk) { $args_ += "-p:AndroidSdkDirectory=$sdk" }
    if ($env:JAVA_HOME) { $args_ += "-p:JavaSdkDirectory=$env:JAVA_HOME" }
    if ($Configuration -eq 'Release') {
        $args_ += "-p:AndroidPackageFormats=$(if ($Apk) { 'aab%3Bapk' } else { 'aab' })"
        if ($KeyStore) {
            if (-not $env:CARTENVO_KEY_PASS) { throw 'Set $env:CARTENVO_KEY_PASS to the keystore password.' }
            $args_ += '-p:AndroidKeyStore=true', "-p:AndroidSigningKeyStore=$((Resolve-Path $KeyStore).Path)", "-p:AndroidSigningKeyAlias=$KeyAlias",
                '-p:AndroidSigningKeyPass=env:CARTENVO_KEY_PASS', '-p:AndroidSigningStorePass=env:CARTENVO_KEY_PASS'
        }
        else { Write-Warning 'No -KeyStore: the bundle is signed with the debug key, which Google Play refuses.' }
    }
}
if ($Run) {
    if ($Configuration -ne 'Debug') { throw '-Run builds Debug only.' }
    $args_ += '-t:Run'
}

"$($m.appName) ($appId) for $($storeUrl.AbsoluteUri), colour $color, icon $(if ($icon) { $icon.Name } else { 'default' })"
Push-Location $project
try {
    dotnet @args_
    if ($LASTEXITCODE) { throw "build failed ($LASTEXITCODE)" }
}
finally { Pop-Location }

# Debug: the signed APK. Release: the bundle (and the APK with -Apk), or the iOS archive.
$packages = Get-ChildItem (Join-Path $project "$bin$Configuration/$tfm") -Recurse -File -Include '*-Signed.apk', '*.aab', '*.ipa' -ErrorAction SilentlyContinue |
    Where-Object { $_.Extension -ne '.aab' -or $_.Name -like '*-Signed.aab' } |
    Group-Object Extension | ForEach-Object { $_.Group | Sort-Object LastWriteTime -Descending | Select-Object -First 1 }
if (-not $packages -and -not $Run) { throw "The build finished but no package was found under $(Join-Path $project "$bin$Configuration")." }
foreach ($p in $packages) {
    "package: $($p.FullName) ($([Math]::Round($p.Length / 1MB, 1)) MB)"
    # GitHub Actions: the next steps find the packages here (apk=…, aab=…, ipa=…).
    if ($env:GITHUB_OUTPUT) { "$($p.Extension.TrimStart('.'))=$($p.FullName)" | Add-Content $env:GITHUB_OUTPUT }
}

<# :
@echo off
rem Cift tikla: GitHub Releases'e son surumu (Windows exe, Linux paketi, Android apk) ekler.
powershell -NoProfile -ExecutionPolicy Bypass -Command "$s = Get-Content -LiteralPath '%~f0' -Raw -Encoding UTF8; Invoke-Expression $s"
echo.
pause
exit /b
#>

# flowchartmakerots: GitHub Releases'e surum ekler.
# Senin bilgisayarinda, senin GitHub anahtarinla calisir. Anahtar hicbir yere kaydedilmez, sadece GitHub'a gider.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue' # Windows PowerShell downloads very slowly while it draws a progress bar
[Console]::OutputEncoding = [Text.Encoding]::UTF8
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$owner = 'osmantugraseker35-lab'
$repo = 'flowchartmaker'
$raw = "https://raw.githubusercontent.com/$owner/$repo/main"
$api = "https://api.github.com/repos/$owner/$repo"
$files = @('flowchartmakerots.exe', 'flowchartmakerots-linux-x64.tar.gz', 'flowchartmakerots.apk')

function Say($text, $color = 'White') { Write-Host $text -ForegroundColor $color }

try {
    $version = (Invoke-RestMethod "$raw/update.json" -UseBasicParsing -UserAgent 'flowchartmakerots-release').Version
    $tag = "v$version"
    Say "flowchartmakerots $version Releases'e eklenecek." 'Cyan'
    Say ''
    Say '1) Acilan GitHub sayfasinda en altta yesil "Generate token" dugmesine bas.'
    Say '2) Cikan ghp_ ile baslayan anahtari kopyala, buraya yapistir (sag tik) ve Enter''a bas.'
    Say '   (Yazarken ekranda gorunmez, bu normal.)'
    Start-Process 'https://github.com/settings/tokens/new?scopes=repo&description=flowchartmakerots%20release'
    $secure = Read-Host 'Anahtar' -AsSecureString
    $token = [Runtime.InteropServices.Marshal]::PtrToStringAuto([Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure))
    if ([string]::IsNullOrWhiteSpace($token)) { throw 'Anahtar bos.' }
    $headers = @{ Authorization = "Bearer $($token.Trim())" }

    # dosyalari indir
    $dir = Join-Path $env:TEMP "flowchartmakerots-release-$version"
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    $sums = @()
    foreach ($f in $files) {
        Say "Indiriliyor: $f" 'Gray'
        $path = Join-Path $dir $f
        Invoke-WebRequest "$raw/$f" -OutFile $path -UseBasicParsing -UserAgent 'flowchartmakerots-release'
        $sums += ((Get-FileHash $path -Algorithm SHA256).Hash.ToLower() + '  ' + $f)
    }
    $sumFile = Join-Path $dir 'SHA256SUMS.txt'
    [IO.File]::WriteAllText($sumFile, ($sums -join "`n") + "`n")

    # surumu bul ya da olustur
    $release = $null
    try { $release = Invoke-RestMethod "$api/releases/tags/$tag" -Headers $headers -UseBasicParsing -UserAgent 'flowchartmakerots-release' } catch { $release = $null }
    if ($release -eq $null) {
        Say "Surum olusturuluyor: $tag" 'Gray'
        $notes = "flowchartmakerots $version`n`n- Windows: flowchartmakerots.exe (cift tikla, kurulum gerekmez)`n- Linux x64: flowchartmakerots-linux-x64.tar.gz (tar xzf, sonra ./flowchartmakerots)`n- Android: flowchartmakerots.apk (telefona indir, ac, yukle)`n`nSHA-256 degerleri SHA256SUMS.txt icinde."
        $body = @{ tag_name = $tag; target_commitish = 'main'; name = "flowchartmakerots $version"; body = $notes } | ConvertTo-Json
        $release = Invoke-RestMethod "$api/releases" -Method Post -Headers $headers -Body ([Text.Encoding]::UTF8.GetBytes($body)) -ContentType 'application/json; charset=utf-8' -UseBasicParsing -UserAgent 'flowchartmakerots-release'
    }

    # dosyalari yukle (ayni adda eski dosya varsa yenisiyle degistir)
    foreach ($path in @($files | ForEach-Object { Join-Path $dir $_ }) + $sumFile) {
        $name = Split-Path $path -Leaf
        foreach ($old in @($release.assets | Where-Object { $_.name -eq $name })) {
            Invoke-RestMethod "$api/releases/assets/$($old.id)" -Method Delete -Headers $headers -UseBasicParsing -UserAgent 'flowchartmakerots-release' | Out-Null
        }
        Say "Yukleniyor: $name" 'Gray'
        $url = "https://uploads.github.com/repos/$owner/$repo/releases/$($release.id)/assets?name=$([Uri]::EscapeDataString($name))"
        Invoke-RestMethod $url -Method Post -Headers $headers -InFile $path -ContentType 'application/octet-stream' -UseBasicParsing -UserAgent 'flowchartmakerots-release' | Out-Null
    }
    Remove-Item -Recurse -Force $dir -ErrorAction SilentlyContinue
    Say ''
    Say "Tamam! Releases'e eklendi: $($release.html_url)" 'Green'
    Say 'Istersen olusturdugun anahtari simdi silebilirsin: https://github.com/settings/tokens' 'Yellow'
    Start-Process $release.html_url
} catch {
    Say ''
    Say ('Olmadi: ' + $_.Exception.Message) 'Red'
    if ($_.Exception.Message -match '401|403') { Say 'Anahtar yanlis ya da "repo" izni yok. Yeniden calistir ve yeni anahtar olustur.' 'Yellow' }
}

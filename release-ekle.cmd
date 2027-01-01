<# :
@echo off
rem Cift tikla: main'deki surumu GitHub Actions'ta derletip Releases'e (Windows exe, Linux paketi, Android apk) ekletir.
powershell -NoProfile -ExecutionPolicy Bypass -Command "$s = Get-Content -LiteralPath '%~f0' -Raw -Encoding UTF8; Invoke-Expression $s"
echo.
pause
exit /b
#>

# flowchartmakerots: Release is akisini baslatir; paketleri derleyip Releases'e is akisi ekler.
# Senin bilgisayarinda, senin GitHub anahtarinla calisir. Anahtar hicbir yere kaydedilmez, sadece GitHub'a gider.
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$owner = 'osmantugraseker35-lab'
$repo = 'flowchartmaker'
$raw = "https://raw.githubusercontent.com/$owner/$repo/main"
$api = "https://api.github.com/repos/$owner/$repo"

function Say($text, $color = 'White') { Write-Host $text -ForegroundColor $color }

try {
    $source = Invoke-RestMethod "$raw/App.cs" -UseBasicParsing -UserAgent 'flowchartmakerots-release'
    if ($source -notmatch 'AssemblyVersion\("(\d+\.\d+\.\d+)') { throw 'App.cs icinde surum bulunamadi.' }
    $version = $Matches[1]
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

    # ayni surum varsa is akisi sonda hata verir, bastan dur
    $tags = Invoke-RestMethod "$api/git/matching-refs/tags/$tag" -Headers $headers -UseBasicParsing -UserAgent 'flowchartmakerots-release'
    if (@($tags | Where-Object { $_.ref -eq "refs/tags/$tag" }).Count -gt 0) { throw "$tag zaten yayinda. Once App.cs icindeki surumu yukselt." }

    $body = @{ ref = 'main'; inputs = @{ version = $version } } | ConvertTo-Json
    Invoke-RestMethod "$api/actions/workflows/release.yml/dispatches" -Method Post -Headers $headers -Body $body -ContentType 'application/json' -UseBasicParsing -UserAgent 'flowchartmakerots-release' | Out-Null
    Say ''
    Say "Tamam! $tag derleniyor, birkac dakika sonra Releases'te olur." 'Green'
    Say 'Istersen olusturdugun anahtari simdi silebilirsin: https://github.com/settings/tokens' 'Yellow'
    Start-Process "https://github.com/$owner/$repo/actions/workflows/release.yml"
} catch {
    Say ''
    Say ('Olmadi: ' + $_.Exception.Message) 'Red'
    if ($_.Exception.Message -match '401|403') { Say 'Anahtar yanlis ya da "repo" izni yok. Yeniden calistir ve yeni anahtar olustur.' 'Yellow' }
}

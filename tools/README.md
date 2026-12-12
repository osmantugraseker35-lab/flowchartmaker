# Test araçları

resize-check.cs dar ve geniş şekillerin sınırlarını, PNG ve SVG oluşturmayı doğrular.
stress-check.cs 600 şekil ve 599 bağlantının kaydedilmesini, yeniden açılmasını, 600 adımda çalıştırılmasını ve çizim süresini ölçer.

Eski audit, probe, shot ve snap dosyaları önceki sürümlerin test ve görsel yakalama araçlarıdır. Eski test araçlarının yalnızca kaynak kodu depodadır. Güncel uygulamayı ana README'deki derleme paketinden indir.

Yeni testler, proje kaynaklarıyla birlikte /main:Akis.ResizeCheck veya /main:Akis.Stress giriş noktası seçilerek derlenir.

## Doğrulama testleri

Windows üzerinde .NET 10 SDK ile depo kökünde `dotnet run --project tools/checks.csproj` komutunu çalıştır. Testler Flowgorithm ve draw.io aktarımını, başlangıç bağlantılarını, Türkçe mantıksal değerleri ve metin fonksiyonlarını denetler.

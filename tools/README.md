# Test araçları

resize-check.cs dar ve geniş şekillerin sınırlarını, PNG ve SVG oluşturmayı doğrular.
stress-check.cs 600 şekil ve 599 bağlantının kaydedilmesini, yeniden açılmasını, 600 adımda çalıştırılmasını ve çizim süresini ölçer.

Eski audit, probe, shot ve snap dosyaları önceki sürümlerin test ve görsel yakalama araçlarıdır. Eski test araçlarının yalnızca kaynak kodu depodadır. Güncel uygulamayı ana README'deki derleme paketinden indir.

Yeni testler, proje kaynaklarıyla birlikte /main:Akis.ResizeCheck veya /main:Akis.Stress giriş noktası seçilerek derlenir.

## Doğrulama testleri

Windows üzerinde .NET 10 SDK ile depo kökünde `dotnet run --project tools/checks.csproj` komutunu çalıştır. Testler Flowgorithm ve draw.io aktarımını, başlangıç bağlantılarını, Türkçe mantıksal değerleri ve metin fonksiyonlarını denetler.

Aynı komut 5 numaralı hata kaydının düzenleyici ve çalıştırma testlerini, ardından dört dosya biçiminin dönüşüm testini çalıştırır.

- `editor-check.cs` ok silmeyi, yeniden boyutlandırmayı, uzun etiketlerin çizim alanını ve 80 adımlık geri alma geçmişini denetler.
- `roundtrip-check.cs` sabit tohumla 1.550 sayısal örnek üretir. Mantıksal ifadeler, metinler ve çıktı kalıplarıyla birlikte 5.247 girdi dener. İlk çalıştırmada geçersiz olan 568 ifade dönüşüm karşılaştırmasına girmez. Geçerli girdilerin sırası ve sayısı, düzeltme öncesinde kaydedilen SHA-256 özetiyle doğrulanır.
- Geçerli 4.679 örneğin her biri `.akis`, `.json`, `.drawio` ve `.fprg` biçimlerine yazılır, okunur ve tekrar çalıştırılır. Her adımda son çıktı ilk çalıştırmayla aynı olmalıdır. Herhangi bir dışa aktarma, okuma ya da yeniden çalıştırma hatası testi durdurur. Bu test harici Flowgorithm uygulamasını çalıştırmaz.
- Ek test grubu, parantezli ifadeler ve tür dönüşümleri içeren 646 geçerli örneği de dört biçimde karşılaştırır. İki grupta toplam 21.300 aktarım denenir. Tek/çift sınır değerleri, `2^53 - 1` işlemi ve sonlu sayıların yuvarlanması ayrıca denetlenir.

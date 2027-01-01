# Test tools

English · [Türkçe](#test-araçları)

`resize-check.cs` verifies the bounds of narrow and wide shapes and PNG and SVG output.
`stress-check.cs` saves and reopens 600 shapes and 599 connections, runs them in 600 steps and measures drawing time.

The old audit, probe, shot and snap files are test and screen capture tools of earlier versions. Only the source of the old test tools is in the repository. Get the current app from the download in the main README.

New tests are compiled together with the project sources by choosing the `/main:Akis.ResizeCheck` or `/main:Akis.Stress` entry point.

## Verification tests

On Windows with the .NET 10 SDK run `dotnet run --project tools/checks.csproj` in the repository root. The tests check Flowgorithm and draw.io export, start connections, Turkish logical values and text functions.

`kdv-check.cs` (same command) compares `.kdv` export and import with a real Python 3 (`PYTHON` names the interpreter; without one the comparisons are skipped), and checks refused programs, limits and escaping. `KDV_SAMPLES` may name a folder of extra programs.

The same command runs the editor and execution tests of bug report 5, then the conversion test for four file formats.

- `editor-check.cs` checks arrow deletion, resizing, the drawing area of long labels and an 80-step undo history.
- `roundtrip-check.cs` generates 1,550 numeric samples with a fixed seed. Together with logical expressions, texts and output patterns it tries 5,247 inputs. The 568 expressions that are invalid on the first run do not enter the conversion comparison. The order and count of valid inputs are verified against a SHA-256 digest recorded before the fix.
- Each of the 4,679 valid samples is written to `.akis`, `.json`, `.drawio` and `.fprg`, read and run again. At every step the final output must equal that of the first run. Any export, read or re-run error stops the test. This test does not run the external Flowgorithm application.
- An extra group also compares 646 valid samples with parenthesised expressions and type conversions in four formats. The two groups try 21,300 transfers in total. Odd/even boundary values, `2^53 - 1` and rounding of finite numbers are checked separately.

---

# Test araçları

[English](#test-tools) · Türkçe

resize-check.cs dar ve geniş şekillerin sınırlarını, PNG ve SVG oluşturmayı doğrular.
stress-check.cs 600 şekil ve 599 bağlantının kaydedilmesini, yeniden açılmasını, 600 adımda çalıştırılmasını ve çizim süresini ölçer.

Eski audit, probe, shot ve snap dosyaları önceki sürümlerin test ve görsel yakalama araçlarıdır. Eski test araçlarının yalnızca kaynak kodu depodadır. Güncel uygulamayı ana README'deki derleme paketinden indir.

Yeni testler, proje kaynaklarıyla birlikte /main:Akis.ResizeCheck veya /main:Akis.Stress giriş noktası seçilerek derlenir.

## Doğrulama testleri

Windows üzerinde .NET 10 SDK ile depo kökünde `dotnet run --project tools/checks.csproj` komutunu çalıştır. Testler Flowgorithm ve draw.io aktarımını, başlangıç bağlantılarını, Türkçe mantıksal değerleri ve metin fonksiyonlarını denetler.

`kdv-check.cs` (aynı komut) `.kdv` dışa ve içe aktarmayı gerçek Python 3 ile karşılaştırır (`PYTHON` yorumlayıcıyı belirtir; yoksa karşılaştırmalar atlanır), reddedilen programları, sınırları ve kaçışları denetler. `KDV_SAMPLES` ek programların klasörünü gösterebilir.

Aynı komut 5 numaralı hata kaydının düzenleyici ve çalıştırma testlerini, ardından dört dosya biçiminin dönüşüm testini çalıştırır.

- `editor-check.cs` ok silmeyi, yeniden boyutlandırmayı, uzun etiketlerin çizim alanını ve 80 adımlık geri alma geçmişini denetler.
- `roundtrip-check.cs` sabit tohumla 1.550 sayısal örnek üretir. Mantıksal ifadeler, metinler ve çıktı kalıplarıyla birlikte 5.247 girdi dener. İlk çalıştırmada geçersiz olan 568 ifade dönüşüm karşılaştırmasına girmez. Geçerli girdilerin sırası ve sayısı, düzeltme öncesinde kaydedilen SHA-256 özetiyle doğrulanır.
- Geçerli 4.679 örneğin her biri `.akis`, `.json`, `.drawio` ve `.fprg` biçimlerine yazılır, okunur ve tekrar çalıştırılır. Her adımda son çıktı ilk çalıştırmayla aynı olmalıdır. Herhangi bir dışa aktarma, okuma ya da yeniden çalıştırma hatası testi durdurur. Bu test harici Flowgorithm uygulamasını çalıştırmaz.
- Ek test grubu, parantezli ifadeler ve tür dönüşümleri içeren 646 geçerli örneği de dört biçimde karşılaştırır. İki grupta toplam 21.300 aktarım denenir. Tek/çift sınır değerleri, `2^53 - 1` işlemi ve sonlu sayıların yuvarlanması ayrıca denetlenir.

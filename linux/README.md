# Linux sürümü

Şema motoru (`Engine.cs`, `VariableChecks.cs`), dosya biçimleri (`Formats.cs`, `Model.cs`) ve Başlangıç / Fonksiyon / Pencere hesapları (`LessonLogic.cs`) Windows ve Android sürümleriyle aynı kaynak dosyalardan derlenir. Arayüz [Avalonia](https://avaloniaui.net) ile yazıldı:

- `ChartCanvas.cs` şemayı çizer; sürükleyerek taşıma, boş yerde sürükleyerek kaydırma, tekerlekle yakınlaştırma, sağ tık menüsü.
- `Dialogs.cs` şekillerin düzenleme pencereleri. Başlangıç ve İşlem pencerelerinde değişken türü **Sayı**, **Metin** veya **Doğru / Yanlış** seçilebilir.
- `MainWindow.cs` araç çubuğu, dosya açma / kaydetme, PNG çıktısı ve adım adım çalıştırma.

Kısayollar: F5 çalıştır, F10 sonraki adım, Esc çık, Delete sil, L bağla, Ctrl+Z geri al, Ctrl+S kaydet, Ctrl+O aç, Ctrl+N yeni.

## Kurulum

`flowchartmakerots-linux-x64.tar.gz` dosyasını aç ve `./kur.sh` çalıştır. Kurmadan denemek için `./flowchartmakerots` yeterli. .NET kurulu olması gerekmez.

## Derleme

```
dotnet publish linux/flowchartmakerots.Linux.csproj -c Release -o dist
```

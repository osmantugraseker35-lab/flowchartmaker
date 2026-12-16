# Android sürümü

Şema motoru (`Engine.cs`, `VariableChecks.cs`), dosya biçimleri (`Formats.cs`, `Model.cs`) ve Başlangıç / Fonksiyon / Pencere hesapları (`LessonLogic.cs`) Windows sürümüyle aynı kaynak dosyalardan derlenir. Bu klasörde yalnızca telefon arayüzü vardır:

- `ChartView.cs` şemayı çizer; tek parmakla kaydırma, iki parmakla yakınlaştırma, seçili şekli sürükleme.
- `Dialogs.cs` şekillerin düzenleme pencereleri. Başlangıç ve İşlem pencerelerinde değişken türü **Sayı**, **Metin** veya **Doğru / Yanlış** seçilebilir.
- `MainActivity.cs` araç çubuğu, dosya açma / kaydetme ve adım adım çalıştırma.

## Derleme (Linux, Windows veya macOS)

```
dotnet workload install android
dotnet publish android/flowchartmakerots.Android.csproj -c Release -o dist
```

`dist/com.osmantugraseker.flowchartmakerots-Signed.apk` telefona kurulur. Bu imza hata ayıklama anahtarıyladır; Play Store için kendi anahtarınla imzala.

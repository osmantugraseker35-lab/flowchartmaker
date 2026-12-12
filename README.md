# flowchartmakerots

Windows için Türkçe akış şeması düzenleyicisi. Akış çiz, adım adım çalıştır ve sonucu test et.

## Windows x64 sürümünü indir

En güncel sürümü [GitHub Actions](https://github.com/osmantugraseker35-lab/flowchartmaker/actions/workflows/windows.yml) sayfasında son başarılı çalıştırmanın **flowchartmakerots-win-x64** paketinden indir. Ana dizindeki EXE de son sürümdür. EXE .NET çalışma zamanını içerir.

## Kullanım

- Şekiller panelinde Döngü, Fonksiyon ve Pencere var; yıldız ile favori seçebilirsin. Şekle çift tıklayıp **Ne yapsın?** menüsünü aç.
- **Dosya → Test senaryoları** gerçek çıktıyı beklenen sonuçla karşılaştırır.
- **Görünüm → Sorunları denetle** çalışmayı durduran hataları ve Bitiş'e ulaşmayan ya da hiç ulaşılamayan şekiller için uyarıları listeler.
- Ekran çıktısında yalnızca `=` işaretinden sonraki `{değişken}` içeren kısım hesaplanır: `Sonuç = {sayi} * 2` → `Sonuç = 14`. İşlem işaretinin önüne `\` yazılırsa hesaplanmaz, olduğu gibi gösterilir: `Tarih = {g}\/{a}\/{y}` → `Tarih = 10/12/2026`, `Tel = {k}\-{n}` → `Tel = 212-5551234`.
- Tuvali kaydırmak için boş alanda sol tuşla sürükle. Birden fazla şekil seçmek için **Ctrl** ile boş alanda sürükle.
- **Dosya → EXE olarak aktar** açık şemayı bağımsız Windows uygulaması olarak kaydeder.
- **Dosya → Şema aç / içe aktar** `.akis`, `.json`, `.drawio` (draw.io / diagrams.net) ve `.fprg` (Flowgorithm) dosyalarını açar. **Dosya** menüsündeki **JSON**, **draw.io** ve **Flowgorithm (.fprg) olarak aktar** komutları şemayı bu biçimlerde kaydeder.
- Flowgorithm dosyalarındaki tam sayı (Integer) ve mantıksal (Boolean) değişkenler, diziler, kullanıcı fonksiyonları, `for` / `while` / `do` döngüleri ve `sqrt`, `len`, `Size`, `Sgn`, `Arcsin`, `Arccos`, `Arctan`, `ToFixed` (çıktıda `ToFixed(3, 2)` → `3,00`), `ToInteger` / `ToReal` (metinden sayıya), `Char`, `ToString` gibi hazır fonksiyonlar çalışır. Kendini çağıran (özyinelemeli) fonksiyonlar desteklenmez.
- Flowgorithm'e aktarırken Flowgorithm'de olmayan `floor`, `ceiling`, `round`, `sign`, `exp`, `tekmi` / `ciftmi` onun fonksiyonlarıyla aynı sonucu verecek biçimde yazılır; `x <<= n` çarpmaya çevrilir. Flowgorithm'de bit işlemi olmadığından `>>=`, `&=`, `|=`, `^=` içeren şemalar aktarılmaz.

## Hatalar ve güvenilirlik

Hiçbir yazılımın hatasız olduğu garanti edilemez; bu proje de öyle. Normal kullanımda (ders, ödev, orta büyüklükte algoritma şemaları) hata çıkma ihtimalinin çok düşük olmasının nedenleri:

- **Sonuçlar Flowgorithm ile karşılaştırıldı.** Rastgele üretilen on binlerce şema hem bu uygulamada hem Flowgorithm'de çalıştırıldı. Sonuçlar aynı çıktı; tek fark, Flowgorithm'in hata verip durduğu yerlerde (sıfıra bölme, taşma) bu uygulamanın devam etmesi: `1/0` sonsuz (∞), `0/0` ise "tanımsız" olur.
- **Kaydet / aç döngüsü sınandı.** `.akis`, `.json`, `.drawio`, `.fprg` ve EXE olarak aktarıp geri açmak yirmi dört binden fazla rastgele şemada aynı sonucu verdi.
- **Bozuk girdi çökertmez.** Rastgele bozulmuş dosyalar ve aşırı derin ifadeler (altmış bin deneme) programı çökertmedi; Türkçe bir hata mesajı gösterilir. Kayıt önce geçici dosyaya yazıldığı için kayıt sırasında kesinti olsa da eski dosya bozulmaz.
- **Sayılar Flowgorithm gibi hesaplanır:** 15 anlamlı basamak, metin/sayı karışımında açık hata.

Bilinen küçük farklar (hata değil, bilinçli tercih):

- Sayılar ekranda Türkçe biçimiyle, virgülle yazılır (`2,5`).
- Metinler `<` / `>` ile Türk alfabesine göre sıralanır; Flowgorithm İngilizce sırayı kullanır.
- `ToInteger(5+3)` hata vermez, `8` döner.

Bu testlerin kodu bu depoda yoktur; geliştirme makinesinde çalıştırıldı. Binlerce şekilli çok büyük şemalarda hız ölçülmedi, bu durumlarda en kötü ihtimalle yavaşlama beklenir. Bir hata bulursan [Issues](https://github.com/osmantugraseker35-lab/flowchartmaker/issues) bölümünden bildirebilirsin.

## Kaynaktan derleme

Windows'ta .NET 10 SDK ile:

```powershell
dotnet publish flowchartmakerots.csproj -c Release
```

Çıktı: `bin/Release/net10.0-windows/win-x64/publish/flowchartmakerots.exe`.

## Lisans

Bu sürüm [Chart Maker Osman Ücretsiz Dağıtım Lisansı](LICENSE) koşullarıyla yayımlanır. Uygulamayı ve değiştirdiğin sürümleri ücretsiz paylaşabilirsin. Satış, ücretli indirme ve ücretli paket içinde dağıtım yasaktır. Daha önce MIT ile yayımlanan sürümler kendi lisans koşullarını korur.

`work` klasöründeki eski `.akis` dosyaları geriye dönük uyumluluk örnekleridir.


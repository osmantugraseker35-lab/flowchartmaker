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

- **Sonuçlar gerçek Flowgorithm ile karşılaştırıldı.** Toplam **2.948** şema hem bu uygulamada hem Flowgorithm 4.5'te çalıştırıldı:
  - **2.600** rastgele üretilmiş şemanın **2.456**'sı birebir aynı sonucu verdi. Kalan **144** farkın tamamı Flowgorithm'in hata verip durduğu durumlar: **77** sıfıra bölme ve **67** üs almada taşma. Bu uygulama bu durumlarda durmaz: `1/0` sonsuz (∞), `0/0` ise "tanımsız" olur.
  - Elle yazılmış **348** özel durumun **339**'u aynı sonucu verdi. Kalan **9** farkın hepsi bilinen ve bilerek seçilmiş davranışlar: Türkçe alfabe sıralaması, Flowgorithm'in hata verdiği yerlerde sonsuz (∞) ya da "tanımsız" sonuç, `ToInteger(5+3)` gibi Flowgorithm'in reddettiği yazımlar ve Flowgorithm'e aktarılamayan ifadeler.
- **Flowgorithm'e aktarıp geri açma sınandı.** Rastgele üretilmiş **24.000** şema `.fprg` dosyasına aktarılıp geri açıldı; **24.000**'inde de sonuç değişmedi.
- **Bozuk girdi çökertmez.** Rastgele üretilmiş **300.000** ifadenin hiçbiri programı çökertmedi; geçersiz olanlarda Türkçe bir hata mesajı gösterildi. Kayıt önce geçici dosyaya yazıldığı için kayıt sırasında kesinti olsa da eski dosya bozulmaz.
- **Sayılar Flowgorithm gibi hesaplanır:** 15 anlamlı basamak, metin/sayı karışımında açık hata.

Toplam: **26.948** farklı şema ve **300.000** ifade.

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


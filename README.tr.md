# flowchartmakerots

Windows, Linux ve Android için akış şeması düzenleyicisi: akış çiz, adım adım çalıştır ve sonucu test et.

**[Windows için indir](https://github.com/osmantugraseker35-lab/flowchartmaker/releases/latest/download/flowchartmakerots.exe)** · [Bütün indirmeler](https://github.com/osmantugraseker35-lab/flowchartmaker/releases/latest)

[English](README.md) · Türkçe

![Adım adım çalışan bir akış şeması](docs/screenshot-tr.webp)

Güncel sürüm 3.4.5. İlk açılış dili İngilizce; Türkçe için **Language → Türkçe**, geri dönmek için **Dil → English** seç. Seçim saklanır; kayıtlı tercihlerin ve kendi yazdığın yazılar korunur.

## İndir

[Son sürümden](https://github.com/osmantugraseker35-lab/flowchartmaker/releases/latest) sistemine uygun dosyayı indir. Özetler aynı sayfadaki `SHA256SUMS.txt` içinde.

- [Windows x64](https://github.com/osmantugraseker35-lab/flowchartmaker/releases/latest/download/flowchartmakerots.exe): tek dosyadır, .NET çalışma zamanını içerir. Çalışmanı kaydet, eski uygulamayı kapat ve indirdiğin dosyayı aç.
- [Linux x64](https://github.com/osmantugraseker35-lab/flowchartmaker/releases/latest/download/flowchartmakerots-linux-x64.tar.gz): `tar xzf flowchartmakerots-linux-x64.tar.gz`, sonra `./flowchartmakerots`. Aynı şema motorunu ve dosya biçimlerini (.akis, .json, .drawio, .fprg, .kdv) kullanır. EXE, SVG dışa aktarma ve yazdırma yoktur.
- [Android 7+](https://github.com/osmantugraseker35-lab/flowchartmaker/releases/latest/download/flowchartmakerots.apk): dosyayı telefonda aç; "bilinmeyen kaynaklardan yükleme" izni istenirse ver. Her derleme geçici anahtarla imzalandığı için eski uygulamayı kaldırıp kur; önce şemalarını kaydet. Şekle uzun basınca menü açılır, iki parmakla yakınlaştırılır.

Depo kökündeki dosyalar ve `update.json` son sürümün kopyasıdır; Windows'taki "Güncellemeleri kontrol et" düğmesi bunları okur.

## 3.4.5 sürümü

Şemalar Python (`.kdv`) olarak dışa aktarılabiliyor, küçük Python programları şema olarak açılabiliyor.

## Python (.kdv)

`.kdv` dosyası düz Python kaynak kodudur (UTF-8, LF). Bu, Türkçe Python editörü [Kodevi](https://github.com/Umvtt/kodevi)'nin dosya biçimidir. Kodevi ayrı ve başkasına ait bir programdır; flowchartmakerots yalnızca aynı tür dosyayı okuyup yazar, `.kdv` uzantısını Windows'a kaydetmez.

**Dosya ▾ → Python (.kdv) olarak aktar** şemayı Python 3 kodu olarak yazar. **Aç**, `.kdv` ve `.py` okur. Dosya açılırken içindeki hiçbir şey çalıştırılmaz.

İki yönde çevrilenler: input (tek başına ya da `int`, `float`, `str` içinde), `sep` ve `end` ile `print`, biçimsiz f-metinleri, atama ve `+=` `-=` `*=` `/=` `//=` `%=` `**=`, `if` / `elif` / `else`, `while`, `for x in range(...)`, yorum ve `pass`. Dışa aktarılan kodun başında, girdi ve çıktı uygulamadaki gibi davransın diye birkaç kısa yardımcı fonksiyon bulunabilir.

Çevrilmeyenler: fonksiyon, sınıf, liste, sözlük, dizin, yöntem çağrısı, `import`, `try`, `break`, `continue`, `return`, diziler, fonksiyon şekilleri ve `if` / `while` yapısına sığmayan akış. Uygulama hangi satırın ya da şeklin engel olduğunu söyler.

Sonuç farklı olacağı için reddedilenler: `True` / `False` yazdırmak, metinle sayıyı karıştırmak, metinleri `<` / `>` ile sıralamak, `round`, hem metin hem sayı tutan değişken ve programın herhangi bir yerinde ondalık olan değişkende `//`.

Kalan farklar: uygulama 15 basamak tutar ve ondalığı virgülle yazar (`2,5`; `3.0` için `3`), elle yazılmış bir `.py` ise `2.5` ve `3.0` basar. Tam sayılar 2^53'e kadar kesindir. `len` bir emojiyi 2 sayar. Sıfıra bölme Python'u durdurur, şemada `∞` görünür. Otomatik türlü girdiye metin yazılıp sayıyla toplanırsa uygulama birleştirir, Python hata verir.

## 3.4.4 sürümü

Üst çubuğa **Koyu tema** / **Açık tema** düğmesi geldi. İlk açılışta sistem ayarı kullanılır, seçimin saklanır. Dışa aktarılan resimler ve yazdırma açık renkli kalır.

## 3.4.2 sürümü

- Dil değişince şema da değişir: örnek şemanın yazıları (Bir sayı gir / Enter a number …), Başlangıç / Start, Bitiş / End ve karar okları (Evet / Yes, Hayır / No) seçilen dilde yazılır. Kendi yazdığın yazılar olduğu gibi kalır.
- Android sürümü (APK).

## 3.4.1 sürümü

- İngilizce seçildiğinde kalan Türkçe yazılar düzeltildi: kutu içi ipuçları (Ör. a), Evet / Hayır / İptal soruları, test raporu, hata satırları, ilk örnek şema.
- Karar okları İngilizcede Yes / No olarak etiketlenir (Evet / Hayır da çalışır).
- Örnek şemanın adı (Tek mi, çift mi?) kaydederken dosya adını bozmuyor.

## 3.4.0 sürümü

- Üst çubukta **Dil ▾** düğmesi: arayüz Türkçe ya da English. Seçim bir sonraki açılışta da kalır.
- Menüler, düğmeler, düzenleme pencereleri, çalıştırıcı, sorun listesi ve hata mesajları seçilen dilde gösterilir. Şekillerin üzerindeki yazılar ve değişken adları olduğu gibi kalır.
- Linux x64 sürümü (aynı şema motoru ve dosya biçimleri).

## 3.3.0 sürümü

- **Elle giriş** ve **Girdi** şekillerinde **Giriş türü** listesi yerine **Değer** kutusu var. Değişken adına `a`, değere `5` ya da `asd` yaz: sayıysa sayı, değilse metin olarak kaydedilir ve çalışırken sorulmaz.
- Değer kutusunu boş bırakırsan değer çalışırken sorulur. Ne yazarsan kabul edilir: `42` sayı, `Ali` metin olur.
- **Başlangıç** şeklindeki **+ Ekle** bölümünde tür seçmek gerekmez. Ad ve değer yeterli: `a` = `5` sayı, `ad` = `asd` metin olur.
- Değişken adı harfle başlamalı. `31312sad` gibi rakamla başlayan bir ad yazınca pencere `a31312sad` gibi bir ad önerir.
- Flowgorithm'e aktarırken yazılan değer bir atama olarak kaydedilir.

## 3.2.1 sürümü

- **Başlangıç** şeklinde değişken adını, türünü ve ilk değerini girip **+ Ekle** düğmesine basabilirsin.
- **İşlem** penceresinde iki sayı veya değişken seçip sonucu yeni bir değişkene yazabilirsin. Örneğin `en = 5` ve `boy = 3` için `alan = en * boy` işlemi 15 verir.
- **Görünüm → Sorunları denetle** tanımsız değişkeni ve kullanıldığı şekli gösterir. Yalnızca `ben` tanımlıysa `en` ayrı bir ad olarak değerlendirilir.
- **Güncellemeleri kontrol et** yeni sürümü indirmeden önce onay ister ve indirilen dosyanın SHA-256 özetini doğrular.

## 3.1.2 sürümü

- `2^53 - 1` işlemi artık `9007199254740991` sonucunu verir. Çok büyük sonlu sayılar yuvarlama sırasında sonsuza dönüşmez.
- Parantezli mantıksal değerler ve `ToFixed` ifadeleri için 646 ek örnek dört dosya biçiminde sınandı. `.fprg` ile yapılan ilk denemede bulunan 17 çıktı farkı düzeltildi.
- İki test grubunda her biçim için 5.325 deneme yapıldı. Toplam 21.300 karşılaştırmada son çıktı değişmedi ve yeniden çalıştırma hatası görülmedi.

## 3.1.1 sürümü

- Çift/tek örneğinde ve **Tam sayı iste** adımında −9.007.199.254.740.991 ile 9.007.199.254.740.991 arasındaki tam sayıları binlik ayırıcı olmadan girebilirsin. Örneğin `9007199254740991` için sonuç **Tek** olur. Aralık dışındaki ve kesirli girdiler açıklamalı uyarı verir.
- Flowgorithm dosyalarında metin birleştirme, tırnaklar, mantıksal değerler, iç içe bildirimler ve dizi boyutları düzeltildi.
- Yeni bir ok çizdikten sonra Delete tuşu yalnızca oku siler. Uzun ok etiketleri PNG ve SVG çıktısına sığar. Boyutlandırma ve geri alma sorunları giderildi.
- [5 numaralı hata kaydındaki](https://github.com/osmantugraseker35-lab/flowchartmaker/issues/5) 4.679 örnek dört biçimde yeniden sınandı. `.fprg` için son çıktısı değişen 168 örnek ve yeniden çalıştırmada hata veren 67 örnek düzeldi. 18.716 karşılaştırmada çıktı farkı veya yeni çalışma hatası görülmedi. Bu test her dosyayı tekrar flowchartmakerots içinde çalıştırıp son çıktıyı karşılaştırır. [Testleri çalıştırma](tools/README.md)

## Kullanım

1. Örneği aç, **Çalıştır** ya da **Adım**'ı seç. Bir sayı gir ve kararın hangi kola gittiğine bak. Windows'ta F5 çalıştırır, F10 adımlar.
2. **Şekiller**'den şekil ekle, çift tıklayıp ne yapacağını yaz. Şekilleri sırayla bağla, karar oklarını Evet ve Hayır diye etiketle.

- Şekiller panelinde Döngü, Fonksiyon ve Pencere var; yıldız ile favori seçebilirsin. Şekle çift tıklayıp **Ne yapsın?** menüsünü aç.
- **Dosya → Test senaryoları** gerçek çıktıyı beklenen sonuçla karşılaştırır.
- **Görünüm → Sorunları denetle** çalışmayı durduran hataları ve Bitiş'e ulaşmayan ya da hiç ulaşılamayan şekiller için uyarıları listeler.
- Ekran çıktısında yalnızca `=` işaretinden sonraki `{değişken}` içeren kısım hesaplanır: `Sonuç = {sayi} * 2` → `Sonuç = 14`. İşlem işaretinin önüne `\` yazılırsa hesaplanmaz, olduğu gibi gösterilir: `Tarih = {g}\/{a}\/{y}` → `Tarih = 10/12/2026`, `Tel = {k}\-{n}` → `Tel = 212-5551234`.
- Tuvali kaydırmak için boş alanda sol tuşla sürükle. Birden fazla şekil seçmek için **Ctrl** ile boş alanda sürükle. Dışa aktarmadan önce `.akis` biçiminde kaydet.
- **Dosya → EXE olarak aktar** açık şemayı bağımsız Windows uygulaması olarak kaydeder.
- **Dosya → Şema aç / içe aktar** `.akis`, `.json`, `.drawio` (draw.io / diagrams.net) ve `.fprg` (Flowgorithm) dosyalarını açar. **Dosya** menüsündeki **JSON**, **draw.io** ve **Flowgorithm (.fprg) olarak aktar** komutları şemayı bu biçimlerde kaydeder.
- Flowgorithm dosyalarındaki tam sayı (Integer) ve mantıksal (Boolean) değişkenler, diziler, kullanıcı fonksiyonları, `for` / `while` / `do` döngüleri ve `sqrt`, `len`, `Size`, `Sgn`, `Arcsin`, `Arccos`, `Arctan`, `ToFixed` (çıktıda `ToFixed(3, 2)` → `3,00`), `ToInteger` / `ToReal` (metinden sayıya), `Char`, `ToString` gibi hazır fonksiyonlar çalışır. Kendini çağıran (özyinelemeli) fonksiyonlar desteklenmez.
- Flowgorithm'e aktarırken Flowgorithm'de olmayan `floor`, `ceiling`, `round`, `sign`, `exp`, `tekmi` / `ciftmi` onun fonksiyonlarıyla aynı sonucu verecek biçimde yazılır; `x <<= n` çarpmaya çevrilir. Flowgorithm'de bit işlemi olmadığından `>>=`, `&=`, `|=`, `^=` içeren şemalar aktarılmaz.

## Önceki sürümlerin testleri

Hiçbir yazılımın hatasız olduğu garanti edilemez; bu proje de öyle. Normal kullanımda (ders, ödev, orta büyüklükte algoritma şemaları) hata çıkma ihtimalinin çok düşük olmasının nedenleri:

- **Sonuçlar gerçek Flowgorithm ile karşılaştırıldı.** Toplam **2.948** şema hem bu uygulamada hem Flowgorithm 4.5'te çalıştırıldı:
  - **2.600** rastgele üretilmiş şemanın **2.456**'sı birebir aynı sonucu verdi. Kalan **144** farkın tamamı Flowgorithm'in hata verip durduğu durumlar: **77** sıfıra bölme ve **67** üs almada taşma. Bu uygulama bu durumlarda durmaz: `1/0` sonsuz (∞), `0/0` ise "tanımsız" olur.
  - Elle yazılmış **348** özel durumun **339**'u aynı sonucu verdi. Kalan **9** farkın hepsi bilinen ve bilerek seçilmiş davranışlar: Türkçe alfabe sıralaması, Flowgorithm'in hata verdiği yerlerde sonsuz (∞) ya da "tanımsız" sonuç, `ToInteger(5+3)` gibi Flowgorithm'in reddettiği yazımlar ve Flowgorithm'e aktarılamayan ifadeler.
- **İnsanların yazdığı gerçek şemalarla denendi.** GitHub'da **592** depo tarandı ve **1.529** farklı Flowgorithm dosyası bulundu. Bunlardan döngü, koşul, fonksiyon, dizi ve iç içe derinliğe göre **en zor 500**'ü seçildi; bu 500'ün **166**'sı Flowgorithm 4.5 ile yan yana çalıştırıldı (her girdiye `5` verildi).
  - **130**'unda sonuç Flowgorithm ile aynıydı. Bunların 19'u, girdi hep `5` olduğu için iki programda da bitmeyen menü ya da oyun programları.
  - **12**'sinde yalnızca Flowgorithm hata verdi; hatalar dosyanın kendisinde (tanımlanmamış değişken, sıfıra bölme gibi).
  - **5**'i kendini çağıran (özyinelemeli) fonksiyon kullandığı için açık bir mesajla reddedildi; bu uygulama özyinelemeyi desteklemez.
  - Kalan farkların hiçbiri yeni bir hata değil: Türkçe sıralama farkı, rastgele sayı, desteklenmeyen `EOF()`, Flowgorithm'in kendisinin okuyamadığı bir dosya. Bulunan tek gerçek hata (ifadenin içinde satır sonu olan dosyalar) düzeltildi.
  - Ayrıca bulunan **5** draw.io dosyasının 3'ü açılıp çalıştı. 2'si birden fazla başlangıç şekli içerdiği için açık bir mesajla durdu.
- **Dosyaya kaydedip geri açma sınandı.** Rastgele üretilmiş **24.000** şema dört biçimin her birine (`.akis`, `.json`, `.drawio`, `.fprg`) kaydedilip geri açıldı. Toplam **96.000** denemenin hiçbirinde sonuç değişmedi.
- **Bozuk girdi çökertmez.** Rastgele üretilmiş **300.000** ifadenin hiçbiri programı çökertmedi; geçersiz olanlarda Türkçe bir hata mesajı gösterildi. Kayıt önce geçici dosyaya yazıldığı için kayıt sırasında kesinti olsa da eski dosya bozulmaz.
- Ondalıklı işlemlerde 15 anlamlı basamak kullanılır. 3.1.1 sürümü güvenli aralıktaki tam sayıların son basamağını da korur.

Toplam: **27.119** farklı şema (bunların **171**'i GitHub'dan gerçek dosya) ve **300.000** ifade.

Bilinen küçük farklar (hata değil, bilinçli tercih):

- Sayılar ekranda Türkçe biçimiyle, virgülle yazılır (`2,5`).
- Metinler `<` / `>` ile Türk alfabesine göre sıralanır; Flowgorithm İngilizce sırayı kullanır.
- `ToInteger(5+3)` hata vermez, `8` döner.

Bu testlerin kodu bu depoda yoktur; geliştirme makinesinde çalıştırıldı. Binlerce şekilli çok büyük şemalarda hız ölçülmedi, bu durumlarda en kötü ihtimalle yavaşlama beklenir. Bir hata bulursan [Issues](https://github.com/osmantugraseker35-lab/flowchartmaker/issues) bölümünden bildirebilirsin.

## b2410a1 sürümünün ek denetimi

`main` dalındaki `b2410a1` sürümü ayrıca temiz bir çalışma kopyasında denetlendi.

- Ana proje .NET 10 ile derlendi: **0 hata**. CA1416 uyarıları Windows Forms ve GDI+ API'lerinin Windows'a özel olmasından kaynaklanır.
- `tools/validation-check.cs` denetimi başarıyla tamamlandı: **39/39 kontrol**.
- GitHub örnekleri, önceki GitHub örnek arşivi ve yerel gerçek örnek klasörleri birlikte tarandı. **826 dosya** bulundu; boş ve aynı içerikli dosyalar çıkarılınca **818 benzersiz dosya** kaldı.
- Bu toplu koşuda sonuçlar şöyle sınıflandırıldı: **671 PASS**, **56 INFINITE_OR_LIMIT**, **54 LOAD_ERROR**, **37 STEP_ERROR**.
- Çalıştırma girdileri dosya dışından istenince sayılar için `5`, Boolean değerler için `true`, metinler için `test` kullanıldı.
- `INFINITE_OR_LIMIT`, 100.000 adımda bitmeyen veya verilen girdinin çıkış koşulunu sağlamadığı akışları gösterir. Bu kayıtlar otomatik olarak uygulama hatası sayılmadı; kaynak dosya ve algoritma ayrıca incelenmelidir.
- Desteklenmeyen Flowgorithm adımları (`breakpoint`, dosya I/O adımları ve benzeri) sessizce yok sayılmıyor; açık hata olarak raporlanıyor.
- Standalone kullanıcı fonksiyon çağrıları (`Helper()`) içe aktarımda iki kez işlenmiyor; fonksiyon gövdesi bir kez genişletiliyor.
- Sıkıştırılmış draw.io çizimleri açıldıktan sonra da XML derinliği denetleniyor; aşırı derin içerikler reddediliyor.
- Çok uzaklaştırılmış görünümde okların ekranı çapraz keserek şekillerden kopuk görünmesi ayrıca bildirilen görsel hata olarak kayıt altına alındı.
- Gerçek Flowgorithm 4.5 yürütücüsüyle tam otomatik çıktı karşılaştırması için reflection tabanlı bir deneme yapıldı. Flowgorithm'in GUI yürütme katmanı toplu sürücüden kararlı sonuç vermediği için bu karşılaştırma tamamlanmış test sonucu olarak sayılmıyor.

## Kaynaktan derleme

Windows'ta .NET 10 SDK ile:

```powershell
dotnet publish flowchartmakerots.csproj -c Release
```

Çıktı: `bin/Release/net10.0-windows/win-x64/publish/flowchartmakerots.exe`.

Linux'ta .NET 10 SDK ile:

```bash
dotnet publish linux/flowchartmakerots-linux.csproj -c Release -r linux-x64 -o dist
```

Android için ayrıca Android iş yükü, JDK 21 ve Android SDK gerekir:

```bash
dotnet publish android/flowchartmakerots-android.csproj -c Release -f net10.0-android -o dist
```

Windows denetimleri `dotnet run --project tools/checks.csproj -c Release`, Linux arayüz denetimleri `dotnet run --project tools/linux-ui-check/linux-ui-check.csproj -c Release` ile çalışır.

## Lisans

Bu sürüm [Chart Maker Osman Ücretsiz Dağıtım Lisansı](LICENSE) koşullarıyla yayımlanır. Uygulamayı ve değiştirdiğin sürümleri ücretsiz paylaşabilirsin. Satış, ücretli indirme ve ücretli paket içinde dağıtım yasaktır. Daha önce MIT ile yayımlanan sürümler kendi lisans koşullarını korur.

`work` klasöründeki eski `.akis` dosyaları geriye dönük uyumluluk örnekleridir.

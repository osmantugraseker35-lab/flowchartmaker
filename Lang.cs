using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Akis {
// The interface language: Turkish (the text written in the code) or English. T() gives the English text of a Turkish one
// while English is chosen: an exact entry, a pattern for text with numbers or names in it, or known pieces of a longer message.
// Chart content (shape labels, rules, variable names) is never passed here, so it stays as the person wrote it.
static class Lang {
    public static bool English { get; private set; } = true;
    public static event Action Changed;
    static readonly string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "flowchartmakerots", "language.txt");

    public static void Load() {
        try { if (File.Exists(file)) English = File.ReadAllText(file).Trim() != "tr"; } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
    public static void Set(bool english) {
        if (English == english) return;
        English = english;
        try { Directory.CreateDirectory(Path.GetDirectoryName(file)); File.WriteAllText(file, english ? "en" : "tr"); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        Changed?.Invoke();
    }
    // Text chosen in code where a sentence is built from parts.
    public static string Pick(string turkish, string english) => English ? english : turkish;

    public static string T(string s) {
        if (!English || string.IsNullOrEmpty(s)) return s;
        return Translate(s);
    }
    // Always the English text, whatever the language: for tests and for building the tables.
    public static string Translate(string s) {
        if (string.IsNullOrEmpty(s)) return s;
        if (Exact.TryGetValue(s, out var e)) return e;
        foreach (var (pattern, replacement) in Patterns) { var m = pattern.Match(s); if (m.Success) return m.Result(replacement); }
        if (s.Contains('\n')) {
            string[] lines = s.Replace("\r\n", "\n").Split('\n');
            string joined = string.Join(s.Contains("\r\n") ? "\r\n" : "\n", lines.Select(Translate));
            return joined;
        }
        // "Hata: …", "Beklenen: …": the head is translated and the rest again, as a text of its own
        foreach (var (tr, en) in Heads) if (s.StartsWith(tr, StringComparison.Ordinal) && s.Length > tr.Length) return en + Translate(s.Substring(tr.Length));
        // "Karar → Evet" in the run's trace: the arrow taken
        foreach (var (tr, en) in Tails) if (s.EndsWith(tr, StringComparison.Ordinal) && s.Length > tr.Length) return Translate(s.Substring(0, s.Length - tr.Length)) + en;
        // "Girdi / Çıktı · Bir sayı gir: Geçerli bir sayı gir.": a known message after the last ": "
        int colon = s.LastIndexOf(": ", StringComparison.Ordinal);
        if (colon > 0 && Exact.TryGetValue(s.Substring(colon + 2), out var tail)) return Translate(s.Substring(0, colon + 2)) + tail;
        string t = s;
        foreach (var (tr, en) in Pieces) if (t.Contains(tr)) t = t.Replace(tr, en);
        return t;
    }

    static readonly (string, string)[] Heads = {
        ("Hata: ", "Error: "), ("HATA: ", "ERROR: "), ("Beklenen: ", "Expected: "), ("Gerçek: ", "Actual: "), ("Bir girdi daha gerekli: ", "One more input is needed: "),
    };
    static readonly (string, string)[] Tails = {
        (" → Evet", " → Yes"), (" → Hayır", " → No"), (" → Hayir", " → No"),
    };

    static readonly Dictionary<string, string> Exact = new(StringComparer.Ordinal) {
        // editor
        ["Türkçe akış şeması düzenleyicisi"] = "Flowchart editor", ["Made by Osman Tuğra Şeker"] = "Made by Osman Tuğra Şeker",
        ["Güncellemeleri kontrol et"] = "Check for updates", ["GitHub üzerinden yeni sürüm ara"] = "Look for a new version on GitHub",
        ["Kontrol ediliyor…"] = "Checking…",
        ["▶  Çalıştır"] = "▶  Run", ["Şemayı çalıştır (F5)"] = "Run the chart (F5)", ["Adım adım"] = "Step", ["Birer adım ilerle (F10)"] = "Go one step at a time (F10)",
        ["Yeni şema   Ctrl+N"] = "New chart   Ctrl+N", ["Şema aç / içe aktar…   Ctrl+O"] = "Open / import chart…   Ctrl+O", ["Kaydet   Ctrl+S"] = "Save   Ctrl+S",
        ["Yeni şema"] = "New chart", ["Şema aç / içe aktar…"] = "Open / import chart…",
        ["Farklı kaydet…"] = "Save as…", ["Test senaryoları…"] = "Test scenarios…", ["PNG olarak aktar…"] = "Export as PNG…", ["SVG olarak aktar…"] = "Export as SVG…",
        ["EXE olarak aktar…"] = "Export as EXE…", ["JSON olarak aktar…"] = "Export as JSON…", ["draw.io olarak aktar…"] = "Export as draw.io…",
        ["Flowgorithm (.fprg) olarak aktar…"] = "Export as Flowgorithm (.fprg)…", ["Python (.kdv) olarak aktar…"] = "Export as Python (.kdv)…", ["Yazdır…   Ctrl+P"] = "Print…   Ctrl+P", ["Çıkış"] = "Exit",
        ["Dosya ▾"] = "File ▾", ["Dosya işlemleri"] = "File actions", ["Kaydet"] = "Save", ["Şemayı kaydet (Ctrl+S)"] = "Save the chart (Ctrl+S)",
        ["Dil ▾"] = "Language ▾", ["Arayüz dili"] = "Interface language",
        ["Koyu tema"] = "Dark theme", ["Açık tema"] = "Light theme", ["Açık ya da koyu görünüm"] = "Light or dark look",
        ["Şekiller"] = "Shapes", ["Şemaya ekle"] = "Add to the chart", ["Favorilere ekle veya çıkar"] = "Add to or remove from favorites",
        ["Bağlantılar"] = "Connections", ["Okla bağla"] = "Connect", ["Ok sil"] = "Delete arrow",
        ["İlk şekle, sonra hedef şekle tıkla (B)"] = "Click the first shape, then the target shape (B)", ["Silmek istediğin oka veya şekle tıkla"] = "Click the arrow or shape to delete",
        ["Sola hizala"] = "Align left", ["Yatay orta"] = "Center horizontally", ["Sağa hizala"] = "Align right", ["Üste hizala"] = "Align top", ["Dikey orta"] = "Center vertically", ["Alta hizala"] = "Align bottom",
        ["Yatayda eşit aralık"] = "Space evenly across", ["Dikeyde eşit aralık"] = "Space evenly down", ["Otomatik düzenle"] = "Auto layout",
        ["Hizala ▾"] = "Align ▾", ["Hizala ve dağıt"] = "Align and distribute", ["Nokta ızgarası"] = "Dot grid", ["Köşeli oklar"] = "Right-angled arrows",
        ["Sorunları denetle"] = "Check for problems", ["Görünüm ▾"] = "View ▾", ["Izgara, ok biçimi, denetim"] = "Grid, arrow style, checks",
        ["Geri al (Ctrl+Z)"] = "Undo (Ctrl+Z)", ["Yinele (Ctrl+Y)"] = "Redo (Ctrl+Y)", ["Uzaklaştır"] = "Zoom out", ["Yakınlaştır"] = "Zoom in", ["Sığdır"] = "Fit", ["Tüm şemayı göster"] = "Show the whole chart",
        ["Düzenle   F2"] = "Edit   F2", ["Kopyala   Ctrl+C"] = "Copy   Ctrl+C", ["Çoğalt   Ctrl+D"] = "Duplicate   Ctrl+D", ["Sil   Delete"] = "Delete   Delete",
        ["Düzenle"] = "Edit", ["Kopyala"] = "Copy", ["Çoğalt"] = "Duplicate", ["Sil"] = "Delete",
        ["Dolgu rengi"] = "Fill color", ["Varsayılan"] = "Default", ["Çizgi rengi"] = "Line color", ["Yazı boyutu"] = "Font size", ["Ok biçimi"] = "Arrow style", ["Kesikli çizgi"] = "Dashed line",
        ["Bu adımda duraklat"] = "Pause at this step",
        ["Beyaz"] = "White", ["Koyu gri"] = "Dark gray", ["Turuncu"] = "Orange", ["Turkuaz"] = "Turquoise", ["Mavi"] = "Blue", ["Pembe"] = "Pink", ["Kırmızı"] = "Red", ["Sarı"] = "Yellow", ["Yeşil"] = "Green", ["Mor"] = "Purple", ["Gri"] = "Gray", ["Lacivert"] = "Navy", ["Siyah"] = "Black",
        ["Önce bir şekil ekle."] = "Add a shape first.", ["Çalıştır"] = "Run", ["Şemayı kontrol et"] = "Check the chart",
        ["Hatalar çalışmayı durdurur, uyarılar durdurmaz. Satıra çift tıkla, şekil açılır."] = "Errors stop the run, warnings do not. Double-click a line to open its shape.",
        ["Uyarı · "] = "Warning · ", ["Şema"] = "Chart", ["Bu sorun tek bir şekle bağlı değil. Şemayı düzenle."] = "This problem is not tied to one shape. Edit the chart.",
        ["Şekli düzenle"] = "Edit shape", ["Seçili sorunun şeklini aç"] = "Open the shape of the selected problem", ["Yine de çalıştır"] = "Run anyway", ["Kuralları atlayıp çalıştır"] = "Skip the checks and run",
        ["Kapat"] = "Close", ["Şema temiz. Çalıştırmaya hazır."] = "The chart is clean. Ready to run.", ["1 sorun bulundu"] = "1 problem found",
        ["Silmek istediğin oka veya şekle tıkla.    Esc · İptal"] = "Click the arrow or shape to delete.    Esc · Cancel",
        ["Okun başlayacağı şekle tıkla.    Esc  ·  İptal"] = "Click the shape the arrow starts from.    Esc  ·  Cancel",
        ["Okun gideceği şekle tıkla.    Esc  ·  İptal"] = "Click the shape the arrow goes to.    Esc  ·  Cancel",
        ["Boş alanı sürükle: tuvali kaydır. Şekli sürükle: taşı. Ctrl+sürükle: alan seç."] = "Drag empty space: pan. Drag a shape: move it. Ctrl+drag: select an area.",
        ["Okun başlayacağı şekle tıkla. Vazgeçmek için Esc."] = "Click the shape the arrow starts from. Esc to cancel.", ["Şimdi okun gideceği şekle tıkla."] = "Now click the shape the arrow goes to.",
        ["Silmek istediğin oka veya şekle tıkla. Bitirmek için Esc."] = "Click the arrow or shape to delete. Esc to finish.",
        ["Ok seçili · çift tıkla ve etiket yaz (Evet / Hayır) · Delete ile sil"] = "Arrow selected · double-click to write a label (Yes / No) · Delete removes it",
        ["Soldan bir şekil ekle · boş yeri sürükle: kaydır · tekerlek: yakınlaştır · Ctrl+sürükle: çoklu seçim"] = "Add a shape from the left · drag empty space: pan · wheel: zoom · Ctrl+drag: select several",
        [" · çift tıkla ya da F2 ile düzenle · sağ tık: renk ve diğerleri"] = " · double-click or F2 to edit · right-click: colors and more",
        ["Adsız şema"] = "Untitled chart", ["Tek mi, çift mi?"] = "Odd or even?", ["Değişiklikler kaydedilsin mi?"] = "Save the changes?", ["Akış şeması"] = "Flowchart",
        ["Şema kaydedilemedi."] = "The chart could not be saved.", ["Şema açılamadı."] = "The chart could not be opened.", ["Önce şemayı düzelt"] = "Fix the chart first",
        ["Çalıştırılabilir şema"] = "Runnable chart", ["EXE oluşturulamadı."] = "The EXE could not be created.", ["Görüntü kaydedilemedi."] = "The image could not be saved.",
        ["SVG kaydedilemedi."] = "The SVG could not be saved.", ["Yazdırılamadı."] = "Could not print.",
        ["Editörü bir klasöre kaydedip tekrar aç ve dışa aktar."] = "Save the editor to a folder, open it again and export.",
        ["Şema için editörden farklı bir dosya adı seç."] = "Choose a file name different from the editor's.", ["Gömülü şema okunamadı."] = "The embedded chart could not be read.",
        ["JSON dosyası"] = "JSON file", ["draw.io çizimi"] = "draw.io drawing", ["Flowgorithm dosyası"] = "Flowgorithm file", ["Python dosyası"] = "Python file", ["PNG görüntüsü"] = "PNG image",
        ["Tüm şemalar"] = "All charts", ["Şema aç"] = "Open chart", ["Dosya bulunamadı:"] = "File not found:",
        ["Akış şeması (*.akis)|*.akis"] = "Flowchart (*.akis)|*.akis", ["JSON dosyası (*.json)|*.json"] = "JSON file (*.json)|*.json",
        ["draw.io çizimi (*.drawio)|*.drawio"] = "draw.io drawing (*.drawio)|*.drawio", ["Flowgorithm dosyası (*.fprg)|*.fprg"] = "Flowgorithm file (*.fprg)|*.fprg", ["Python dosyası (*.kdv)|*.kdv"] = "Python file (*.kdv)|*.kdv",
        ["Windows uygulaması (*.exe)|*.exe"] = "Windows application (*.exe)|*.exe", ["PNG görüntüsü (*.png)|*.png"] = "PNG image (*.png)|*.png", ["SVG çizimi (*.svg)|*.svg"] = "SVG drawing (*.svg)|*.svg",
        ["PNG ve JPEG (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg"] = "PNG and JPEG (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg",
        ["Tüm şemalar (*.akis;*.json;*.drawio;*.fprg;*.kdv;*.py)|*.akis;*.json;*.drawio;*.fprg;*.kdv;*.py|Akış şeması (*.akis)|*.akis|JSON (*.json)|*.json|draw.io (*.drawio)|*.drawio|Flowgorithm (*.fprg)|*.fprg|Python (*.kdv;*.py)|*.kdv;*.py"] =
            "All charts (*.akis;*.json;*.drawio;*.fprg;*.kdv;*.py)|*.akis;*.json;*.drawio;*.fprg;*.kdv;*.py|Flowchart (*.akis)|*.akis|JSON (*.json)|*.json|draw.io (*.drawio)|*.drawio|Flowgorithm (*.fprg)|*.fprg|Python (*.kdv;*.py)|*.kdv;*.py",
        // shape editor
        ["Uygula"] = "Apply", ["Vazgeç"] = "Cancel", ["Tamam"] = "OK", ["Evet"] = "Yes", ["Hayır"] = "No",
        ["Çıktı olarak kullan"] = "Use as output", ["Kendim yazacağım"] = "I will write it myself", ["Kutuda ne yazsın?"] = "Text in the shape", ["Şekilde ne yazsın?"] = "Text in the shape",
        ["Hangi sayı veya değişken? (ör. 5 ya da sayi)"] = "Which number or variable? (e.g. 5 or sayi)", ["Ne yapsın?"] = "What should it do?", ["Kaç?"] = "How much?",
        ["Kendi kuralın"] = "Your own rule", ["Bölen sıfır olamaz. Başka bir sayı seç."] = "The divisor cannot be zero. Pick another number.",
        ["Bekleme süresi (saniye)"] = "Wait time (seconds)", ["Örneğin 0,5 saniye yarım saniye bekletir."] = "For example 0.5 waits half a second.",
        ["Özel süre bekle"] = "Wait a custom time", ["1 saniye bekle"] = "Wait 1 second", ["3 saniye bekle"] = "Wait 3 seconds", ["5 saniye bekle"] = "Wait 5 seconds",
        ["Sonraki adıma geç"] = "Go to the next step", ["Sayıyı bu çalıştırmada sakla"] = "Store the number for this run", ["Saklanan sayıyı geri al"] = "Get the stored number back",
        ["Akışı başlat"] = "Start the flow", ["Sayıyı sıfırdan başlat"] = "Start the number from zero", ["Başlangıç mesajı göster"] = "Show a start message",
        ["Akışı bitir"] = "End the flow", ["Bitiş mesajı göster"] = "Show an end message", ["Şeklin metnini ekranda göster"] = "Show the shape's text on screen",
        ["Metni çalışma günlüğüne yaz"] = "Write the text to the run log", ["Kendi mesajımı ekranda göster"] = "Show my own message on screen", ["Kendi notumu günlüğe yaz"] = "Write my own note to the log",
        ["Kendi işlemimi yazacağım"] = "I will write my own operation", ["Gösterilecek metin"] = "Text to show", ["İşlem (ör. sayi += 5; sonuc = sayi * 2)"] = "Operation (e.g. sayi += 5; sonuc = sayi * 2)",
        ["Günlüğe yazılacak metin"] = "Text to write to the log", ["Ekranda gösterilecek metin"] = "Text to show on screen",
        ["Önce çalışacak işlemler (ör. sayac += 1; toplam = 0)"] = "Operations to run first (e.g. sayac += 1; toplam = 0)", ["Ok etiketi"] = "Arrow label",
        ["Ok etiketi (karar oklarında Evet ya da Hayır)"] = "Arrow label (Yes or No on decision arrows)",
        ["Değişken adı"] = "Variable name", ["Değer (sayı ya da metin, boş bırakırsan çalışırken sorulur)"] = "Value (number or text; left empty, it is asked while running)",
        ["Yazılacak metin veya ifade"] = "Text or expression to write", ["Geçerli bir değişken adı yaz. Örnek: boy"] = "Type a valid variable name. Example: boy",
        ["Değer ata"] = "Assign a value", ["Toplama (+)"] = "Add (+)", ["Çıkarma (−)"] = "Subtract (−)", ["Çarpma (×)"] = "Multiply (×)", ["Bölme (÷)"] = "Divide (÷)",
        ["İkiye katla"] = "Double it", ["Karesini al"] = "Square it", ["Sıfırla"] = "Reset to zero",
        ["İlk sayı veya değişken"] = "First number or variable", ["İkinci sayı veya değişken"] = "Second number or variable", ["Sonuç hangi değişkene yazılsın?"] = "Which variable gets the result?",
        ["Listeden seç veya yeni bir değişken adı yaz."] = "Pick one from the list or type a new variable name.", ["İşlem kuralı"] = "Operation rule", ["Atanacak değer veya değişken"] = "Value or variable to assign",
        ["Geçerli bir değişken adı yaz. Örnek: alan"] = "Type a valid variable name. Example: alan", ["Bir sayı veya değişken seç."] = "Pick a number or variable.",
        ["Bir sayı veya değişken seç. Metni tırnak içine al."] = "Pick a number or variable. Put text in quotes.",
        ["İkinci sayıyı veya değişkeni seç."] = "Pick the second number or variable.", ["Bölen sıfır olamaz."] = "The divisor cannot be zero.",
        ["Sayı al ve düğmeyle devam et"] = "Get a number and continue with a button", ["Metin al ve düğmeyle devam et"] = "Get text and continue with a button", ["Düğmeye basılınca bir değer ata"] = "Assign a value when the button is pressed",
        ["Başlangıç değişkenleri oluştur"] = "Create starting variables", ["Girdiler (birden fazla değer için ; kullan)"] = "Inputs (use ; for more than one value)", ["Pencere mesajı"] = "Window message",
        ["Değişkenler (ör. sayac=1; toplam=0; ad=\"Ada\")"] = "Variables (e.g. sayac=1; toplam=0; ad=\"Ada\")", ["Sonucun kaydedileceği değişken"] = "Variable for the result", ["Değerin kaydedileceği değişken"] = "Variable for the value",
        ["Görsel seç…"] = "Choose picture…", ["Görseli kaldır"] = "Remove picture", ["Görsel en fazla 1 MB olabilir."] = "The picture can be at most 1 MB.", ["Görseli değiştir"] = "Change picture",
        ["Görsel açılamadı"] = "The picture could not be opened", ["Görsel seç"] = "Choose picture", ["PNG ve JPEG"] = "PNG and JPEG",
        ["Formül: girdileri a, b, c… diye kullan (ör. a ^ 2 + b * 3)"] = "Formula: use the inputs as a, b, c… (e.g. a ^ 2 + b * 3)",
        ["Ör. a"] = "E.g. a", ["Ör. 5 ya da asd"] = "E.g. 5 or asd", ["Değeri (sayı ya da metin)"] = "Value (number or text)", ["+ Ekle"] = "+ Add", ["Değişken eklenemedi"] = "The variable could not be added",
        ["Veri girişi"] = "Data entry", ["Devam etmek için değer gir."] = "Enter a value to continue.", ["Test senaryosu"] = "Test scenario",
        ["Girdileri sırayla yaz (her satırda bir girdi)"] = "Write the inputs in order (one input per line)", ["Beklenen son çıktı"] = "Expected last output",
        ["Test sonucu ve izlenen adımlar"] = "Test result and the steps taken", ["Test et"] = "Test",
        // runner
        ["flowchartmakerots  ·  Şemayı çalıştır"] = "flowchartmakerots  ·  Run the chart", ["Sonraki adım"] = "Next step", ["Baştan başlat"] = "Restart", ["Düzenleyiciye dön"] = "Back to editor",
        ["Adım (ms)"] = "Step (ms)", ["GÜNCEL ADIM"] = "CURRENT STEP", ["EKRAN ÇIKTISI"] = "SCREEN OUTPUT", ["DEĞİŞKENLER"] = "VARIABLES", ["ÇALIŞMA GÜNLÜĞÜ"] = "RUN LOG",
        ["Ayrıntıları göster"] = "Show details", ["Ayrıntıları gizle"] = "Hide details", ["Örnek girdi: 8"] = "Sample input: 8", ["true ya da false gir."] = "Enter true or false.",
        ["Geçerli bir sayı gir."] = "Enter a valid number.", ["Hata · "] = "Error · ", ["HATA: "] = "ERROR: ", ["Duraklat"] = "Pause", ["Devam et"] = "Continue", ["Onayla"] = "Confirm",
        // updates
        ["Güncellemeler"] = "Updates", ["Güncelleme bulundu"] = "Update found", ["Yeni sürümü kaydet"] = "Save the new version", ["İndiriliyor…"] = "Downloading…",
        ["İndirme tamamlandı"] = "Download complete", ["Yeni sürüm indirildi ve doğrulandı."] = "The new version was downloaded and verified.",
        ["Çalışmanı kaydet, uygulamayı kapat ve yeni dosyayı aç."] = "Save your work, close the app and open the new file.", ["İndirilen dosya doğrulanamadı. Lütfen daha sonra tekrar dene."] = "The downloaded file could not be verified. Please try again later.",
        ["Güncelleme tamamlanamadı. İnternet bağlantını ve kayıt konumunu kontrol edip tekrar dene."] = "The update could not be completed. Check your internet connection and the save location, then try again.",
        // functions
        ["Üs al"] = "Power", ["Karekök al"] = "Square root", ["Logaritma (10 tabanında)"] = "Logarithm (base 10)", ["Bugünün tarihini al"] = "Get today's date",
        ["Metni büyük harfe çevir"] = "Convert text to upper case", ["Metnin uzunluğunu bul"] = "Find the length of the text", ["Doğrusal arama"] = "Linear search", ["İkili arama"] = "Binary search",
        ["Kabarcık sıralama"] = "Bubble sort", ["Seçmeli sıralama"] = "Selection sort", ["Eklemeli sıralama"] = "Insertion sort", ["Metni sayıya çevir"] = "Convert text to a number",
        ["Hızlı sıralama"] = "Quick sort", ["Birleştirme sıralaması"] = "Merge sort",
        ["Bu değişken zaten var. Yukarıdaki listeden değerini değiştirebilirsin."] = "This variable already exists. You can change its value in the list above.",
        ["İlk değer için bir sayı yaz veya Metin seç."] = "Type a number for the first value or choose Text.", ["Fonksiyonun formülünü yaz. Örnek: a ^ 2 + b * 3"] = "Write the function's formula. Example: a ^ 2 + b * 3",
        ["Fonksiyon şeklinden bir işlem seç."] = "Choose an operation in the Function shape.", ["Metin bir sayıya dönüştürülemedi."] = "The text could not be converted to a number.",
        ["İkili arama için liste küçükten büyüğe sıralanmalı."] = "For binary search the list must be sorted from small to large.", ["En fazla 1.000 değer sırala."] = "Sort at most 1,000 values.",
        ["Sıralanacak listede tanımsız bir değer var (ör. 0/0). Tanımsız bir değer sıralanamaz."] = "The list to sort has an undefined value (e.g. 0/0). An undefined value cannot be sorted.",
        ["Geçti"] = "Passed", ["Fonksiyonun girdileri eksik."] = "The function is missing inputs.", ["Çıktı farklı"] = "Output differs",
        // engine
        ["Karar koşulu"] = "Decision condition", ["Girdinin kaydedileceği değişken"] = "Variable for the input", ["Çıktı metni"] = "Output text", ["Hesaplama"] = "Calculation",
        ["Örnek: sayi % 2 == 0. Okları Evet ve Hayır olarak etiketle. Program koşulu hesaplayıp doğru oku seçer."] = "Example: sayi % 2 == 0. Label the arrows Yes and No. The program works out the condition and takes the right arrow.",
        ["Örnek: puan. Boş bırakırsan girilen sayı, sayi değişkenine kaydedilir."] = "Example: puan. Left empty, the number entered is stored in sayi.",
        ["Örnek: Sonuç = {toplam} ya da Sonuç = {sayi} * 2. Boş bırakırsan şeklin üzerindeki metin gösterilir."] = "Example: Sonuç = {toplam} or Sonuç = {sayi} * 2. Left empty, the shape's text is shown.",
        ["Örnek: sayi += 5; sayi *= 2 veya sayi++. Birden fazla işlemi ; ile ayır."] = "Example: sayi += 5; sayi *= 2 or sayi++. Separate several operations with ;.",
        ["Sayı sınırın altındaysa"] = "If the number is below a limit", ["Sayı sınırın üstündeyse"] = "If the number is above a limit", ["Sayı sınıra eşitse"] = "If the number equals a limit",
        ["Sayı çiftse"] = "If the number is even", ["Sayı tekse"] = "If the number is odd", ["Sayı sınıra bölünüyorsa"] = "If the number is divisible by a limit",
        ["Sayı çiftse Evet."] = "Yes if the number is even.", ["Sayı tekse Evet."] = "Yes if the number is odd.",
        ["Değeri yaz"] = "Write the value", ["Değeri olduğu gibi yaz."] = "Write the value as it is.", ["Etiketle birlikte yaz"] = "Write with a label", ["Etiketi ve değeri birlikte yaz."] = "Write the label and the value together.",
        ["İki katını yaz"] = "Write it doubled", ["Değerin iki katını yaz."] = "Write twice the value.", ["Sayıyla çarpıp yaz"] = "Multiply and write",
        ["Sayıya eşitle"] = "Set to a number", ["Sayı iki katına çıkacak."] = "The number will be doubled.", ["Sayının karesi alınacak."] = "The number will be squared.", ["Sayı sıfır olacak."] = "The number will become zero.",
        ["Şema boş. En az bir Başlangıç ve bir Bitiş ekle."] = "The chart is empty. Add at least one Start and one End.",
        ["Birden fazla Başlangıç var. Şemada tek Başlangıç kalmalı."] = "There is more than one Start. Keep a single Start.",
        ["Başlangıç şekline ok gelmemeli. O oku sil."] = "No arrow may go into the Start shape. Delete that arrow.",
        ["Hiçbir şekil başlangıç olamıyor. Başlangıç şekline gelen oku kaldır."] = "No shape can be the start. Remove the arrow going into the Start shape.",
        ["Birden fazla giriş şekli var. Başlangıç için tek giriş bırak."] = "There is more than one entry shape. Leave a single entry for the start.",
        ["Bitiş şeklinden ok çıkıyor. O oku sil."] = "An arrow leaves the End shape. Delete that arrow.",
        ["Karardan tam iki ok çıkmalı. Biri Evet, diğeri Hayır."] = "Exactly two arrows must leave a decision: one Yes, the other No.",
        ["Okları 'Evet' ve 'Hayır' olarak etiketle."] = "Label the arrows 'Yes' and 'No'.",
        ["Karar koşulunda karşılaştırma yok. Örnek: sayı % 2 == 0"] = "The decision condition has no comparison. Example: sayı % 2 == 0",
        ["Bu şekilden birden fazla ok çıkıyor. Dallanma için Karar ekle."] = "More than one arrow leaves this shape. Add a Decision to branch.",
        ["Bu şekilden birden fazla ok çıkıyor. Dallanma için karar şekli ekle."] = "More than one arrow leaves this shape. Add a decision shape to branch.",
        ["Hesaplamada '=' yok. Örnek: sonuç = sayı * 2"] = "The calculation has no '='. Example: sonuç = sayı * 2",
        ["Değişken adı harf ya da alt çizgiyle başlamalı, boşluk içermemeli."] = "A variable name must start with a letter or underscore and contain no spaces.",
        ["Değişken adı harf veya alt çizgi ile başlamalı, boşluk içermemeli."] = "A variable name must start with a letter or underscore and contain no spaces.",
        ["Bu şekle Başlangıç'tan ulaşılamıyor. Çalıştırmada atlanır."] = "This shape cannot be reached from Start. The run skips it.",
        ["Bu şekilden ok çıkmıyor. Akış Bitiş'e ulaşmadan burada durur."] = "No arrow leaves this shape. The flow stops here before reaching End.",
        ["Bu şekil çıkışı olmayan bir döngüde: akış buradan Bitiş'e hiç ulaşamaz."] = "This shape is in a loop with no exit: the flow can never reach End from here.",
        ["Şemada tek bir Başlangıç şekli olmalı."] = "The chart must have a single Start shape.", ["Başlangıç şekline ok gelmemeli."] = "No arrow may go into the Start shape.",
        ["Başlangıç için tek bir giriş şekli belirle. Başlangıç şekline gelen ok olmamalı."] = "Choose a single entry shape for the start. No arrow may go into the Start shape.",
        ["±9.007.199.254.740.991 aralığında tam sayı gir."] = "Enter a whole number between ±9,007,199,254,740,991.",
        ["100.000 adım sınırına ulaşıldı. Döngü bitmiyor olabilir; döngünün bitiş koşulunu kontrol et."] = "The 100,000 step limit was reached. The loop may never end; check its exit condition.",
        ["Önce sayi değişkenine bir değer ver."] = "Give the variable sayi a value first.", ["Önce bu çalıştırmada bir değer sakla."] = "Store a value in this run first.",
        ["Özel işlem boş. Örnek: sayi += 5"] = "The custom operation is empty. Example: sayi += 5",
        ["Karardan iki ok çıkmalı. Birine Evet, diğerine Hayır yaz."] = "Two arrows must leave a decision. Write Yes on one and No on the other.",
        ["Sonuç bu şema için çok büyük."] = "The result is too large for this chart.", ["Sıfıra bölme yok."] = "Division by zero is not allowed.",
        ["Bu şekilden çıkan ok var olmayan bir şekle gidiyor."] = "An arrow from this shape goes to a shape that does not exist.",
        ["İfade çok derin."] = "The expression is nested too deeply.", ["Kapanış parantezi eksik."] = "A closing parenthesis is missing.", ["Kapanış köşeli parantezi eksik."] = "A closing bracket is missing.",
        ["toCode() için boş metin olmaz."] = "toCode() needs a non-empty text.", ["Size() bir dizi adı alır. Örnek: Size(liste)"] = "Size() takes an array name. Example: Size(liste)",
        ["Sayı veya değişken bekleniyor."] = "A number or variable is expected.", ["Koşul çok derin."] = "The condition is nested too deeply.", ["Koşul örneği: sayi % 2 == 0"] = "Condition example: sayi % 2 == 0",
        ["Metni bir metinle, sayıyı bir sayıyla karşılaştır."] = "Compare text with text and a number with a number.", ["Bir işlem yaz. Örnek: sayi += 5"] = "Write an operation. Example: sayi += 5",
        ["Char(metin, konum) iki girdi ister."] = "Char(text, position) takes two inputs.", ["ToChar(): geçersiz karakter kodu."] = "ToChar(): invalid character code.",
        ["ToFixed(sayı, basamak) iki girdi ister."] = "ToFixed(number, digits) takes two inputs.", ["Metin çok uzun: en fazla 10.000.000 karakter olabilir."] = "The text is too long: at most 10,000,000 characters.",
        ["[ ] için sıfır veya pozitif tam sayı konumu gerekir."] = "[ ] needs a position that is zero or a positive whole number.", ["Dizi en fazla 10.000 eleman olabilir."] = "An array can have at most 10,000 elements.",
        // files
        ["Şema verisi okunamadı."] = "The chart data could not be read.", ["Şema bozuk: geçersiz şekil."] = "The chart is damaged: invalid shape.", ["Şekil boyutu geçersiz."] = "Invalid shape size.",
        ["Bekleme süresi 0–86400 saniye arasında olmalı."] = "The wait time must be between 0 and 86400 seconds.", ["Şema bozuk: geçersiz ok."] = "The chart is damaged: invalid arrow.",
        ["Bu dosya bir akış şeması değil ya da bozuk."] = "This file is not a flowchart or it is damaged.", ["flowchartmakerots .akis dosyalarını açar."] = "flowchartmakerots opens .akis files.",
        ["Şema çok büyük (en fazla 64 MB). Görsellerin bir kısmını kaldır ya da küçült."] = "The chart is too large (at most 64 MB). Remove or shrink some of the pictures.",
        ["Dosya çok büyük (en fazla 64 MB)."] = "The file is too large (at most 64 MB).", ["Bu dosya geçerli bir JSON dosyası değil ya da bozuk."] = "This file is not a valid JSON file or it is damaged.",
        ["JSON içinde \"boxes\" listesi yok."] = "The JSON has no \"boxes\" list.", ["Bu JSON dosyasında okunamayan bir ad var (yarım Unicode karakteri)."] = "This JSON file has an unreadable name (half a Unicode character).",
        ["Sıkıştırılmış çizim çok büyük."] = "The compressed drawing is too large.", ["draw.io çizimi okunamadı (sıkıştırılmış veri bozuk)."] = "The draw.io drawing could not be read (damaged compressed data).",
        ["Bu dosyada draw.io çizimi bulunamadı."] = "No draw.io drawing was found in this file.", ["draw.io çiziminde şekil bulunamadı."] = "No shapes were found in the draw.io drawing.",
        ["draw.io ok kimliği eksik."] = "A draw.io arrow id is missing.", ["draw.io çiziminde geçersiz ok bağlantısı var."] = "The draw.io drawing has an invalid arrow connection.",
        ["Şema boş."] = "The chart is empty.", ["Flowgorithm dosyası çok büyük."] = "The Flowgorithm file is too large.", ["Bu dosya bir Flowgorithm (.fprg) dosyası değil."] = "This file is not a Flowgorithm (.fprg) file.",
        ["Flowgorithm dosyasında fonksiyon bulunamadı."] = "No function was found in the Flowgorithm file.", ["Dizi boyutu 0 ile 10.000 arasında olmalı."] = "The array size must be between 0 and 10,000.",
        ["Flowgorithm ifadesinde çok fazla işlev çağrısı var."] = "The Flowgorithm expression has too many function calls.", ["Flowgorithm işlevleri çok iç içe (40 düzeyden fazla)."] = "The Flowgorithm functions are nested too deeply (more than 40 levels).",
    };

    static readonly (Regex, string)[] Patterns = {
        (new(@"^(\d+) sorun bulundu$"), "$1 problems found"),
        (new(@"^Adsız şema( \*)?( — flowchartmakerots)?$"), "Untitled chart$1$2"),
        (new(@"^(\d+) şekil   ·   (\d+) ok$"), "$1 shapes   ·   $2 arrows"),
        (new(@"^(\d+) şekil seçili\. Sürükleyerek birlikte taşı\.$"), "$1 shapes selected. Drag to move them together."),
        (new(@"^(\d+) şekil kopyalandı\.    Ctrl\+V ile yapıştır\.$"), "$1 shapes copied.    Paste with Ctrl+V."),
        (new(@"^(\d+) şekil seçili\. Sürükle, hizala ya da Delete ile sil\.$"), "$1 shapes selected. Drag, align or delete them with Delete."),
        (new(@"^GÜNCEL ADIM · (\d+)$"), "CURRENT STEP · $1"),
        (new(@"^Tamamlandı · (\d+) adım · Bitiş'e ulaşmadı$"), "Finished · $1 steps · did not reach End"),
        (new(@"^Tamamlandı · (\d+) adım$"), "Finished · $1 steps"),
        (new(@"^(.*) → ([\d.,]+) saniye$"), "$1 → $2 s"),
        (new(@"^Bekleniyor · (.+) sn$"), "Waiting · $1 s"),
        (new(@"^Bekleme · (.+) sn$"), "Wait · $1 s"),
        (new(@"^“(.+)” değişkenine “(.*)” yazılacak\.$"), "“$2” will be stored in “$1”."),
        (new(@"^Girdi “(.+)” değişkenine kaydedilecek\. Listeden seç veya yeni bir ad yaz\.$"), "The input will be stored in “$1”. Pick one from the list or type a new name."),
        (new(@"^Ad harfle başlamalı\. Örnek: (.*)$"), "The name must start with a letter. Example: $1"),
        (new(@"^“(.+)” için başka bir şekilde tanım bulunamadı\.$"), "No other shape defines “$1”."),
        (new(@"^Örnek: (.+) girilirse sonuç (.+) olur\.$"), "Example: input $1 gives $2."),
        (new(@"^Örnek: (.+) girilirse cevap Evet olur\.$"), "Example: input $1 answers Yes."),
        (new(@"^Örnek: (.+) girilirse cevap Hayır olur\.$"), "Example: input $1 answers No."),
        (new(@"^Sayı (.+) değerinin altındaysa Evet\.$"), "Yes if the number is below $1."),
        (new(@"^Sayı (.+) değerinin üstündeyse Evet\.$"), "Yes if the number is above $1."),
        (new(@"^Sayı (.+) değerine eşitse Evet\.$"), "Yes if the number equals $1."),
        (new(@"^Sayı (.+) değerine kalansız bölünüyorsa Evet\.$"), "Yes if the number divides by $1 with no remainder."),
        (new(@"^Değeri (.+) ile çarpıp yaz\.$"), "Write the value multiplied by $1."),
        (new(@"^Sayı (.+) kadar artacak\.$"), "The number will grow by $1."),
        (new(@"^Sayı (.+) kadar azalacak\.$"), "The number will shrink by $1."),
        (new(@"^Sayı (.+) ile çarpılacak\.$"), "The number will be multiplied by $1."),
        (new(@"^Sayı (.+) ile bölünecek\.$"), "The number will be divided by $1."),
        (new(@"^Sayı (.+) olacak\.$"), "The number will become $1."),
        (new(@"^%(\d+)$"), "$1%"),
        (new(@"^Hata · (.*)$"), "Error · $1"),
        (new(@"^Fonksiyonun (\d+)\. girdisi boş\.$"), "Input $1 of the function is empty."),
        (new(@"^(.+)\[(.+)\]: dizinin dışında\. Dizi (\d+) elemanlı \(0–(-?\d+)\)\.$"), "$1[$2]: outside the array. The array has $3 elements (0–$4)."),
        (new(@"^Bilinmeyen şekil türü: (.*)$"), "Unknown shape type: $1"),
        (new(@"^Sürümün (.+)\. Daha yeni bir sürüm yok\.$"), "You have version $1. There is no newer version."),
        (new(@"^Yeni sürüm var \((.+)\)\. İndirilsin mi\?$"), "A new version is available ($1). Download it?"),
        (new(@"^Kullandığın sürüm: (.+)$"), "Your version: $1"),
        (new(@"^Bu dosya geçerli bir (.+) dosyası değil ya da bozuk\.$"), "This file is not a valid $1 file or it is damaged."),
    };

    // Pieces of longer messages, replaced where the whole message has no entry (longest first).
    static readonly (string, string)[] Pieces = new (string, string)[] {
        ("İfade okunamadı: ", "Cannot read the expression: "), ("Tanımsız fonksiyon: ", "Undefined function: "), ("Tanımsız değişken: ", "Undefined variable: "),
        ("İşlem anlaşılamadı: ", "Cannot understand the operation: "), ("Hesaplanamadı: ", "Cannot calculate: "), ("HATA: ", "ERROR: "),
        ("Çıktı → ", "Output → "), ("Not → ", "Note → "), ("Böyle bir değişken yok: ", "No such variable: "), ("Metin okunamadı: ", "Cannot read the text: "),
        ("Şemayı kontrol et: ", "Check the chart: "), ("Gerçek: ", "Actual: "), ("Geçersiz dizi tanımı: ", "Invalid array definition: "), ("Geçersiz işlem: ", "Invalid operation: "),
        ("Flowgorithm'e aktarılamadı: ", "Could not export to Flowgorithm: "), ("Desteklenmeyen Flowgorithm adımı: ", "Unsupported Flowgorithm step: "),
        ("Flowgorithm dosyası tanımlı olmayan bir işlevi çağırıyor: ", "The Flowgorithm file calls an undefined function: "),
        ("draw.io çiziminde yinelenen hücre kimliği var: ", "The draw.io drawing has a duplicate cell id: "), ("Klasör bulunamadı: ", "Folder not found: "),
        ("]: dizide böyle bir konum yok ya da değer verilmemiş.", "]: the array has no such position or it has no value."), ("]: konum çok büyük.", "]: position too large."),
        (" bir metin değişkeni; sayı gereken yerde kullanılamaz.", " is a text variable; it cannot be used where a number is needed."),
        (" bir dizi değil ya da henüz elemanı yok.", " is not an array or has no elements yet."), (" yalnızca sayılarla çalışır.", " works with numbers only."),
        (" bir metin değişkeni. ", " is a text variable. "), (" için metin gerekir: ", " needs text: "), ("\" bir sayıya çevrilemedi.", "\" could not be converted to a number."),
        ("Char() için metin gerekir: ", "Char() needs text: "), ("Char(): konum metnin dışında (", "Char(): position outside the text ("), ("() tek değer alır.", "() takes one value."),
        ("' bir karşılaştırma. Değer vermek için tek = kullan. Örnek: ", "' is a comparison. Use a single = to assign. Example: "),
        ("' bir karşılaştırma. Değer vermek için tek = kullan.", "' is a comparison. Use a single = to assign."),
        (". Örnek: sayi = 3 veya sayi += 5", ". Example: sayi = 3 or sayi += 5"),
        ("' tek başına hesaplama değil. 'sonuç = ", "' is not a calculation on its own. Write 'sonuç = "),
        ("' yaz. Sayı çalıştırıcıda girilecekse şekli Girdi/Çıktı yap.", "'. If the number is entered while running, make the shape Input/Output."),
        (" dizisinin boyutu 0 ile 10.000 arasında bir tam sayı olmalı (", " array size must be a whole number between 0 and 10,000 ("),
        ("[] dizisinin başlangıç metni tırnak içinde tek bir metin olmalı: ", "[] array's starting text must be one text in quotes: "),
        ("[] dizisinin başlangıç değeri bir sayı, metin ya da true/false olmalı: ", "[] array's starting value must be a number, text or true/false: "),
        (": Bitiş şeklinden çıkan oku kaldır.", ": remove the arrow leaving the End shape."),
        (" bir sayı dizisinin elemanı. Bu fonksiyon metin ister.", " is an element of a number array. This function needs text."),
        (" bir sayı. Bu fonksiyon metin ister: \"metin\" ya da bir metin değişkeni yaz.", " is a number. This function needs text: write \"metin\" or a text variable."),
        (" bir sayı. Bu fonksiyon metin ister.", " is a number. This function needs text."),
        (" dizisi en fazla 10.000 elemanlı olabilir.", " array can have at most 10,000 elements."), (" dizisi farklı adımlarda yeniden tanımlanıyor.", " array is defined again in different steps."),
        (" dizisinin boyutu belli değil. Başlangıç ayarlarında boyutunu ver, örneğin ", " array has no known size. Give its size in the Start settings, for example "),
        (" sıralaması burada eklemeli sıralama olarak yazıldı; sonuç aynıdır.", " sort is written here as insertion sort; the result is the same."),
        ("\" kararından Evet ve Hayır olmak üzere iki ok çıkmalı.", "\" decision must have two arrows, Yes and No."),
        ("\" şekline birden fazla geri dönüş oku geliyor.", "\" shape has more than one arrow looping back into it."), ("\" döngüsü anlaşılamadı.", "\" loop could not be understood."),
        ("sonsuz döngü: \"", "endless loop: \""), ("\" şekline dönüş koşulsuz.", "\" shape is looped back to without a condition."),
        ("\" birden fazla yoldan ulaşılan, yapısal olmayan bir birleşim.", "\" is an unstructured join reached by more than one path."), ("\" şeklinden birden fazla ok çıkıyor.", "\" shape has more than one arrow leaving it."),
        ("\" geri dönüşü bir döngü koşulundan gelmiyor.", "\" loop back does not come from a loop condition."),
        ("\" gecikmesi Flowgorithm'e aktarılamıyor; bekleme adımının eşdeğeri yok.", "\" delay cannot be exported to Flowgorithm; it has no wait step."),
        ("\" fonksiyonunda işlem seçilmemiş.", "\" function has no operation chosen."), ("\" fonksiyonunun girdileri eksik.", "\" function is missing inputs."),
        ("\" bugünün tarihini alıyor. Flowgorithm'de tarih fonksiyonu yok; bu şekli kaldırıp tekrar dene.", "\" gets today's date. Flowgorithm has no date function; remove this shape and try again."),
        ("\" programı bir döngünün ya da sonra birleşen bir kararın içinde bitiriyor; Flowgorithm'de programı ortada durduran komut yok. Bitiş'e giden yolu şemanın sonuna taşı.",
         "\" ends the program inside a loop or a decision that joins later; Flowgorithm has no command to stop in the middle. Move the path to End to the end of the chart."),
        ("\" Flowgorithm'de bir değer (doğru/yanlış), değişken adı olamaz. Değişkenin adını değiştir.", "\" is a value (true/false) in Flowgorithm and cannot be a variable name. Rename the variable."),
        ("\" bir değer (doğru/yanlış) olarak okunur, değişken adı olamaz. Değişkenin adını değiştir.", "\" reads as a value (true/false) and cannot be a variable name. Rename the variable."),
        ("\" kendini çağırıyor (özyineleme desteklenmiyor).", "\" calls itself (recursion is not supported)."),
        ("Flowgorithm işlev çağrısında kapanış parantezi eksik: ", "A closing parenthesis is missing in a Flowgorithm function call: "),
        ("şemada birden fazla Başlangıç var.", "the chart has more than one Start."), ("tek bir başlangıç şekli bulunamadı.", "no single start shape was found."),
        ("Flowgorithm'de bit işlemi yok (", "Flowgorithm has no bit operations ("),
        (" dosyası çok iç içe (400 düzeyden fazla); açılamaz.", " file is nested too deeply (more than 400 levels); it cannot be opened."),
        ("Flowgorithm'e aktarılamadı: bir ifade 2.000 karakterden uzun. Onu birkaç işleme böl (ör. t = ...; sonuc = t * 2).", "Could not export to Flowgorithm: an expression is longer than 2,000 characters. Split it into several operations (e.g. t = ...; sonuc = t * 2)."),
        (" dosyası kaydedilemedi.", " file could not be saved."), ("birden çok şekil", "several shapes"),
        ("Flowgorithm işlevi \"", "Flowgorithm function \""), (" girdi alır, ", " inputs expected, "), (" girdiyle çağrılmış: ", " given: "), ("Uyarı · ", "Warning · "),
    }.OrderByDescending(p => p.Item1.Length).ToArray();

    static Lang() {
        for (int i = 0; i < Style.Names.Length && i < Style.English.Length; i++) {
            Exact[Style.Names[i]] = Style.English[i];
            Exact[Style.Names[i] + "\n" + Style.English[i]] = Style.English[i];
        }
        Load();
    }
}
}

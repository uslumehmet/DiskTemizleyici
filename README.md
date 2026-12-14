# Disk Temizleyici

**Türkçe** | [English](README.en.md)

Windows'ta gereksiz dosyaları temizleyip diskte yer açan küçük bir uygulama. Neyi sileceğini dosya dosya gösterir ve her seçeneğin altında silerseniz ne olacağını yazar.

**[DiskTemizleyici.exe'yi indir](https://github.com/uslumehmet/DiskTemizleyici/releases/latest/download/DiskTemizleyici.exe)** · Windows 10 / 11 · Kurulum gerekmez

![Öneriler](docs/oneriler.png)

![Büyük dosyalar](docs/buyuk-dosyalar.png)

## Neler yapabiliyor?

Dört sekmesi var:

- **Gereksiz Dosyalar:** %TEMP%, Windows\Temp, çökme dökümleri, Windows hata raporları, küçük resim önbelleği, Prefetch ve Geri Dönüşüm Kutusu
- **Öneriler:** pip, npm, Yarn, NuGet, Gradle, Maven, Cargo ve Go önbellekleri; Chrome, Edge, Brave, Opera ve Firefox önbellekleri; Windows Update ve Teslim İyileştirme önbellekleri; hazırda bekletmeyi kapatma. Yalnızca bilgisayarda bulunanlar, en çok yer açandan başlayarak listelenir: "npm önbelleğini silerseniz 1,9 GB yer açılır."
- **Büyük Dosyalar:** Seçtiğiniz sürücüdeki ya da klasördeki en büyük 100, 500 veya 1000 dosya
- **Artık Klasörler:** Kaldırdığınız oyun ve programlardan geriye kalan klasörler (ayarlar, önbellekler, çökme raporları, oyun kayıtları), programa göre gruplanmış olarak. AppData, ProgramData, Program Files, Belgeler\My Games, Saved Games ve Steam kütüphanelerine bakılır. Bir klasör, Windows'un kurulu programlar listesinde, Steam ve Epic'in kurulu oyunlarında, Başlat menüsünde, masaüstündeki kısayollarda ya da çalışan programlarda karşılığı yoksa artık sayılır. Sekme ilk açıldığında taranır

Her sekmede:

- Bir kategoriye tıklayınca silinecek dosyalar tam yollarıyla tek tek listelenir, istemediğinizin tikini kaldırabilirsiniz
- Her seçeneğin altında "Ne siler" ve "Silersem ne olur" açıklaması bulunur
- Silmeden önce kaç dosyanın ve ne kadar yerin gideceği sorulur; sonunda neyin silindiği, neyin neden atlandığı gösterilir
- Türkçe ve İngilizce arayüz

## Güvenlik

- Öneriler sekmesinde hiçbir şey baştan işaretli gelmez. Gereksiz Dosyalar'da da Prefetch ve Geri Dönüşüm Kutusu işaretsizdir
- Son 24 saatte değişmiş geçici dosyalar baştan işaretsizdir, çünkü o an çalışan bir kurulum onları kullanıyor olabilir
- Açık bir programın kullandığı dosyalar atlanır, temizlik yarıda kalmaz
- Klasör bağlantılarının (junction) içine girilmez. %TEMP% içindeki bir bağlantı başka bir klasörü gösterse bile oradaki dosyalara dokunulmaz. Her dosya silinmeden hemen önce hâlâ kendi klasöründe olup olmadığı yeniden denetlenir
- Tarayıcılarda yalnızca önbellek silinir. Çerezler, geçmiş ve kayıtlı parolalar silinmez
- Büyük dosyalar kalıcı olarak silinmez, Geri Dönüşüm Kutusu'na gönderilir. `pagefile.sys`, `hiberfil.sys` ve Windows, Program Files gibi klasörlerdeki dosyalar listede görünür ama işaretlenemez
- Hazırda bekletme kapatıldıktan sonra aynı yerden yeniden açılabilir
- Artık Klasörler'de hiçbir grup baştan işaretli gelmez ve seçilenler Geri Dönüşüm Kutusu'na gönderilir. Son 30 gün içinde kullanılmış ya da 1 MB'tan küçük klasörler, Windows, Microsoft ve sürücü (Intel, NVIDIA, AMD, Realtek) klasörleri listelenmez. Oyun kayıtları baştan işaretsizdir; oyun bulut kaydı kullanmıyorsa silinince geri gelmez. İçinde .exe olan klasörler için kurulmadan çalışan bir program olabileceği uyarısı gösterilir

Kayıt defteri (registry) temizliği yapmaz. Kayıt defterini temizlemek yer açmaz, bilgisayarı hızlandırmaz ve bir şeyleri bozabilir. Uygulama internete bağlanmaz.

## Kullanım

Exe'yi indirip çift tıklayın. Prefetch, Windows\Temp ve hazırda bekletme yönetici izni gerektirdiği için Windows açılışta izin ister. Uygulama açılınca diski kendiliğinden tarar.

Temizlemek istediğiniz kategorinin kutusunu işaretleyin, sağdaki listeden silinecek dosyalara bakın ve **Temizle**'ye basın. Bir dosyayı görmek için üzerine çift tıklayın, Dosya Gezgini'nde açılır.

İlk açılışta Windows "Windows bilgisayarınızı korudu" uyarısı gösterebilir. Uygulama imzalı olmadığı için çıkan bu uyarıyı **Ek bilgi → Yine de çalıştır** ile geçebilirsiniz.

## Geliştirme

C# ve .NET 10 (WinForms) ile yazıldı. Kodu derlemek için [.NET 10 SDK](https://dotnet.microsoft.com/download) gerekir. Uygulamayı kullanmak için gerekmez.

```
dotnet run --project src/DiskTemizleyici
dotnet test
```

- `src/DiskTemizleyici`: pencere ve Windows işlemleri
- `src/DiskTemizleyici.Core`: kategoriler, tarama ve güvenli silme kuralları
- `tests`: birim testleri

## Lisans

[MIT](LICENSE)

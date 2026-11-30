# YMH219 – OpenCV ile Yüz Algılama ve Tanıma

Kameradan ya da seçilen bir resimden alınan görüntüde yüzleri bulan ve dikdörtgenle işaretleyen bir masaüstü uygulaması. Kullanıcının kendi oluşturduğu küçük, yerel bir örnek kümesiyle eğitilen model, algılanan yüzün kime ait olduğunu tahmin eder. Tahmin edilen ad ve güven skoru ekranda gösterilir.

**Öğrenci:** Binnur Aslan – 250541084

## Kullanılan teknolojiler

- C# / .NET 8, Avalonia UI 12.2.0
- OpenCV 4.14 (C# sarmalayıcısı OpenCvSharp4)
  - Yüz algılama: Haar cascade (`haarcascade_frontalface_default.xml`)
  - Yüz tanıma: LBPH (Local Binary Patterns Histograms)
  - Kamera: `VideoCapture`
- JetBrains Rider

| NuGet paketi | Görevi |
|---|---|
| `OpenCvSharp4` | OpenCV'nin C# arayüzü |
| `OpenCvSharp4.runtime.win` | Windows için OpenCV kütüphaneleri |
| `OpenCvSharp4.runtime.osx.arm64`, `OpenCvSharp4.runtime.osx.x64` | macOS (Apple Silicon ve Intel) için OpenCV kütüphaneleri |
| `Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter` | Arayüz |

## Kurulum ve çalıştırma

.NET 8 (veya daha yeni) SDK gerekir. Uygulama macOS üzerinde geliştirilip denendi. OpenCvSharp'ın Windows paketi de projeye ekli olduğu için Windows'ta da çalışacak şekilde hazırlandı.

1. Depoyu klonlayın.
2. `YMH219-FaceRecognition.sln` dosyasını Rider veya Visual Studio ile açın.
3. `FaceRecognitionApp` projesini çalıştırın.

Komut satırından:

```
dotnet run --project FaceRecognitionApp
```

Yüz algılama modeli (`FaceRecognitionApp/Cascades/haarcascade_frontalface_default.xml`) depoda bulunur ve derlemede çıktı klasörüne kopyalanır. Dosya OpenCV'nin resmi deposundan alınmıştır.

**Kamera izni (macOS):** İlk açılışta macOS, uygulamayı başlatan programdan (Rider veya Terminal) kamera izni ister. İzin verdikten sonra "Kamerayı Başlat"a bir kez daha basmak gerekebilir. İzin daha sonra Sistem Ayarları > Gizlilik ve Güvenlik > Kamera bölümünden değiştirilebilir.

## Kullanım

1. **Kamerayı Başlat** ile kamerayı açın ya da **Görüntü Seç** ile bir resim açın. Bulunan yüzler dikdörtgenle işaretlenir.
2. Sağ paneldeki **Kişi adı** alanına bir ad yazın. Kamerada **10 Örnek Ekle** ile arka arkaya 10 örnek alın ya da **Örnek Ekle** ile o anki kareden tek örnek ekleyin. Örnek eklerken karede tek yüz olmalıdır.
3. Aynı işlemi ikinci kişi için tekrarlayın. Her kişinin en az 5 örneği olmalıdır.
4. **Modeli Eğit**'e basın. Bundan sonra her yüzün üzerinde tahmin edilen ad ve güven skoru görünür.

Kutuların renkleri:

| Renk | Anlamı |
|---|---|
| Yeşil | Kişi tanındı |
| Turuncu | Yüz bulundu ama kayıtlı kişilere yeterince benzemiyor ("Bilinmiyor") |
| Mavi | Yüz bulundu, model henüz eğitilmedi |

## Temel özellikler

- Kamera görüntüsünü canlı gösterme, Kamerayı Başlat / Durdur
- Resim dosyası seçip gösterme (JPG, PNG, BMP vb.). Büyük resimler en fazla 1600 piksele küçültülür.
- Yüz algılama ve yüzleri dikdörtgenle işaretleme; aynı karede birden fazla yüz işaretlenebilir
- En az iki kişi (etiket) ile tanıma; tahmin edilen ad ve güven skoru hem görüntüde hem sağdaki listede gösterilir
- Tanıma eşiği ayarı. Uzaklığı eşikten büyük olan yüz "Bilinmiyor" olarak gösterilir.
- Eğitilen model diske kaydedilir ve uygulama açılırken otomatik yüklenir.

**İsteğe bağlı geliştirmeler**
- Basit eğitim / veri ekleme paneli: kişi ekleme, örnek ekleme, kişiyi silme, modeli eğitme
- Algılanan yüzleri ayrı klasöre (`kaydedilen-yuzler`) PNG olarak kaydetme
- Birden fazla yüzü aynı karede işaretleme

**Güven skoru nasıl hesaplanır?** LBPH, yüzü kayıtlı örneklerle karşılaştırıp bir uzaklık değeri döndürür. Uzaklık küçüldükçe yüzler daha çok benzer. Uygulama bu değeri `güven = 100 − uzaklık` formülüyle 0–100 arası bir skora çevirir. Skor bir olasılık değildir; yalnızca benzerliğin kolay okunması içindir. Varsayılan eşik 70'tir.

**Hata yönetimi**

| Durum | Uygulamanın davranışı |
|---|---|
| Kamera yok, başka uygulama kullanıyor veya izin verilmemiş | Kamera açılmaz ve nedeni açıklanır. Uygulama kapanmaz. |
| Kamera tamamen siyah görüntü gönderiyor (izin yok veya kamera kapalı) | Uyarı gösterilir. |
| Kamera çalışırken görüntü kesiliyor | Kamera durdurulur ve hata mesajı gösterilir. |
| Yüz algılama modeli (`.xml`) yok veya bozuk | Hata mesajı gösterilir. Görüntü yine gösterilir ama yüz algılanmaz. |
| Tanıma modeli henüz eğitilmemiş | Yüzler "Yüz" olarak işaretlenir. Panelde ne yapılacağı yazar. |
| Seçilen dosya resim değil | "Desteklenen bir resim dosyası değil" mesajı gösterilir. |
| Örnek eklerken karede yüz yok veya birden fazla yüz var | Örnek eklenmez ve nedeni gösterilir. |
| Eğitim için 2'den az kişi veya bir kişide 5'ten az örnek var | Eğitim yapılmaz ve eksik olan yazılır. |
| Okunamayan örnek dosyası | Atlanır ve sayısı bildirilir. |

## Sınıf yapısı

| Sınıf | Görevi |
|---|---|
| `FaceDetector` | Haar cascade modelini yükler ve görüntüdeki yüzleri bulur |
| `FaceIdentifier` | LBPH modelini eğitir, kaydeder, yükler ve yüzün kime ait olduğunu tahmin eder |
| `FaceDataset` | Kişi klasörlerinden oluşan yerel örnek kümesi: örnek ekleme, kişiyi silme, eğitim verisini yükleme |
| `FaceAnalyzer` | Algılama ve tanımayı birleştirir. Kamera ve arayüz aynı anda çağırabildiği için işlemleri sırayla yapar. |
| `CameraService` | Kameradan arka plan iş parçacığında kare okur ve olayla bildirir |
| `ImageConverter` | OpenCV görüntüsünü (`Mat`) ekranda gösterilecek bitmap'e çevirir; resim okur ve kaydeder |
| `AppPaths` | Örneklerin, modelin ve kaydedilen yüzlerin klasörleri |
| `FaceResult`, `Identification`, `PersonInfo` | Bulunan yüz ve tahmin; kişi ve örnek sayısı |
| `FaceAppException` | Kullanıcıya gösterilecek açıklayıcı hata |
| `IDialogService`, `MessageDialog` | Kişiyi silme onayı |
| `MainWindow` | Arayüz, düğmeler, yüz kutularının çizimi |

Kamera kareleri arka plan iş parçacığında analiz edilir. Sonuç `Dispatcher.UIThread.Post` ile arayüze aktarılır. Arayüz önceki kareyi henüz göstermediyse yeni kare atlanır, böylece görüntü gecikmez. Yüz kutuları ve adlar OpenCV ile resmin üstüne yazılmaz; Avalonia ile görüntünün üzerine çizilir. Bu sayede Türkçe karakterler doğru görünür.

## Kapsam, gizlilik ve güvenlik

- Bu uygulama yalnızca ders kapsamında, izin veren kişilerin yüzleriyle denenmiştir (öğrencinin kendisi ve bir gönüllü).
- Yüz örnekleri, eğitilen model ve kaydedilen yüzler proje klasöründe değil, yalnızca kullanıcının bilgisayarındaki uygulama verisi klasöründe tutulur. Bu klasör depoya eklenmez ve ağ üzerinden gönderilmez.
  - Windows: `%APPDATA%\YMH219-FaceRecognition`
  - macOS: `~/Library/Application Support/YMH219-FaceRecognition`
- Uygulama arka planda çalışmaz; kamera yalnızca kullanıcı "Kamerayı Başlat"a bastığında açılır.

## Ekran görüntüleri

Ekran görüntülerindeki kişi gönüllüdür. Gizlilik için yüzü bulanıklaştırılmıştır; kutu, tahmin edilen ad ve güven skoru uygulamanın gösterdiği gibidir.

Kameradan canlı tanıma: model iki kişiyle (Binnur, Lorin) eğitildi. Yüz yeşil kutuyla işaretlenmiş; tahmin edilen ad ve güven skoru görüntüde ve sağdaki listede görünüyor:

![Kameradan tanıma](docs/tanima.png)

"Algılanan Yüzleri Kaydet" ile karedeki yüzün ayrı klasöre kaydedilmesi:

![Yüz kaydetme](docs/yuz-kaydetme.png)

## Bilinen sınırlamalar

- Haar cascade önden bakan yüzlerde iyi çalışır. Yandan görünen, eğik ya da çok karanlık yüzleri kaçırabilir.
- LBPH basit bir yöntemdir. Işık ve açı, örnek alınan ortamdan çok farklıysa tanıma doğruluğu düşer.
- Model, yalnızca eğitimde kullanılan kişileri tanır. Benzer görünen yeni bir kişi eşik düşük değilse yanlışlıkla tanınabilir; eşik ayarı bunu azaltır.
- Yalnızca bilgisayarın varsayılan (ilk) kamerası kullanılır.
- Windows sürümü derlenir ancak Windows'ta denenmemiştir.

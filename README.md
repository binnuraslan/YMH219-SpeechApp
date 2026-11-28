# YMH219 – Speech-to-Text ve Text-to-Speech Uygulaması

Ses ile metin arasında çift yönlü dönüşüm yapan masaüstü uygulaması. Yazılan metni sesli okur, mikrofondan alınan Türkçe konuşmayı yazıya çevirir. Konuşma tanıma internet bağlantısı olmadan, bilgisayarın kendisinde çalışır.

**Öğrenci:** Binnur Aslan – 250541084

## Kullanılan teknolojiler

- C# / .NET 8, Avalonia UI 12.2.0
- JetBrains Rider

| İş | Kullanılan araç | NuGet paketi |
|---|---|---|
| Metin okutma (macOS) | Sistemdeki `say` komutu | – |
| Metin okutma (Windows) | System.Speech `SpeechSynthesizer` | `System.Speech` |
| Mikrofon kaydı | PortAudio | `PortAudioSharp2` |
| Konuşma tanıma | OpenAI Whisper (whisper.cpp) | `Whisper.net`, `Whisper.net.Runtime` |
| Arayüz | Avalonia | `Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter` |

Windows'taki `System.Speech` konuşma tanıma motoru macOS'te çalışmadığı ve Türkçeyi desteklemediği için konuşma tanımada Whisper kullanılmıştır.

## Kurulum ve çalıştırma

.NET 8 (veya daha yeni) SDK gerekir. macOS üzerinde geliştirilmiş ve denenmiştir.

### 1. Konuşma tanıma modelini indirin

Model dosyası yaklaşık 148 MB olduğu için depoya eklenmemiştir. `models` klasörüne `ggml-base.bin` adıyla indirin:

macOS / Linux:

```
curl -L -o models/ggml-base.bin https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base.bin
```

Windows (PowerShell):

```
Invoke-WebRequest -Uri https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base.bin -OutFile models\ggml-base.bin
```

Model yoksa uygulama yine açılır, metin okutma çalışır; konuşma tanımada anlaşılır bir hata mesajı gösterilir.

### 2. Uygulamayı çalıştırın

1. `YMH219-SpeechApp.sln` dosyasını Rider veya Visual Studio ile açın.
2. `SpeechApp` projesini çalıştırın.

Komut satırından:

```
dotnet run --project SpeechApp
```

İlk dinlemede macOS mikrofon izni ister. İzin, uygulamayı başlatan programa (Rider veya Terminal) verilir. İzin verilmezse macOS hata vermez, yalnızca sessiz ses gönderir; uygulama bunu fark edip "mikrofon erişimine izin vermiyor" uyarısı gösterir. İzni Sistem Ayarları > Gizlilik ve Güvenlik > Mikrofon bölümünden açabilirsiniz.

Türkçe okuma için bilgisayarda Türkçe bir ses (ör. macOS'te "Yelda") kurulu olmalıdır. Türkçe sesler listenin başında gösterilir.

## Temel özellikler

**Metni Sesli Oku (Text-to-Speech)**
- Yazılan metni seçilen sesle okuma
- Oku, Duraklat / Devam Et, Durdur ve Temizle
- Ses seçimi ve hız ayarı (0,5x – 2x)
- Metni `.txt` dosyasına kaydetme

**Konuşmayı Yazıya Çevir (Speech-to-Text)**
- Dinlemeyi Başlat → konuşma → Durdur ve Çevir
- Kayıt sırasında mikrofon seviyesi ve geçen süre göstergesi
- Tanınan metin düzenlenebilir bir alana eklenir
- Her sonuç, zaman damgası ve konuşma süresiyle listelenir
- Sonuçları `.txt` dosyasına kaydetme

**Durum ve hata bildirimi**
- Üstteki renkli şerit, o an hangi işlemin aktif olduğunu gösterir: Hazır, Metin okunuyor, Okuma duraklatıldı, Dinleniyor, Metne çevriliyor.
- Mikrofon bulunamaması, mikrofon izni verilmemesi (sessiz kayıt), çok kısa kayıt, model dosyasının eksik olması ve okutma servisinin başlatılamaması durumlarında açıklayıcı mesaj gösterilir.

## Sınıf yapısı

| Sınıf | Görevi |
|---|---|
| `ITextToSpeech` | Metin okutma servislerinin ortak arayüzü |
| `MacTextToSpeech` | macOS: `say` işlemini başlatır; duraklatma için işleme durdur/devam sinyali gönderir |
| `WindowsTextToSpeech` | Windows: `SpeechSynthesizer` ile okuma |
| `TextToSpeechFactory` | İşletim sistemine uygun servisi seçer |
| `MicrophoneRecorder` | Varsayılan mikrofondan PortAudio ile kayıt |
| `WhisperSpeechToText` | Kaydı 16 kHz'e çevirip Whisper ile Türkçe metne dönüştürür |
| `AudioClip` | Ses örnekleri, süre, en yüksek seviye ve yeniden örnekleme |
| `VoiceInfo`, `SpeechState`, `TranscriptEntry` | Ses bilgisi, okuma durumu ve tanıma sonucu |
| `TextFileWriter` | Metni dosyaya yazar |
| `MainWindow` | Arayüz, düğmeler ve durum göstergesi |

Pencere, okuma servisini yalnızca `ITextToSpeech` arayüzü üzerinden kullanır. Bu sayede aynı pencere kodu macOS'te ve Windows'ta farklı servislerle çalışır.

## Ekran görüntüleri

Metin okunurken (durum şeridi "Metin okunuyor"):

![Metin okuma](docs/metin-okuma.png)

Mikrofondan alınan Türkçe konuşmanın metne çevrilmesi ve zaman damgalı sonuçlar:

![Konuşma tanıma](docs/konusma-tanima.png)

## Bilinen sınırlamalar

- Konuşma, dinleme durdurulunca metne çevrilir; konuşurken anlık yazı gösterilmez.
- Tek seferde en fazla 2 dakika kayıt yapılır.
- Whisper "base" modeli küçük bir modeldir; bazı kelimeleri yanlış yazabilir.
- Windows sürümü derlenmiştir ancak Windows'ta denenmemiştir. Windows'ta `System.Speech` yalnızca bilgisayarda kurulu sesleri kullanır.

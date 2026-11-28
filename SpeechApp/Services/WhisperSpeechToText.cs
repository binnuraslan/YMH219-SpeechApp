using System.Text;
using SpeechApp.Models;
using Whisper.net;

namespace SpeechApp.Services;

/// <summary>
/// Whisper modeliyle kaydedilmiş konuşmayı metne çevirir. İnternet bağlantısı gerektirmez.
/// </summary>
public sealed class WhisperSpeechToText : IDisposable
{
    /// <summary>Whisper 16 kHz tek kanallı ses bekler.</summary>
    public const int RequiredSampleRate = 16000;

    public const string DefaultModelFileName = "ggml-base.bin";

    private static readonly TimeSpan MinDuration = TimeSpan.FromSeconds(0.5);

    // Bu seviyenin (yaklaşık -50 dB) altındaki kayıt sessiz kabul edilir. Whisper sessizlikte
    // uydurma metin üretebildiği için böyle kayıtlar hiç işlenmez. MacBook mikrofonunun
    // sessiz ortamdaki gürültüsü yaklaşık -55 dB'dir.
    private const float SilenceThreshold = 0.003f;

    private readonly string _language;
    private WhisperFactory? _factory;

    public WhisperSpeechToText(string modelPath, string language = "tr")
    {
        ModelPath = modelPath;
        _language = language;
    }

    public string ModelPath { get; }

    public bool IsModelAvailable => File.Exists(ModelPath);

    /// <summary>
    /// Model dosyasını uygulama klasöründen başlayarak üst klasörlerdeki "models" klasörlerinde arar.
    /// Bulunamazsa beklenen yolu döndürür; hata mesajında bu yol gösterilir.
    /// </summary>
    public static string FindModelPath(string fileName = DefaultModelFileName)
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "models", fileName);
            if (File.Exists(candidate))
                return candidate;

            directory = directory.Parent;
        }

        return Path.Combine(AppContext.BaseDirectory, "models", fileName);
    }

    /// <exception cref="SpeechServiceException">Model yoksa, kayıt kısa veya sessizse.</exception>
    public async Task<string> TranscribeAsync(AudioClip clip, CancellationToken cancellationToken = default)
    {
        if (clip.Duration < MinDuration)
            throw new SpeechServiceException("Kayıt çok kısa. Konuşmak için biraz daha bekleyin.");

        // macOS mikrofon iznini vermediğinde kayıt hata vermez, yalnızca tam sıfırlardan oluşur.
        if (clip.Peak == 0)
            throw new SpeechServiceException(
                "Mikrofondan hiç ses gelmedi; işletim sistemi mikrofon erişimine izin vermiyor. " +
                "Uygulamayı Rider'dan veya Terminal uygulamasından başlatın ve mikrofon izni sorulduğunda izin verin. " +
                "İzin daha önce reddedildiyse: Sistem Ayarları > Gizlilik ve Güvenlik > Mikrofon.");

        if (clip.Peak < SilenceThreshold)
            throw new SpeechServiceException(
                $"Mikrofondan yeterli ses alınamadı (en yüksek seviye {AudioClip.ToDecibels(clip.Peak):0} dB). " +
                "Mikrofona daha yakın ve yüksek sesle konuşun.");

        WhisperFactory factory = LoadFactory();

        // Kısık kayıtlarda tanıma başarısı düşer; ses önce yükseltilir.
        AudioClip resampled = clip.Normalize().Resample(RequiredSampleRate);

        // Whisper yoğun hesap yapar; arayüz donmasın diye arka planda çalışır.
        return await Task.Run(async () =>
        {
            await using WhisperProcessor processor = factory.CreateBuilder()
                .WithLanguage(_language)
                .Build();

            var text = new StringBuilder();
            await foreach (SegmentData segment in processor.ProcessAsync(resampled.Samples, cancellationToken))
                text.Append(segment.Text);

            return text.ToString().Trim();
        }, cancellationToken);
    }

    /// <summary>
    /// Modeli bellekten bırakır. Program kapanmadan önce çağrılmalıdır; aksi halde
    /// macOS'te Whisper'ın Metal (GPU) katmanı çıkışta hata verebilir.
    /// </summary>
    public void Dispose()
    {
        _factory?.Dispose();
        _factory = null;
    }

    private WhisperFactory LoadFactory()
    {
        if (_factory is not null)
            return _factory;

        if (!IsModelAvailable)
            throw new SpeechServiceException(
                $"Konuşma tanıma modeli bulunamadı: {ModelPath}\nREADME'deki adımlarla \"{DefaultModelFileName}\" dosyasını models klasörüne indirin.");

        try
        {
            _factory = WhisperFactory.FromPath(ModelPath);
            return _factory;
        }
        catch (Exception ex)
        {
            throw new SpeechServiceException($"Konuşma tanıma modeli yüklenemedi: {ex.Message}", ex);
        }
    }
}

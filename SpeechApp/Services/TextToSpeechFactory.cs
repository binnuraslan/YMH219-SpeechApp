namespace SpeechApp.Services;

/// <summary>Çalışılan işletim sistemine uygun metin okutma servisini oluşturur.</summary>
public static class TextToSpeechFactory
{
    public static ITextToSpeech Create()
    {
        if (OperatingSystem.IsMacOS())
            return new MacTextToSpeech();
        if (OperatingSystem.IsWindows())
            return new WindowsTextToSpeech();

        throw new SpeechServiceException("Metin okutma bu işletim sisteminde desteklenmiyor.");
    }
}

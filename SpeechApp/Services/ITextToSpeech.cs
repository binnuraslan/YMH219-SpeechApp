using SpeechApp.Models;

namespace SpeechApp.Services;

/// <summary>
/// Metin okutma servisinin ortak arayüzü. Pencere hangi işletim sisteminde
/// çalıştığını bilmez; yalnızca bu arayüzü kullanır.
/// </summary>
public interface ITextToSpeech : IDisposable
{
    /// <summary>Durum değişti. Arka plan iş parçacığından tetiklenebilir.</summary>
    event EventHandler? StateChanged;

    SpeechState State { get; }

    IReadOnlyList<VoiceInfo> GetVoices();

    /// <summary>Metni okumaya başlar.</summary>
    /// <param name="rate">Hız çarpanı: 1 normal, 0.5 yavaş, 2 hızlı.</param>
    void Speak(string text, VoiceInfo? voice, double rate);

    void Pause();

    void Resume();

    void Stop();
}

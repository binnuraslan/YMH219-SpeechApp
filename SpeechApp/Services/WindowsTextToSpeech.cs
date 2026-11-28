using System.Runtime.Versioning;
using System.Speech.Synthesis;
using SpeechApp.Models;
using VoiceInfo = SpeechApp.Models.VoiceInfo;

namespace SpeechApp.Services;

/// <summary>Windows'ta System.Speech kütüphanesiyle metin okur.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsTextToSpeech : ITextToSpeech
{
    private readonly SpeechSynthesizer _synthesizer = new();

    public WindowsTextToSpeech()
    {
        _synthesizer.SetOutputToDefaultAudioDevice();
        _synthesizer.StateChanged += (_, _) => StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? StateChanged;

    public SpeechState State => _synthesizer.State switch
    {
        SynthesizerState.Speaking => SpeechState.Speaking,
        SynthesizerState.Paused => SpeechState.Paused,
        _ => SpeechState.Idle
    };

    public IReadOnlyList<VoiceInfo> GetVoices()
    {
        return _synthesizer.GetInstalledVoices()
            .Where(v => v.Enabled)
            .Select(v => new VoiceInfo(v.VoiceInfo.Name, v.VoiceInfo.Culture.Name.Replace('-', '_')))
            .ToList();
    }

    public void Speak(string text, VoiceInfo? voice, double rate)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new SpeechServiceException("Okunacak metin yok.");

        Stop();

        if (voice is not null)
            _synthesizer.SelectVoice(voice.Name);

        // System.Speech hızı -10 ile 10 arasındadır; 1 çarpanı 0'a karşılık gelir.
        _synthesizer.Rate = (int)Math.Round(Math.Clamp(Math.Log2(rate) * 5, -10, 10), MidpointRounding.AwayFromZero);
        _synthesizer.SpeakAsync(text);
    }

    public void Pause()
    {
        if (_synthesizer.State == SynthesizerState.Speaking)
            _synthesizer.Pause();
    }

    public void Resume()
    {
        if (_synthesizer.State == SynthesizerState.Paused)
            _synthesizer.Resume();
    }

    public void Stop()
    {
        // Duraklatılmışken iptal edilebilmesi için önce devam ettir.
        Resume();
        _synthesizer.SpeakAsyncCancelAll();
    }

    public void Dispose() => _synthesizer.Dispose();
}

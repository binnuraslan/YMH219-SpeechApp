using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using SpeechApp.Models;

namespace SpeechApp.Services;

/// <summary>macOS'teki "say" komutunu kullanarak metin okur.</summary>
[SupportedOSPlatform("macos")]
public sealed partial class MacTextToSpeech : ITextToSpeech
{
    // "say" komutunun normal hızı (dakikadaki kelime sayısı).
    private const int NormalWordsPerMinute = 175;

    // macOS sinyal numaraları: işlemi dondurma ve devam ettirme.
    private const int SigStop = 17;
    private const int SigCont = 19;

    private readonly object _lock = new();
    private Process? _process;
    private SpeechState _state;

    public event EventHandler? StateChanged;

    public SpeechState State
    {
        get { lock (_lock) return _state; }
    }

    public IReadOnlyList<VoiceInfo> GetVoices()
    {
        try
        {
            var info = new ProcessStartInfo("say") { RedirectStandardOutput = true, UseShellExecute = false };
            info.ArgumentList.Add("-v");
            info.ArgumentList.Add("?");

            using Process process = Process.Start(info) ?? throw new SpeechServiceException("\"say\" komutu başlatılamadı.");
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return ParseVoiceList(output);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            throw new SpeechServiceException("Sistem okuma sesleri listelenemedi.", ex);
        }
    }

    /// <summary>"say -v ?" çıktısını çözümler. Örnek satır: "Yelda   tr_TR   # Merhaba..."</summary>
    public static IReadOnlyList<VoiceInfo> ParseVoiceList(string output)
    {
        var voices = new List<VoiceInfo>();
        foreach (string line in output.Split('\n'))
        {
            Match match = VoiceLine().Match(line);
            if (match.Success)
                voices.Add(new VoiceInfo(match.Groups["name"].Value.Trim(), match.Groups["culture"].Value));
        }

        return voices;
    }

    public void Speak(string text, VoiceInfo? voice, double rate)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new SpeechServiceException("Okunacak metin yok.");

        Stop();

        var info = new ProcessStartInfo("say") { RedirectStandardInput = true, UseShellExecute = false };
        if (voice is not null)
        {
            info.ArgumentList.Add("-v");
            info.ArgumentList.Add(voice.Name);
        }
        info.ArgumentList.Add("-r");
        info.ArgumentList.Add(((int)(NormalWordsPerMinute * Math.Clamp(rate, 0.5, 2))).ToString());

        Process process;
        try
        {
            process = Process.Start(info) ?? throw new SpeechServiceException("\"say\" komutu başlatılamadı.");
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            throw new SpeechServiceException("Metin okutma servisi başlatılamadı.", ex);
        }

        process.EnableRaisingEvents = true;
        process.Exited += (_, _) => OnProcessExited(process);

        lock (_lock)
        {
            _process = process;
            _state = SpeechState.Speaking;
        }
        StateChanged?.Invoke(this, EventArgs.Empty);

        // Metin komut satırı yerine standart girişten verilir; uzunluk ve özel karakter sorunu olmaz.
        process.StandardInput.Write(text);
        process.StandardInput.Close();
    }

    public void Pause() => Signal(SpeechState.Speaking, SigStop, SpeechState.Paused);

    public void Resume() => Signal(SpeechState.Paused, SigCont, SpeechState.Speaking);

    public void Stop()
    {
        Process? process;
        lock (_lock)
        {
            process = _process;
            _process = null;
            if (process is null)
                return;
            _state = SpeechState.Idle;
        }

        try
        {
            // Duraklatılmış işlem sonlandırılabilsin diye önce devam ettir.
            _ = kill(process.Id, SigCont);
            process.Kill();
        }
        catch (InvalidOperationException)
        {
            // İşlem zaten bitmiş.
        }

        process.Dispose();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose() => Stop();

    private void Signal(SpeechState expected, int signal, SpeechState next)
    {
        lock (_lock)
        {
            if (_process is null || _state != expected)
                return;

            if (kill(_process.Id, signal) != 0)
                return;

            _state = next;
        }

        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnProcessExited(Process process)
    {
        lock (_lock)
        {
            // Stop() ile durdurulan eski işlemin bitişi yeni okumayı etkilemesin.
            if (_process != process)
                return;

            _process = null;
            _state = SpeechState.Idle;
        }

        process.Dispose();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    [DllImport("libc", SetLastError = true)]
    private static extern int kill(int pid, int signal);

    [GeneratedRegex(@"^(?<name>.+?)\s+(?<culture>[a-z]{2,3}_[A-Za-z0-9]{2,})\s+#")]
    private static partial Regex VoiceLine();
}

using System.Runtime.InteropServices;
using PortAudioSharp;
using SpeechApp.Models;
using Stream = PortAudioSharp.Stream;

namespace SpeechApp.Services;

/// <summary>Varsayılan mikrofondan PortAudio ile ses kaydeder.</summary>
public sealed class MicrophoneRecorder : IDisposable
{
    /// <summary>Bellek dolmasın diye en uzun kayıt süresi.</summary>
    public static readonly TimeSpan MaxDuration = TimeSpan.FromMinutes(2);

    private static readonly object InitLock = new();
    private static bool _portAudioReady;

    private readonly object _lock = new();
    private readonly List<float> _samples = new();

    // Yerel kütüphane bu temsilciyi çağırır; çöp toplayıcı silmesin diye alanda tutulur.
    private Stream.Callback? _callback;
    private Stream? _stream;
    private int _sampleRate;
    private float _level;

    public bool IsRecording => _stream is not null;

    /// <summary>Son ses parçasının seviyesi (0-1); arayüzdeki gösterge için.</summary>
    public float Level
    {
        get { lock (_lock) return _level; }
    }

    public TimeSpan Elapsed
    {
        get
        {
            lock (_lock)
                return _sampleRate == 0 ? TimeSpan.Zero : TimeSpan.FromSeconds((double)_samples.Count / _sampleRate);
        }
    }

    /// <exception cref="SpeechServiceException">Mikrofon bulunamaz veya açılamazsa.</exception>
    public void Start()
    {
        if (IsRecording)
            return;

        EnsurePortAudio();

        int device = PortAudio.DefaultInputDevice;
        if (device == PortAudio.NoDevice)
            throw new SpeechServiceException("Mikrofon bulunamadı. Bilgisayara bağlı bir mikrofon olduğundan emin olun.");

        DeviceInfo info = PortAudio.GetDeviceInfo(device);
        if (info.maxInputChannels < 1)
            throw new SpeechServiceException("Varsayılan ses aygıtı kayıt yapamıyor.");

        var parameters = new StreamParameters
        {
            device = device,
            channelCount = 1,
            sampleFormat = SampleFormat.Float32,
            suggestedLatency = info.defaultLowInputLatency,
            hostApiSpecificStreamInfo = IntPtr.Zero
        };

        lock (_lock)
        {
            _samples.Clear();
            _level = 0;
            _sampleRate = (int)info.defaultSampleRate;
        }

        _callback = OnAudio;
        try
        {
            _stream = new Stream(parameters, null, info.defaultSampleRate, 1024, StreamFlags.ClipOff, _callback, null);
            _stream.Start();
        }
        catch (Exception ex) when (ex is PortAudioException or InvalidOperationException)
        {
            _stream?.Dispose();
            _stream = null;
            throw new SpeechServiceException($"Mikrofon açılamadı: {ex.Message}", ex);
        }
    }

    /// <summary>Kaydı durdurur ve alınan sesi döndürür.</summary>
    public AudioClip Stop()
    {
        Stream? stream = _stream;
        _stream = null;

        if (stream is not null)
        {
            try
            {
                stream.Stop();
            }
            catch (PortAudioException)
            {
                // Aygıt kayıt sırasında çıkarılmış olabilir; alınan ses yine de kullanılır.
            }
            stream.Dispose();
        }

        lock (_lock)
        {
            _level = 0;
            return new AudioClip(_samples.ToArray(), Math.Max(_sampleRate, 1));
        }
    }

    public void Dispose()
    {
        if (IsRecording)
            Stop();
    }

    private StreamCallbackResult OnAudio(IntPtr input, IntPtr output, uint frameCount,
        ref StreamCallbackTimeInfo timeInfo, StreamCallbackFlags statusFlags, IntPtr userData)
    {
        if (input == IntPtr.Zero || frameCount == 0)
            return StreamCallbackResult.Continue;

        var buffer = new float[frameCount];
        Marshal.Copy(input, buffer, 0, (int)frameCount);

        float peak = 0;
        foreach (float sample in buffer)
            peak = Math.Max(peak, Math.Abs(sample));

        lock (_lock)
        {
            _level = peak;
            if (_samples.Count < MaxDuration.TotalSeconds * _sampleRate)
                _samples.AddRange(buffer);
        }

        return StreamCallbackResult.Continue;
    }

    private static void EnsurePortAudio()
    {
        lock (InitLock)
        {
            if (_portAudioReady)
                return;

            try
            {
                PortAudio.Initialize();
                _portAudioReady = true;
            }
            catch (Exception ex) when (ex is DllNotFoundException or PortAudioException or TypeInitializationException)
            {
                throw new SpeechServiceException("Ses sistemi (PortAudio) başlatılamadı.", ex);
            }
        }
    }
}

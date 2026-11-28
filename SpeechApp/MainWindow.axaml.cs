using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using SpeechApp.Models;
using SpeechApp.Services;

namespace SpeechApp;

/// <summary>Uygulamanın o an yaptığı iş; durum çubuğunda gösterilir.</summary>
public enum ActiveOperation
{
    None,
    Speaking,
    SpeechPaused,
    Listening,
    Transcribing
}

public partial class MainWindow : Window
{
    private static readonly IBrush IdleBrush = new SolidColorBrush(Color.Parse("#56636F"));
    private static readonly IBrush SpeakingBrush = new SolidColorBrush(Color.Parse("#1F4FA8"));
    private static readonly IBrush PausedBrush = new SolidColorBrush(Color.Parse("#A16207"));
    private static readonly IBrush ListeningBrush = new SolidColorBrush(Color.Parse("#B3261E"));
    private static readonly IBrush TranscribingBrush = new SolidColorBrush(Color.Parse("#7A2E8E"));
    private static readonly IBrush InfoBrush = new SolidColorBrush(Color.Parse("#1B6E3C"));
    private static readonly IBrush ErrorBrush = new SolidColorBrush(Color.Parse("#B3261E"));

    private readonly ITextToSpeech? _tts;
    private readonly MicrophoneRecorder _recorder = new();
    private readonly WhisperSpeechToText _stt = new(WhisperSpeechToText.FindModelPath());
    private readonly TextFileWriter _fileWriter = new();
    private readonly ObservableCollection<TranscriptEntry> _history = new();
    private readonly DispatcherTimer _levelTimer;

    private bool _isTranscribing;
    private bool _resourcesReleased;

    public MainWindow()
        : this(null)
    {
    }

    /// <summary>Testlerde sahte bir okuma servisi verilebilir.</summary>
    public MainWindow(ITextToSpeech? textToSpeech)
    {
        InitializeComponent();

        HistoryList.ItemsSource = _history;
        RateSlider.PropertyChanged += (_, e) =>
        {
            if (e.Property == Slider.ValueProperty)
                UpdateRateText();
        };
        UpdateRateText();

        try
        {
            _tts = textToSpeech ?? TextToSpeechFactory.Create();
            _tts.StateChanged += (_, _) => Dispatcher.UIThread.Post(UpdateState);
            LoadVoices();
        }
        catch (SpeechServiceException ex)
        {
            ShowError(ex.Message);
        }

        // Kayıt sırasında mikrofon seviyesini ve süreyi göster.
        _levelTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(80), DispatcherPriority.Normal, (_, _) =>
        {
            // Göstergeyi -60 dB ile 0 dB arasında göster; kısık ses de görünsün.
            double decibels = AudioClip.ToDecibels(_recorder.Level);
            LevelBar.Value = double.IsNegativeInfinity(decibels) ? 0 : Math.Clamp((decibels + 60) / 60, 0, 1);
            ElapsedText.Text = $"{_recorder.Elapsed.TotalSeconds:0.0} sn";

            if (_recorder.Elapsed >= MicrophoneRecorder.MaxDuration)
                StopListeningAndTranscribe();
        });

        ModelText.Text = _stt.IsModelAvailable
            ? $"Konuşma tanıma: Whisper ({Path.GetFileName(_stt.ModelPath)}), Türkçe, internet bağlantısı gerekmez."
            : $"Konuşma tanıma modeli bulunamadı ({_stt.ModelPath}). README'deki adımlarla indirin.";

        Closed += (_, _) => ReleaseResources();

        UpdateState();
    }

    public ActiveOperation CurrentOperation
    {
        get
        {
            if (_isTranscribing)
                return ActiveOperation.Transcribing;
            if (_recorder.IsRecording)
                return ActiveOperation.Listening;

            return _tts?.State switch
            {
                SpeechState.Speaking => ActiveOperation.Speaking,
                SpeechState.Paused => ActiveOperation.SpeechPaused,
                _ => ActiveOperation.None
            };
        }
    }

    /// <summary>Mikrofonu, okuma işlemini ve Whisper modelini bırakır. Birden çok kez çağrılabilir.</summary>
    public void ReleaseResources()
    {
        if (_resourcesReleased)
            return;

        _resourcesReleased = true;
        _levelTimer.Stop();
        _recorder.Dispose();
        _tts?.Dispose();
        _stt.Dispose();
    }

    // ---- Metin → Ses ----

    private void LoadVoices()
    {
        IReadOnlyList<VoiceInfo> voices = _tts!.GetVoices();

        // Türkçe sesler başta olsun.
        List<VoiceInfo> ordered = voices
            .OrderByDescending(v => v.IsTurkish)
            .ThenBy(v => v.Name, StringComparer.CurrentCulture)
            .ToList();

        VoiceBox.ItemsSource = ordered;
        VoiceBox.SelectedItem = ordered.FirstOrDefault();

        if (!ordered.Any(v => v.IsTurkish))
            ShowError("Bilgisayarda Türkçe okuma sesi yok. Sistem ayarlarından Türkçe bir ses (ör. Yelda) ekleyebilirsiniz.");
    }

    private void SpeakButton_Click(object? sender, RoutedEventArgs e)
    {
        if (_tts is null)
            return;

        if (_recorder.IsRecording)
        {
            ShowError("Dinleme sürerken metin okunamaz; önce dinlemeyi durdurun.");
            return;
        }

        try
        {
            _tts.Speak(TtsTextBox.Text ?? "", VoiceBox.SelectedItem as VoiceInfo, RateSlider.Value);
            ShowInfo("Metin okunuyor.");
        }
        catch (SpeechServiceException ex)
        {
            ShowError(ex.Message);
        }

        UpdateState();
    }

    private void PauseButton_Click(object? sender, RoutedEventArgs e)
    {
        if (_tts?.State == SpeechState.Speaking)
            _tts.Pause();
        else if (_tts?.State == SpeechState.Paused)
            _tts.Resume();

        UpdateState();
    }

    private void StopSpeakingButton_Click(object? sender, RoutedEventArgs e)
    {
        _tts?.Stop();
        UpdateState();
    }

    private void ClearTextButton_Click(object? sender, RoutedEventArgs e)
    {
        _tts?.Stop();
        TtsTextBox.Text = "";
        UpdateState();
    }

    private async void SaveTextButton_Click(object? sender, RoutedEventArgs e)
    {
        await SaveAsync(TtsTextBox.Text ?? "", "metin");
    }

    private void UpdateRateText() => RateText.Text = $"Hız {RateSlider.Value:0.00}x";

    // ---- Ses → Metin ----

    private void ListenButton_Click(object? sender, RoutedEventArgs e)
    {
        // Okunan ses mikrofona girmesin.
        _tts?.Stop();

        try
        {
            _recorder.Start();
            _levelTimer.Start();
            ShowInfo("Dinleniyor. Konuşmanız bitince \"Durdur ve Çevir\"e basın.");
        }
        catch (SpeechServiceException ex)
        {
            ShowError(ex.Message);
        }

        UpdateState();
    }

    private void StopListeningButton_Click(object? sender, RoutedEventArgs e) => StopListeningAndTranscribe();

    private async void StopListeningAndTranscribe()
    {
        if (!_recorder.IsRecording)
            return;

        _levelTimer.Stop();
        AudioClip clip = _recorder.Stop();
        LevelBar.Value = 0;

        _isTranscribing = true;
        UpdateState();

        try
        {
            string text = await _stt.TranscribeAsync(clip);
            if (text.Length == 0)
            {
                ShowError("Konuşma anlaşılamadı. Daha yakından ve net konuşarak tekrar deneyin.");
            }
            else
            {
                AppendTranscript(text);
                _history.Add(new TranscriptEntry(DateTime.Now, clip.Duration, text));
                HistoryList.ScrollIntoView(_history.Count - 1);
                ShowInfo($"{clip.Duration.TotalSeconds:0.0} saniyelik konuşma metne çevrildi.");
            }
        }
        catch (SpeechServiceException ex)
        {
            ShowError(ex.Message);
        }
        catch (Exception ex)
        {
            // async void içinde yakalanmayan hata uygulamayı kapatır.
            ShowError($"Konuşma tanıma sırasında beklenmeyen hata: {ex.Message}");
        }
        finally
        {
            _isTranscribing = false;
            UpdateState();
        }
    }

    private void AppendTranscript(string text)
    {
        string current = TranscriptBox.Text ?? "";
        TranscriptBox.Text = current.Length == 0 ? text : $"{current.TrimEnd()} {text}";
    }

    private void ClearTranscriptButton_Click(object? sender, RoutedEventArgs e)
    {
        TranscriptBox.Text = "";
        _history.Clear();
        ShowInfo("Tanınan metin temizlendi.");
    }

    private async void SaveTranscriptButton_Click(object? sender, RoutedEventArgs e)
    {
        string content = string.Join(Environment.NewLine, _history.Select(h => h.ToString()));
        if (content.Length == 0)
            content = TranscriptBox.Text ?? "";

        await SaveAsync(content, "konusma");
    }

    // ---- Ortak ----

    private async Task SaveAsync(string content, string namePrefix)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            ShowError("Kaydedilecek metin yok.");
            return;
        }

        try
        {
            IStorageFile? file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Metni kaydet",
                SuggestedFileName = $"{namePrefix}-{DateTime.Now:yyyyMMdd-HHmmss}",
                DefaultExtension = "txt",
                FileTypeChoices = new[] { FilePickerFileTypes.TextPlain }
            });

            string? path = file?.TryGetLocalPath();
            if (path is null)
                return;

            _fileWriter.Save(path, content);
            ShowInfo($"Kaydedildi: {Path.GetFileName(path)}");
        }
        catch (Exception ex)
        {
            ShowError($"Dosya kaydedilemedi: {ex.Message}");
        }
    }

    private void UpdateState()
    {
        ActiveOperation operation = CurrentOperation;
        bool ttsReady = _tts is not null;
        bool busyWithMic = operation is ActiveOperation.Listening or ActiveOperation.Transcribing;

        (StatusText.Text, StatusBar.Background) = operation switch
        {
            ActiveOperation.Speaking => ("🔊 Metin okunuyor", SpeakingBrush),
            ActiveOperation.SpeechPaused => ("⏸ Okuma duraklatıldı", PausedBrush),
            ActiveOperation.Listening => ("🎙 Dinleniyor – konuşabilirsiniz", ListeningBrush),
            ActiveOperation.Transcribing => ("⏳ Konuşma metne çevriliyor", TranscribingBrush),
            _ => ("Hazır", IdleBrush)
        };

        SpeakButton.IsEnabled = ttsReady && !busyWithMic;
        PauseButton.IsEnabled = operation is ActiveOperation.Speaking or ActiveOperation.SpeechPaused;
        PauseButton.Content = operation == ActiveOperation.SpeechPaused ? "▶ Devam Et" : "⏸ Duraklat";
        StopSpeakingButton.IsEnabled = PauseButton.IsEnabled;
        VoiceBox.IsEnabled = ttsReady;

        ListenButton.IsEnabled = !busyWithMic;
        StopListeningButton.IsEnabled = operation == ActiveOperation.Listening;
        ClearTranscriptButton.IsEnabled = !busyWithMic;

        if (operation != ActiveOperation.Listening)
            ElapsedText.Text = "";
    }

    private void ShowInfo(string text) => ShowMessage(text, InfoBrush);

    private void ShowError(string text) => ShowMessage(text, ErrorBrush);

    private void ShowMessage(string text, IBrush brush)
    {
        MessageText.Text = text;
        MessageText.Foreground = brush;
    }
}

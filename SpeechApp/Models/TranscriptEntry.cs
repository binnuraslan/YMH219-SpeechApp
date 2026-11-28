namespace SpeechApp.Models;

/// <summary>Konuşma tanımanın bir sonucu.</summary>
public sealed record TranscriptEntry(DateTime Time, TimeSpan Duration, string Text)
{
    public override string ToString() => $"[{Time:HH:mm:ss}] ({Duration.TotalSeconds:0.0} sn) {Text}";
}

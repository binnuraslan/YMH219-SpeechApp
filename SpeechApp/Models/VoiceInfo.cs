namespace SpeechApp.Models;

/// <summary>İşletim sisteminde kurulu bir okuma sesi.</summary>
public sealed record VoiceInfo(string Name, string Culture)
{
    public bool IsTurkish => Culture.StartsWith("tr", StringComparison.OrdinalIgnoreCase);

    public override string ToString() => $"{Name} ({Culture})";
}

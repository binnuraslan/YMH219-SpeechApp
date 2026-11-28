namespace SpeechApp.Services;

/// <summary>Kullanıcıya gösterilecek anlaşılır ses servisi hatası.</summary>
public sealed class SpeechServiceException : Exception
{
    public SpeechServiceException(string message, Exception? innerException = null) : base(message, innerException)
    {
    }
}

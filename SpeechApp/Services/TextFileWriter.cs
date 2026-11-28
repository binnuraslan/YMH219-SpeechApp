using System.Text;

namespace SpeechApp.Services;

/// <summary>Metni BOM'lu UTF-8 olarak kaydeder; Türkçe karakterler Not Defteri'nde de doğru görünür.</summary>
public sealed class TextFileWriter
{
    public void Save(string path, string content)
    {
        File.WriteAllText(path, content, new UTF8Encoding(true));
    }
}

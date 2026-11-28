namespace SpeechApp.Models;

/// <summary>Mikrofondan alınmış tek kanallı ses kaydı.</summary>
public sealed class AudioClip
{
    public AudioClip(float[] samples, int sampleRate)
    {
        if (sampleRate <= 0)
            throw new ArgumentOutOfRangeException(nameof(sampleRate));

        Samples = samples;
        SampleRate = sampleRate;
    }

    /// <summary>-1 ile 1 arasındaki ses örnekleri.</summary>
    public float[] Samples { get; }

    public int SampleRate { get; }

    public TimeSpan Duration => TimeSpan.FromSeconds((double)Samples.Length / SampleRate);

    /// <summary>En yüksek ses seviyesi (0-1). Sessiz kayıtları ayırt etmek için kullanılır.</summary>
    public float Peak => Samples.Length == 0 ? 0 : Samples.Max(Math.Abs);

    /// <summary>
    /// Kısık kaydın sesini, en yüksek seviye hedefe ulaşacak şekilde yükseltir.
    /// Gürültünün aşırı büyümemesi için kazanç sınırlıdır.
    /// </summary>
    public AudioClip Normalize(float targetPeak = 0.9f, float maxGain = 30f)
    {
        float peak = Peak;
        if (peak <= 0 || peak >= targetPeak)
            return this;

        float gain = Math.Min(targetPeak / peak, maxGain);
        return new AudioClip(Samples.Select(sample => sample * gain).ToArray(), SampleRate);
    }

    /// <summary>Seviyeyi (0-1) desibele çevirir. 1 = 0 dB, 0.01 = -40 dB.</summary>
    public static double ToDecibels(float level) => level <= 0 ? double.NegativeInfinity : 20 * Math.Log10(level);

    /// <summary>Kaydı başka bir örnekleme hızına çevirir (doğrusal ara değerleme).</summary>
    public AudioClip Resample(int targetRate)
    {
        if (targetRate == SampleRate || Samples.Length == 0)
            return new AudioClip(Samples, targetRate);

        int length = (int)((long)Samples.Length * targetRate / SampleRate);
        var result = new float[length];
        double step = (double)SampleRate / targetRate;

        for (int i = 0; i < length; i++)
        {
            double position = i * step;
            int index = (int)position;
            double fraction = position - index;
            float current = Samples[Math.Min(index, Samples.Length - 1)];
            float next = Samples[Math.Min(index + 1, Samples.Length - 1)];
            result[i] = (float)(current + (next - current) * fraction);
        }

        return new AudioClip(result, targetRate);
    }
}

using System;

/// <summary>
/// Гул двигателя антиматерии (2026-12-23): низкие тона магнитов с медленными биениями, тихий звон колец и немного шума
/// струи. Считается программой, чужих записей нет. Выбран автором на слух: хор, плазма и поющий луч без баса отвергнуты.
/// Общий у плагина и пробы PartShots.Sound. Только C# 7.3, без Unity.
/// </summary>
public static class DriveSound
{
    public const int Rate = 44100, Seconds = 8;

    // На малой тяге гул тише и ниже. Общие для игры и пробы, чтобы проба не врала.
    public static float Volume(float level) => level <= 0 ? 0 : (float)Math.Min(1, level * 10) * (0.35f + 0.65f * level);
    public static float Pitch(float level) => 0.75f + 0.30f * level;

    /// <summary>Петля без щелчка: все частоты кратны 1/8 Гц, шум сведён концом в начало.</summary>
    public static float[] Loop()
    {
        const int length = Rate * Seconds, overlap = Rate / 2;
        // Частота, громкость. Пары рядом дают биения; тона выше 200 Гц нужны колонкам, которые не играют бас.
        double[,] tones =
        {
            { 55, 0.50 }, { 55.5, 0.34 }, { 82.5, 0.26 }, { 110, 0.30 }, { 110.625, 0.22 }, { 165, 0.16 },
            { 220, 0.13 }, { 221, 0.10 }, { 330.25, 0.07 }, { 440, 0.045 }, { 441.5, 0.04 }, { 660.75, 0.022 }, { 883, 0.012 },
        };
        var noise = new double[length + overlap];
        var random = new Random(2312);
        double low = 0, slow = 0;
        for (int i = 0; i < noise.Length; i++)
        {
            low += 0.05 * (random.NextDouble() * 2 - 1 - low);
            slow += 0.004 * (low - slow);
            noise[i] = low - slow;
        }
        var data = new float[length];
        double peak = 0;
        for (int i = 0; i < length; i++)
        {
            double t = i / (double)Rate, sum = 0;
            for (int k = 0; k < tones.GetLength(0); k++) sum += tones[k, 1] * Math.Sin(2 * Math.PI * tones[k, 0] * t + k * 1.7);
            double n = noise[i];
            if (i < overlap)
            {
                // По корню: у несвязанных шумов складывается мощность, и громкость на стыке не проседает.
                double w = i / (double)overlap;
                n = n * Math.Sqrt(w) + noise[length + i] * Math.Sqrt(1 - w);
            }
            sum += n * 0.9 * (1 + 0.25 * Math.Sin(2 * Math.PI * 0.375 * t));
            data[i] = (float)Math.Tanh(sum * 0.9);
            peak = Math.Max(peak, Math.Abs(data[i]));
        }
        for (int i = 0; i < length; i++) data[i] *= (float)(0.9 / peak);
        return data;
    }
}

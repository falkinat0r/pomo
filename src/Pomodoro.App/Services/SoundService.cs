using System.IO;
using System.Media;
using Pomodoro.Core.Persistence;

namespace Pomodoro.App.Services;

/// <summary>
/// Akustische Phase-Signale. Die Chimes werden zur Laufzeit als WAV-Dateien
/// generiert (keine eingebetteten Assets, offline, deterministisch) und über
/// <see cref="SoundPlayer"/> abgespielt.
/// </summary>
public sealed class SoundService
{
    private readonly string _focusFile;
    private readonly string _breakFile;
    private SoundPlayer? _focusPlayer;
    private SoundPlayer? _breakPlayer;

    public SoundService()
    {
        Directory.CreateDirectory(AppPaths.TempDirectory);
        _focusFile = Path.Combine(AppPaths.TempDirectory, "chime-focus.wav");
        _breakFile = Path.Combine(AppPaths.TempDirectory, "chime-break.wav");

        EnsureFile(_focusFile, Chime.CreateAscendingChimeWav());
        EnsureFile(_breakFile, Chime.CreateDescendingChimeWav());
    }

    public void PlayFocusEnd() => Play(ref _focusPlayer, _focusFile);

    public void PlayBreakEnd() => Play(ref _breakPlayer, _breakFile);

    private void Play(ref SoundPlayer? player, string file)
    {
        try
        {
            // SoundPlayer liest asynchron: Die Referenz wird pro Kanal gehalten
            // (ein paar KB), damit Wiedergaben sich nicht gegenseitig stören.
            player ??= new SoundPlayer(file);
            player.Play();
        }
        catch
        {
            // Sound ist nie kritisch – Fehler werden still verschluckt.
        }
    }

    private static void EnsureFile(string path, byte[] wav)
    {
        // Nur (neu) schreiben, wenn Inhalt fehlt – Startzeit minimieren.
        if (File.Exists(path) && new FileInfo(path).Length == wav.Length)
            return;
        File.WriteAllBytes(path, wav);
    }
}

/// <summary>Erzeugt kurzes, weiches Zwei-Noten-Chime als WAV-Bytefolge (22 kHz, 16-bit, Mono).</summary>
internal static class Chime
{
    private const int SampleRate = 22050;

    /// <summary>Fokus-Ende: aufsteigend (A5 → E6).</summary>
    public static byte[] CreateAscendingChimeWav() => CreateChime(880.0, 1318.5, 420, 200);

    /// <summary>Pausen-Ende: absteigend (E5 → A4).</summary>
    public static byte[] CreateDescendingChimeWav() => CreateChime(659.3, 440.0, 420, 200);

    private static byte[] CreateChime(double fromHz, double toHz, int firstMs, int secondMs)
    {
        var samples = new List<short>(SampleRate * 2);

        AppendTone(samples, fromHz, fromHz, firstMs, gain: 1.0);
        AppendTone(samples, toHz, toHz, secondMs, gain: 0.8);

        var wav = new List<byte>(44 + samples.Count * 2);
        // RIFF-Kopf
        WriteInt32(wav, 0); // Größe wird nachgesetzt
        WriteAscii(wav, "WAVEfmt ");
        WriteInt32(wav, 16); // fmt-Größe
        WriteInt16(wav, 1);  // PCM
        WriteInt16(wav, 1);  // Mono
        WriteInt32(wav, SampleRate);
        WriteInt32(wav, SampleRate * 2); // ByteRate
        WriteInt16(wav, 2);             // BlockAlign
        WriteInt16(wav, 16);            // Bits
        WriteAscii(wav, "data");
        WriteInt32(wav, samples.Count * 2);
        foreach (var s in samples)
        {
            wav.Add((byte)(s & 0xFF));
            wav.Add((byte)((s >> 8) & 0xFF));
        }

        // RIFF-Größe = 36 + Datenlänge
        var riffSize = 36 + samples.Count * 2;
        for (int i = 0; i < 4; i++)
            wav[4 + i] = (byte)((riffSize >> (8 * i)) & 0xFF);

        return wav.ToArray();
    }

    private static void AppendTone(List<short> samples, double fromHz, double toHz, int durationMs, double gain)
    {
        int count = (int)(SampleRate * durationMs / 1000.0);
        double phase = 0;

        for (int i = 0; i < count; i++)
        {
            double t = (double)i / count;
            // Gleitende Frequenz + sanfter An/Aus-Klang (Hüllkurve)
            double freq = fromHz + (toHz - fromHz) * t;
            phase += 2.0 * Math.PI * freq / SampleRate;

            double envelope = Math.Min(1.0, i / (double)(count / 12));          // Attack
            envelope *= Math.Min(1.0, (count - i) / (double)(count / 4));      // Release
            double value = Math.Sin(phase) * gain * envelope * 0.4;

            samples.Add((short)(value * short.MaxValue));
        }
    }

    private static void WriteInt32(List<byte> data, int value)
    {
        data.Add((byte)(value & 0xFF));
        data.Add((byte)((value >> 8) & 0xFF));
        data.Add((byte)((value >> 16) & 0xFF));
        data.Add((byte)((value >> 24) & 0xFF));
    }

    private static void WriteInt16(List<byte> data, int value)
    {
        data.Add((byte)(value & 0xFF));
        data.Add((byte)((value >> 8) & 0xFF));
    }

    private static void WriteAscii(List<byte> data, string text)
    {
        foreach (var c in text)
            data.Add((byte)c);
    }
}

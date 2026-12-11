using System.Text.Json;
using System.Text.Json.Serialization;

namespace Pomodoro.Core.Persistence;

/// <summary>
/// Minimaler, robuster JSON-Persistenz-Helfer (System.Text.Json, keine Abhängigkeiten).
/// Schreibzugriff erfolgt ausschließlich in das Benutzerprofil (%LOCALAPPDATA%);
/// Schreibrechte im Programmverzeichnis werden nicht benötigt.
/// Korrupte Dateien werden nicht überschrieben, sondern als <c>*.corrupt-*</c> umbenannt.
/// </summary>
public static class JsonStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static T Load<T>(string path, T fallback) where T : class
    {
        try
        {
            if (!File.Exists(path))
                return fallback;
            var json = File.ReadAllText(path);
            var value = JsonSerializer.Deserialize<T>(json, Options);
            return value ?? fallback;
        }
        catch (Exception)
        {
            // Datei lesen/deserialisieren nicht möglich → Standardwerte, alte Datei aufbewahren.
            try
            {
                string backup = $"{path}.corrupt-{DateTime.Now:yyyyMMddHHmmss}";
                File.Move(path, backup);
            }
            catch
            {
                // Backup-Problem ignorieren (Datei ist ohnehin lesbar genug für Default).
            }
            return fallback;
        }
    }

    /// <summary>
    /// Atomares Schreiben: Temp-Datei + Move (keine halben Dateien bei Abbruch).
    /// Kurze Retries schützen vor transienten Sperren (z. B. Virenscanner-Handles).
    /// </summary>
    public static void Save<T>(string path, T value) where T : class
    {
        var dir = Path.GetDirectoryName(path);
        if (dir is not null)
            Directory.CreateDirectory(dir);

        var json = JsonSerializer.Serialize(value, Options);
        var temp = $"{path}.tmp-{Guid.NewGuid():N}";
        File.WriteAllText(temp, json);

        for (int attempt = 0; ; attempt++)
        {
            try
            {
                File.Move(temp, path, overwrite: true);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < 5)
            {
                Thread.Sleep(30 * (attempt + 1));
            }
        }
    }
}

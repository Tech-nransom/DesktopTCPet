using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DesktopTCPet.Services;

public sealed class PetStateStore
{
    public static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _statePath;
    private PetState _state = new();

    public PetStateStore()
    {
        Directory.CreateDirectory(AppFolder);
        _statePath = Path.Combine(AppFolder, "pet-state.json");
    }

    public static string AppFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DesktopTCPet");

    public PetState Load()
    {
        try
        {
            if (File.Exists(_statePath))
            {
                string json = File.ReadAllText(_statePath);
                _state = JsonSerializer.Deserialize<PetState>(json, SerializerOptions) ?? new PetState();
            }
            else
            {
                _state = new PetState();
            }
        }
        catch (Exception)
        {
            // Keep the unreadable file for inspection instead of crashing on start-up.
            TryMove(_statePath, _statePath + ".bad");
            _state = new PetState();
        }

        _state.CustomReminders ??= [];
        _state.Progress ??= new PetProgress();
        _state.Care ??= new CareSettings();
        _state.Care.Water ??= new CareNudge(true, 60);
        _state.Care.Eyes ??= new CareNudge(true, 30);
        _state.Care.Stretch ??= new CareNudge(false, 60);
        foreach (CareNudge nudge in new[] { _state.Care.Water, _state.Care.Eyes, _state.Care.Stretch })
        {
            nudge.Minutes = Math.Clamp(nudge.Minutes, 10, 240);
        }

        if (_state.PetSize is not ("small" or "medium" or "large"))
        {
            _state.PetSize = "medium";
        }
        _state.MeditationMinutes = Math.Clamp(_state.MeditationMinutes, 1, 180);
        _state.BreakReminderMinutes = Math.Clamp(_state.BreakReminderMinutes, 5, 240);
        foreach (CustomReminder reminder in _state.CustomReminders)
        {
            if (reminder.DayMask == 0) reminder.DayMask = 127;
            if (reminder.DurationMinutes <= 0) reminder.DurationMinutes = 3;
        }

        Save();
        return _state;
    }

    public void Save() => WriteAtomic(_statePath, JsonSerializer.Serialize(_state, SerializerOptions));

    public static void WriteAtomic(string path, string contents)
    {
        try
        {
            string temp = path + ".tmp";
            File.WriteAllText(temp, contents);
            File.Move(temp, path, overwrite: true);
        }
        catch (IOException)
        {
            // Another write is in flight or the disk is busy; the next save will catch up.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void TryMove(string from, string to)
    {
        try
        {
            File.Move(from, to, overwrite: true);
        }
        catch (Exception)
        {
        }
    }
}

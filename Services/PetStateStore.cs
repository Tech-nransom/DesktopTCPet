using System.IO;
using System.Text.Json;

namespace DesktopTCPet.Services;

public sealed class PetStateStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };
    private readonly string _statePath;
    private PetState _state = new();

    public PetStateStore()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string appFolder = Path.Combine(appData, "DesktopTCPet");
        Directory.CreateDirectory(appFolder);
        _statePath = Path.Combine(appFolder, "pet-state.json");
    }

    public PetState Load()
    {
        if (!File.Exists(_statePath))
        {
            _state = new PetState();
            Save();
            return _state;
        }

        string json = File.ReadAllText(_statePath);
        _state = JsonSerializer.Deserialize<PetState>(json, SerializerOptions) ?? new PetState();
        return _state;
    }

    public void Save()
    {
        File.WriteAllText(_statePath, JsonSerializer.Serialize(_state, SerializerOptions));
    }
}

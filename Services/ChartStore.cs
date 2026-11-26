using System.IO;
using System.Text.Json;

namespace DesktopTCPet.Services;

/// <summary>A private, per-day record of practice. Kept only on this PC.</summary>
public sealed class DayChart
{
    public double MeditationMinutes { get; set; }
    public int TrafficControlDue { get; set; }
    public int TrafficControlKept { get; set; }
    public bool AmritVela { get; set; }
    public int Water { get; set; }
    public int EyeRests { get; set; }
    public int Stretches { get; set; }
    public int? Rating { get; set; }
    public string? Note { get; set; }
}

public sealed class ChartStore
{
    private readonly string _path = Path.Combine(PetStateStore.AppFolder, "chart.json");
    private Dictionary<string, DayChart> _days = [];

    public ChartStore()
    {
        try
        {
            if (File.Exists(_path))
            {
                _days = JsonSerializer.Deserialize<Dictionary<string, DayChart>>(File.ReadAllText(_path), PetStateStore.SerializerOptions) ?? [];
            }
        }
        catch (Exception)
        {
            _days = [];
        }
    }

    public event Action? Changed;

    public DayChart Today => Get(DateOnly.FromDateTime(DateTime.Now));

    public DayChart Get(DateOnly date)
    {
        string key = date.ToString("yyyy-MM-dd");
        if (!_days.TryGetValue(key, out DayChart? day))
        {
            day = new DayChart();
            _days[key] = day;
        }

        return day;
    }

    public DayChart? Peek(DateOnly date) => _days.GetValueOrDefault(date.ToString("yyyy-MM-dd"));

    public void AddMeditation(double minutes) => Update(d => d.MeditationMinutes += minutes);

    public void TrafficControlOffered() => Update(d => d.TrafficControlDue++);

    public void TrafficControlKept() => Update(d =>
    {
        d.TrafficControlKept++;
        d.TrafficControlDue = Math.Max(d.TrafficControlDue, d.TrafficControlKept);
    });

    public void CareDone(CareKind kind) => Update(d =>
    {
        switch (kind)
        {
            case CareKind.Water: d.Water++; break;
            case CareKind.Eyes: d.EyeRests++; break;
            default: d.Stretches++; break;
        }
    });

    public void AmritVelaAttended() => Update(d => d.AmritVela = true);

    public void SetCheckIn(int? rating, string? note) => Update(d =>
    {
        d.Rating = rating;
        d.Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    });

    private void Update(Action<DayChart> change)
    {
        change(Today);
        PetStateStore.WriteAtomic(_path, JsonSerializer.Serialize(_days, PetStateStore.SerializerOptions));
        Changed?.Invoke();
    }
}

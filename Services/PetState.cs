namespace DesktopTCPet.Services;

public sealed class PetState
{
    public double WindowLeft { get; set; } = 80;
    public double WindowTop { get; set; } = 80;
    public int BreakReminderMinutes { get; set; } = 45;
    public bool BreakRemindersEnabled { get; set; } = true;
    public bool PlayMusicOnBreak { get; set; } = true;
    public string? MeditationMusicPath { get; set; }
    public List<CustomReminder> CustomReminders { get; set; } = [];
    public PetProgress Progress { get; set; } = new();
}

public sealed class PetProgress
{
    public int BreaksReminded { get; set; }
    public DateTime LastBreakReminderUtc { get; set; } = DateTime.MinValue;
}

public sealed class CustomReminder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "Custom reminder";
    public string TimeOfDay { get; set; } = "09:00";
    public int DayMask { get; set; } = 127;
    public bool Enabled { get; set; } = true;
    public bool StartMeditation { get; set; } = true;
    public bool PlayMusic { get; set; } = true;
    public bool ShowPrompt { get; set; } = true;
    public string Prompt { get; set; } = "Pause. Breathe. Return softly.";
    public bool UseDefaultMusic { get; set; } = true;
    public string? CustomMusicPath { get; set; }
    public DateOnly? LastTriggeredDate { get; set; }

    public bool RunsOn(DayOfWeek dayOfWeek)
    {
        int bit = dayOfWeek switch
        {
            DayOfWeek.Monday => 1,
            DayOfWeek.Tuesday => 2,
            DayOfWeek.Wednesday => 4,
            DayOfWeek.Thursday => 8,
            DayOfWeek.Friday => 16,
            DayOfWeek.Saturday => 32,
            DayOfWeek.Sunday => 64,
            _ => 0
        };

        return (DayMask & bit) != 0;
    }
}

namespace DesktopTCPet.Services;

public sealed class PetState
{
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }

    /// <summary>Regular (interval) Traffic Control pauses.</summary>
    public int BreakReminderMinutes { get; set; } = 45;
    public bool BreakRemindersEnabled { get; set; } = true;
    public bool PlayMusicOnBreak { get; set; } = false;

    /// <summary>Null means "use the default music".</summary>
    public string? MeditationMusicPath { get; set; }

    public int MeditationMinutes { get; set; } = 3;
    public bool GuidedThoughts { get; set; } = true;
    public string Language { get; set; } = "en";

    /// <summary>Gentle wellbeing nudges: water, eye rest, stretch.</summary>
    public CareSettings Care { get; set; } = new();

    /// <summary>While set and in the future, pauses and nudges stay quiet.</summary>
    public DateTime? QuietUntilUtc { get; set; }

    /// <summary>No pauses or nudges between 10 PM and 6 AM (Amrit Vela and fixed reminders still run).</summary>
    public bool QuietAtNight { get; set; } = true;

    public bool SoundEffects { get; set; } = true;

    /// <summary>small / medium / large</summary>
    public string PetSize { get; set; } = "medium";

    public List<CustomReminder> CustomReminders { get; set; } = [];
    public PetProgress Progress { get; set; } = new();

    /// <summary>The user asked for quiet ("Quiet for 1 hour" etc.).</summary>
    public bool IsQuietByChoice => QuietUntilUtc is DateTime until && until > DateTime.UtcNow;

    public bool IsNightQuiet(DateTime nowLocal) => QuietAtNight && (nowLocal.Hour >= 22 || nowLocal.Hour < 6);
}

public enum CareKind
{
    Water,
    Eyes,
    Stretch
}

public sealed class CareNudge
{
    public CareNudge()
    {
    }

    public CareNudge(bool enabled, int minutes)
    {
        Enabled = enabled;
        Minutes = minutes;
    }

    public bool Enabled { get; set; }
    public int Minutes { get; set; } = 60;
}

public sealed class CareSettings
{
    public CareNudge Water { get; set; } = new(true, 60);
    public CareNudge Eyes { get; set; } = new(true, 30);
    // Breaking up sitting every 30–45 min with light movement is better supported than standing alone.
    public CareNudge Stretch { get; set; } = new(true, 45);

    public CareNudge For(CareKind kind) => kind switch
    {
        CareKind.Water => Water,
        CareKind.Eyes => Eyes,
        _ => Stretch
    };
}

public sealed class PetProgress
{
    public int BreaksReminded { get; set; }
    public DateTime LastBreakReminderUtc { get; set; } = DateTime.MinValue;
}

public enum ReminderKind
{
    Custom,
    TrafficControl,
    AmritVela,
    CheckIn
}

public sealed class CustomReminder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public ReminderKind Kind { get; set; } = ReminderKind.Custom;
    public string Name { get; set; } = "Custom reminder";
    public string TimeOfDay { get; set; } = "09:00";
    public int DayMask { get; set; } = 127;
    public bool Enabled { get; set; } = true;
    public bool StartMeditation { get; set; } = true;
    public bool PlayMusic { get; set; } = true;
    public bool ShowPrompt { get; set; } = true;
    public string Prompt { get; set; } = "";
    public bool UseDefaultMusic { get; set; } = true;
    public string? CustomMusicPath { get; set; }
    public int DurationMinutes { get; set; } = 3;
    public DateOnly? LastTriggeredDate { get; set; }

    public bool TryGetTime(out TimeSpan time) =>
        TimeSpan.TryParse(TimeOfDay, out time) && time >= TimeSpan.Zero && time < TimeSpan.FromDays(1);

    public bool RunsOn(DayOfWeek dayOfWeek) => (DayMask & DayBit(dayOfWeek)) != 0;

    public static int DayBit(DayOfWeek dayOfWeek) => dayOfWeek switch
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

    /// <summary>
    /// A reminder created or edited after its time has already passed today should not fire
    /// immediately; it starts from the next occurrence.
    /// </summary>
    public void SkipTodayIfPassed()
    {
        if (TryGetTime(out TimeSpan time) && DateTime.Now.TimeOfDay >= time)
        {
            LastTriggeredDate = DateOnly.FromDateTime(DateTime.Now);
        }
        else
        {
            LastTriggeredDate = null;
        }
    }
}

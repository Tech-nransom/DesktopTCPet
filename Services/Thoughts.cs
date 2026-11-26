namespace DesktopTCPet.Services;

/// <summary>
/// The pet's words. Edit freely: each line is an (English, Hindi) pair.
/// Meditation thoughts are shown in order, so they form a gentle arc.
/// </summary>
public static class Thoughts
{
    private static readonly (string En, string Hi)[] MeditationLines =
    [
        ("I am a soul, a point of light.", "मैं आत्मा हूँ, एक ज्योति बिंदु।"),
        ("Seated in the centre of the forehead, I sparkle like a star.", "भृकुटी के मध्य, मैं सितारे की तरह चमकती ज्योति हूँ।"),
        ("My original nature is peace.", "मेरा स्वधर्म शान्ति है।"),
        ("I am a peaceful soul.", "मैं शान्त स्वरूप आत्मा हूँ।"),
        ("Beyond the body, beyond sound…", "देह से परे, आवाज़ से परे…"),
        ("I remember the Supreme Soul, the Ocean of Peace.", "मैं शान्ति के सागर, परमपिता परमात्मा को याद करती आत्मा हूँ।"),
        ("Rays of peace and love fall on me.", "शान्ति और प्रेम की किरणें मुझ पर पड़ रही हैं।"),
        ("These rays spread to the whole world.", "ये किरणें सारे विश्व में फैल रही हैं।"),
        ("I am a pure soul, a child of God.", "मैं पवित्र आत्मा हूँ, परमात्मा की संतान।"),
        ("Silence. Just be.", "मौन… बस स्थित रहें।"),
    ];

    private static readonly (string En, string Hi)[] ClosingLines =
    [
        ("Om Shanti. Carry this peace with you.", "ओम शान्ति। यह शान्ति साथ लेकर चलें।"),
        ("Om Shanti. Welcome back.", "ओम शान्ति। स्वागत है।"),
        ("Stay light, stay soul-conscious.", "हल्के रहें, आत्म-अभिमानी रहें।"),
        ("Keep the One in your heart as you work.", "कर्म करते हुए एक की याद दिल में रखें।"),
    ];

    private static readonly (string En, string Hi)[] PetLines =
    [
        ("Tiny pause, deep peace.", "छोटा सा विराम, गहरी शान्ति।"),
        ("The light is ready when you are.", "ज्योति तैयार है, जब आप तैयार हों।"),
        ("Remember: I am a soul.", "याद रखें: मैं आत्मा हूँ।"),
        ("You are a shining spotless diamond!", "आप एक चमकता हुआ, बेदाग हीरा हैं!"),
        ("Don't forget, Baba always loves you!", "याद रखें, बाबा आपको सदा प्यार करते हैं!"),
        ("Om Shanti.", "ओम शान्ति।"),
        ("Remember the One, and be light.", "एक की याद में रहें, हल्के रहें।"),
        ("Every second is a chance to remember.", "हर सेकंड याद करने का अवसर है।"),
    ];

    private static readonly (string En, string Hi)[] WaterLines =
    [
        ("Time for a glass of water.", "एक गिलास पानी पीने का समय।"),
        ("A few sips of water? The body is the soul's instrument — look after it.", "थोड़ा पानी पी लें? शरीर आत्मा का साधन है, इसका ध्यान रखें।"),
        ("Let's have some water, slowly and peacefully.", "आइए धीरे-धीरे, शान्ति से पानी पिएँ।"),
    ];

    private static readonly (string En, string Hi)[] EyeLines =
    [
        ("Rest your eyes: look at something far away for 20 seconds.", "आँखों को आराम दें: 20 सेकंड दूर किसी चीज़ को देखें।"),
        ("Your eyes have worked hard. Shall we look into the distance for a moment?", "आँखें बहुत काम कर चुकी हैं। थोड़ी देर दूर देखें?"),
    ];

    private static readonly (string En, string Hi)[] StretchLines =
    [
        ("Time to stretch: stand up, roll your shoulders, take a few steps.", "थोड़ा खिंचाव: खड़े हों, कंधे घुमाएँ, कुछ कदम चलें।"),
        ("Sit tall, relax your shoulders, loosen your neck gently.", "सीधे बैठें, कंधे ढीले करें, गर्दन को धीरे से घुमाएँ।"),
        ("Stand up for a minute and stretch your arms up high.", "एक मिनट खड़े होकर हाथों को ऊपर तक फैलाएँ।"),
    ];

    private static readonly Random Random = new();

    public static string Care(CareKind kind)
    {
        (string En, string Hi)[] lines = kind switch
        {
            CareKind.Water => WaterLines,
            CareKind.Eyes => EyeLines,
            _ => StretchLines
        };
        return Pick(lines[Random.Next(lines.Length)]);
    }

    public static int MeditationCount => MeditationLines.Length;

    public static string Meditation(int index) => Pick(MeditationLines[index % MeditationLines.Length]);

    public static string Closing() => Pick(ClosingLines[Random.Next(ClosingLines.Length)]);

    public static string PetLine(string? avoid = null)
    {
        string line;
        do
        {
            line = Pick(PetLines[Random.Next(PetLines.Length)]);
        }
        while (line == avoid && PetLines.Length > 1);

        return line;
    }

    private static string Pick((string En, string Hi) line) => L.IsHindi ? line.Hi : line.En;
}

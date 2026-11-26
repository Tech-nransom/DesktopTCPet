using System.Windows.Markup;

namespace DesktopTCPet.Services;

/// <summary>All built-in text, in English and Hindi. Switch with <see cref="Lang"/>.</summary>
public static class L
{
    public static string Lang { get; set; } = "en";

    public static bool IsHindi => Lang == "hi";

    public static string T(string key)
    {
        if (Table.TryGetValue(key, out (string En, string Hi) text))
        {
            return IsHindi ? text.Hi : text.En;
        }

        return key;
    }

    public static string F(string key, params object[] args) => string.Format(T(key), args);

    /// <summary>The text for a key in every language (used to recognise default wording).</summary>
    public static IEnumerable<string> AllLanguages(string key)
    {
        if (Table.TryGetValue(key, out (string En, string Hi) text))
        {
            yield return text.En;
            yield return text.Hi;
        }
    }

    public static string Minutes(double minutes) =>
        minutes <= 0.01 ? F("n_min", 0) : minutes < 1 ? T("lt_one_min") : F("n_min", Math.Round(minutes));

    private static readonly Dictionary<string, (string En, string Hi)> Table = new()
    {
        // Pet menu
        ["menu_meditate"] = ("Meditate now", "अभी योग करें"),
        ["menu_with_music"] = ("With music", "संगीत के साथ"),
        ["menu_silent"] = ("In silence", "मौन में"),
        ["menu_length"] = ("Length", "अवधि"),
        ["menu_stop"] = ("Return from meditation", "योग से लौटें"),
        ["menu_music"] = ("Music", "संगीत"),
        ["menu_play"] = ("Play music", "संगीत चलाएँ"),
        ["menu_pause"] = ("Pause music", "संगीत रोकें"),
        ["menu_resume"] = ("Resume music", "संगीत फिर चलाएँ"),
        ["menu_stop_music"] = ("Stop music", "संगीत बंद करें"),
        ["menu_choose_song"] = ("Choose a song…", "गीत चुनें…"),
        ["menu_default_song"] = ("Use the default music", "डिफ़ॉल्ट संगीत"),
        ["menu_music_on_pause"] = ("Play music on pauses", "विराम पर संगीत चलाएँ"),
        ["menu_tc"] = ("Traffic Control", "ट्रैफ़िक कंट्रोल"),
        ["menu_pause_now"] = ("Pause now", "अभी विराम लें"),
        ["menu_snooze"] = ("Remind me in {0} min", "{0} मिनट बाद याद दिलाएँ"),
        ["menu_regular"] = ("Regular pauses", "नियमित विराम"),
        ["menu_every"] = ("Every {0} minutes", "हर {0} मिनट"),
        ["menu_next_pause"] = ("Next pause in {0}", "अगला विराम {0} में"),
        ["menu_fixed_times"] = ("Fixed times…", "निश्चित समय…"),
        ["menu_reminders"] = ("Daily reminders…", "दैनिक रिमाइंडर…"),
        ["menu_chart"] = ("Today's chart…", "आज का चार्ट…"),
        ["menu_care"] = ("Care for the body", "शरीर का ध्यान"),
        ["menu_water"] = ("Water", "पानी"),
        ["menu_eyes"] = ("Eye rest", "आँखों का आराम"),
        ["menu_stretch"] = ("Stretch", "खिंचाव"),
        ["menu_water_now"] = ("Have a glass with me", "मेरे साथ पानी पिएँ"),
        ["menu_eyes_now"] = ("Eye exercise now (35 s)", "अभी आँखों का व्यायाम (35 सेकंड)"),
        ["menu_stretch_now"] = ("Stretch with me now (25 s)", "अभी मेरे साथ खिंचाव (25 सेकंड)"),
        ["menu_care_remind"] = ("Remind me", "याद दिलाएँ"),
        ["menu_care_next"] = ("Next in {0}", "अगला {0} में"),
        ["menu_care_quiet"] = ("Resting during quiet time", "शान्त समय में विश्राम"),
        ["menu_quiet"] =("Quiet time", "शान्त समय"),
        ["menu_quiet_for"] = ("Quiet for {0}", "{0} के लिए शान्त"),
        ["menu_quiet_1h"] = ("Quiet for 1 hour", "1 घंटे के लिए शान्त"),
        ["menu_quiet_2h"] = ("Quiet for 2 hours", "2 घंटे के लिए शान्त"),
        ["menu_quiet_today"] = ("Quiet for the rest of today", "आज बाकी दिन शान्त"),
        ["menu_quiet_until"] = ("Quiet until {0}", "{0} तक शान्त"),
        ["menu_quiet_end"] = ("Resume reminders", "रिमाइंडर फिर शुरू करें"),
        ["menu_quiet_night"] = ("Quiet at night (10 PM – 6 AM)", "रात में शान्त (10 बजे – सुबह 6)"),
        ["menu_size"] = ("Pet size", "आकार"),
        ["size_small"] = ("Small", "छोटा"),
        ["size_medium"] = ("Medium", "मध्यम"),
        ["size_large"] = ("Large", "बड़ा"),
        ["care_water_go"] = ("Drink with me", "साथ में पिएँ"),
        ["care_eyes_start"] = ("Start", "शुरू करें"),
        ["care_stretch_go"] = ("Let's stretch", "चलिए खिंचाव करें"),
        ["care_water_thanks"] = ("Ahh, refreshing! {0} glasses today (≈ {1} L)", "आह, ताज़गी! आज {0} गिलास (≈ {1} लीटर)"),
        ["care_water_drinking"] = ("Glug… glug… ahh!", "गट… गट… आह!"),
        ["eyes_step1"] = ("Look at something far away — 6 metres or more. Let your eyes go soft.", "कुछ दूर, 6 मीटर या उससे आगे देखें। आँखों को ढीला छोड़ दें।"),
        ["eyes_step2"] = ("Close… squeeze gently… open. Full, slow blinks.", "बंद करें… हल्के से दबाएँ… खोलें। पूरी, धीमी पलकें।"),
        ["eyes_step3"] = ("Follow the little light around me.", "मेरे चारों ओर घूमती छोटी ज्योति को देखते रहें।"),
        ["stretch_step1"] = ("Stand up if you can… and reach up high!", "हो सके तो खड़े हो जाएँ… और हाथ ऊपर तक फैलाएँ!"),
        ["stretch_step2"] = ("Lean gently to the left…", "धीरे से बाईं ओर झुकें…"),
        ["stretch_step3"] = ("…and now to the right.", "…और अब दाईं ओर।"),
        ["stretch_step4"] = ("Roll your shoulders, nice and slow.", "कंधों को धीरे-धीरे घुमाएँ।"),
        ["stretch_step5"] = ("Now shake it all out!", "अब पूरे शरीर को ढीला करके हिलाएँ!"),
        ["menu_breathe"] = ("Calm breathing (1 min)", "शान्त श्वास (1 मिनट)"),
        ["breath_in"] = ("Breathe in, slowly…", "धीरे-धीरे साँस अंदर…"),
        ["breath_out"] = ("…and gently out.", "…और धीरे से बाहर।"),
        ["breath_done"] = ("Calm and steady. Om Shanti.", "शान्त और स्थिर। ओम शान्ति।"),
        ["menu_sounds"] = ("Sound effects", "ध्वनि प्रभाव"),
        ["care_eyes_thanks"] = ("Lovely. Eyes refreshed.", "बहुत अच्छे। आँखें ताज़ा हुईं।"),
        ["care_stretch_thanks"] = ("Lovely! Now walk around for a minute — maybe refill your water.", "बहुत अच्छे! अब एक मिनट टहल लें, चाहें तो पानी भर लाएँ।"),
        ["care_on"] = ("I'll remind you.", "याद दिलाया जाएगा।"),
        ["care_off"] = ("Okay, no more reminders for this.", "ठीक है, इसके रिमाइंडर बंद।"),
        ["care_interval_set"] = ("I'll remind you every {0} minutes.", "हर {0} मिनट में याद दिलाया जाएगा।"),
        ["quiet_on"] = ("Quiet until {0}. Om Shanti.", "{0} तक शान्त। ओम शान्ति।"),
        ["quiet_off"] = ("Reminders are back on.", "रिमाइंडर फिर से चालू हैं।"),
        ["tray_quiet_1h"] = ("Quiet for 1 hour", "1 घंटे के लिए शान्त"),
        ["tray_quiet_end"] = ("Resume reminders", "रिमाइंडर फिर शुरू करें"),
        ["chart_care"] = ("Water {0} · Eye rests {1} · Stretches {2}", "पानी {0} · आँखों का आराम {1} · खिंचाव {2}"),
        ["menu_thoughts"] = ("Guided thoughts", "मार्गदर्शक संकल्प"),
        ["menu_language"] = ("Language", "भाषा"),
        ["menu_startup"] = ("Start with Windows", "Windows के साथ शुरू करें"),
        ["menu_hide"] = ("Hide", "छिपाएँ"),
        ["menu_show_hide"] = ("Show / hide", "दिखाएँ / छिपाएँ"),
        ["menu_exit"] = ("Exit", "बंद करें"),
        ["n_min"] = ("{0} min", "{0} मिनट"),
        ["lt_one_min"] = ("< 1 min", "< 1 मिनट"),
        ["minutes_label"] = ("{0} minutes", "{0} मिनट"),
        ["minute_label"] = ("1 minute", "1 मिनट"),

        // Bubble
        ["greet"] = ("Om Shanti.", "ओम शान्ति।"),
        ["greet_hint"] = ("Om Shanti. Right-click me for meditation and reminders.", "ओम शान्ति। योग और रिमाइंडर के लिए मुझ पर राइट-क्लिक करें।"),
        ["offer_interval"] = ("Time for a short pause of silence.", "थोड़ा मौन विराम लें।"),
        ["offer_begin"] = ("Begin", "शुरू करें"),
        ["offer_begin_in"] = ("Begin ({0})", "शुरू ({0})"),
        ["offer_later"] = ("Later", "बाद में"),
        ["offer_skip"] = ("Skip", "छोड़ें"),
        ["offer_open_chart"] = ("Open chart", "चार्ट खोलें"),
        ["snoozed"] = ("I'll remind you in {0} minutes.", "{0} मिनट बाद याद दिलाया जाएगा।"),
        ["skipped"] = ("Okay. Stay light.", "ठीक है। हल्के रहें।"),
        ["med_double_click"] = ("Double-click me to return.", "लौटने के लिए मुझ पर डबल-क्लिक करें।"),
        ["med_today"] = ("{0} in remembrance today.", "आज याद में {0}।"),
        ["music_fallback"] = ("That song couldn't play, so I'm using the default music.", "वह गीत नहीं चल सका, डिफ़ॉल्ट संगीत चल रहा है।"),
        ["music_failed"] = ("Music couldn't play on this PC.", "इस PC पर संगीत नहीं चल सका।"),
        ["music_selected"] = ("Music: {0}", "संगीत: {0}"),
        ["music_default"] = ("Using the default music.", "डिफ़ॉल्ट संगीत चालू।"),
        ["interval_set"] = ("Pauses every {0} minutes.", "हर {0} मिनट पर विराम।"),
        ["interval_on"] = ("Regular pauses on.", "नियमित विराम चालू।"),
        ["interval_off"] = ("Regular pauses off.", "नियमित विराम बंद।"),
        ["thoughts_on"] = ("Guided thoughts on.", "मार्गदर्शक संकल्प चालू।"),
        ["thoughts_off"] = ("Silent meditation, no thoughts shown.", "मौन योग, कोई संकल्प नहीं दिखेगा।"),
        ["length_set"] = ("Meditation length: {0}.", "योग की अवधि: {0}।"),
        ["startup_on"] = ("I'll start with Windows.", "Windows के साथ शुरू होगा।"),
        ["startup_off"] = ("I won't start with Windows.", "Windows के साथ शुरू नहीं होगा।"),
        ["startup_failed"] = ("Couldn't change the start-up setting.", "स्टार्ट-अप सेटिंग नहीं बदल सकी।"),
        ["reminders_saved"] = ("Reminders saved.", "रिमाइंडर सहेजे गए।"),
        ["av_morning"] = ("Om Shanti. Good morning, sweet soul.", "ओम शान्ति। सुप्रभात, मीठी आत्मा।"),
        ["tc_prompt"] = ("Traffic Control. Stop, and remember.", "ट्रैफ़िक कंट्रोल। रुकें, और याद करें।"),
        ["custom_prompt"] = ("Pause, and remember: I am a soul.", "रुकें, और याद करें: मैं आत्मा हूँ।"),
        ["checkin_prompt"] = ("How was your remembrance today?", "आज आपकी याद कैसी रही?"),
        ["language_set"] = ("Language: English", "भाषा: हिन्दी"),
        ["tray_tip"] = ("Desktop TCPet", "Desktop TCPet"),
        ["tray_tip_next"] = ("Desktop TCPet · next pause in {0}", "Desktop TCPet · अगला विराम {0} में"),

        // Reminder window
        ["rem_title"] = ("Daily reminders", "दैनिक रिमाइंडर"),
        ["rem_yours"] = ("Your reminders", "आपके रिमाइंडर"),
        ["rem_empty"] = ("No reminders yet.\nAdd Traffic Control times, Amrit Vela, or your own.", "अभी कोई रिमाइंडर नहीं।\nट्रैफ़िक कंट्रोल समय, अमृतवेला, या अपना रिमाइंडर जोड़ें।"),
        ["rem_add_tc"] = ("Traffic Control times", "ट्रैफ़िक कंट्रोल समय"),
        ["rem_add_av"] = ("Amrit Vela", "अमृतवेला"),
        ["rem_add_checkin"] = ("Evening chart", "शाम का चार्ट"),
        ["rem_tc_pick"] = ("Suggested times. Untick any you don't keep, then add. You can edit each one later.", "सुझाए गए समय। जो न रखें उन्हें हटाएँ, फिर जोड़ें। बाद में हर एक बदल सकते हैं।"),
        ["rem_add"] = ("Add", "जोड़ें"),
        ["rem_cancel"] = ("Cancel", "रद्द करें"),
        ["rem_new"] = ("New reminder", "नया रिमाइंडर"),
        ["rem_edit"] = ("Edit reminder", "रिमाइंडर बदलें"),
        ["rem_type"] = ("Type", "प्रकार"),
        ["kind_custom"] = ("Reminder", "रिमाइंडर"),
        ["kind_tc"] = ("Traffic Control", "ट्रैफ़िक कंट्रोल"),
        ["kind_av"] = ("Amrit Vela", "अमृतवेला"),
        ["kind_checkin"] = ("Evening chart", "शाम का चार्ट"),
        ["rem_time"] = ("Time", "समय"),
        ["rem_days"] = ("Days", "दिन"),
        ["rem_everyday"] = ("Every day", "हर दिन"),
        ["rem_weekdays"] = ("Weekdays", "कार्यदिवस"),
        ["rem_weekends"] = ("Weekends", "सप्ताहांत"),
        ["rem_length"] = ("Length", "अवधि"),
        ["rem_minutes"] = ("minutes", "मिनट"),
        ["rem_message"] = ("Message", "संदेश"),
        ["rem_show_message"] = ("Show message", "संदेश दिखाएँ"),
        ["rem_light"] = ("Meditation light", "योग ज्योति"),
        ["rem_play_music"] = ("Play music", "संगीत चलाएँ"),
        ["rem_default_music"] = ("Default music", "डिफ़ॉल्ट संगीत"),
        ["rem_custom_music"] = ("My song", "मेरा गीत"),
        ["rem_choose"] = ("Choose…", "चुनें…"),
        ["rem_save"] = ("Save reminder", "रिमाइंडर सहेजें"),
        ["rem_cancel_edit"] = ("Cancel edit", "बदलाव रद्द करें"),
        ["rem_av_note"] = ("Your PC needs to be awake at this time.", "इस समय आपका PC चालू होना चाहिए।"),
        ["rem_checkin_note"] = ("Opens your daily chart for a quiet self-check.", "शान्त आत्म-जाँच के लिए दैनिक चार्ट खुलेगा।"),
        ["rem_err_time"] = ("Enter a time like 9:00 AM.", "समय ऐसे लिखें: 9:00 AM"),
        ["rem_err_days"] = ("Choose at least one day.", "कम से कम एक दिन चुनें।"),
        ["rem_err_music"] = ("Choose a song, or use the default music.", "गीत चुनें, या डिफ़ॉल्ट संगीत लें।"),
        ["rem_err_length"] = ("Length must be 1 to 180 minutes.", "अवधि 1 से 180 मिनट होनी चाहिए।"),
        ["rem_edit_tip"] = ("Edit", "बदलें"),
        ["rem_delete_tip"] = ("Delete", "हटाएँ"),
        ["rem_toggle_tip"] = ("On / off", "चालू / बंद"),
        ["rem_close"] = ("Close", "बंद करें"),
        ["day_mon"] = ("Mon", "सोम"),
        ["day_tue"] = ("Tue", "मंगल"),
        ["day_wed"] = ("Wed", "बुध"),
        ["day_thu"] = ("Thu", "गुरु"),
        ["day_fri"] = ("Fri", "शुक्र"),
        ["day_sat"] = ("Sat", "शनि"),
        ["day_sun"] = ("Sun", "रवि"),

        // Chart window
        ["chart_title"] = ("Daily chart", "दैनिक चार्ट"),
        ["chart_minutes"] = ("In remembrance", "याद में"),
        ["chart_tc"] = ("Traffic Control", "ट्रैफ़िक कंट्रोल"),
        ["chart_tc_of"] = ("{0} of {1} kept", "{1} में से {0}"),
        ["chart_av"] = ("Amrit Vela", "अमृतवेला"),
        ["chart_av_yes"] = ("Sat in remembrance", "याद में बैठे"),
        ["chart_av_no"] = ("Not today", "आज नहीं"),
        ["chart_question"] = ("How was your remembrance today?", "आज आपकी याद कैसी रही?"),
        ["rating_1"] = ("Scattered", "बिखरी"),
        ["rating_2"] = ("Unsteady", "अस्थिर"),
        ["rating_3"] = ("Steady", "स्थिर"),
        ["rating_4"] = ("Peaceful", "शान्त"),
        ["rating_5"] = ("Powerful", "शक्तिशाली"),
        ["chart_note"] = ("A note for yourself (optional)", "अपने लिए एक नोट (वैकल्पिक)"),
        ["chart_save"] = ("Save", "सहेजें"),
        ["chart_saved"] = ("Saved. Om Shanti.", "सहेजा गया। ओम शान्ति।"),
        ["chart_week"] = ("Last 7 days", "पिछले 7 दिन"),
        ["chart_private"] = ("Private. Kept only on this PC.", "निजी। केवल इसी PC पर रखा जाता है।"),
    };
}

/// <summary>XAML: Text="{l:Loc rem_title}"</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class LocExtension : MarkupExtension
{
    public LocExtension()
    {
    }

    public LocExtension(string key)
    {
        Key = key;
    }

    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider) => L.T(Key);
}

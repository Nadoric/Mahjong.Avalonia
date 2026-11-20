using System.Text.Json;

namespace Mahjong.App.Services
{
    public sealed class UserPreferences
    {
        public int Speed { get; set; } = 1;

        public bool AdvancedAi { get; set; } = true;

        public bool ShowHints { get; set; } = true;

        public bool ConfirmRestart { get; set; } = true;

        public bool SoundEnabled { get; set; } = true;

        public int SoundVolume { get; set; } = 70;

        public VoiceStyle VoiceStyle { get; set; } = VoiceStyle.SweetFemale;

        public int AudioSettingsVersion { get; set; }

        public static string FilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "QingheMahjong",
            "settings.json");

        public static UserPreferences Load(string? filePath = null)
        {
            var path = filePath ?? FilePath;

            try
            {
                if (!File.Exists(path))
                {
                    return new UserPreferences();
                }

                var preferences = JsonSerializer.Deserialize<UserPreferences>(File.ReadAllText(path))
                    ?? new UserPreferences();
                preferences.Speed = Math.Clamp(preferences.Speed, 0, 2);
                preferences.SoundVolume = Math.Clamp(preferences.SoundVolume, 0, 100);

                if (!Enum.IsDefined(preferences.VoiceStyle))
                {
                    preferences.VoiceStyle = VoiceStyle.SweetFemale;
                }

                if (preferences.AudioSettingsVersion < 1)
                {
                    preferences.SoundEnabled = true;
                    preferences.SoundVolume = preferences.SoundVolume > 0 ? preferences.SoundVolume : 70;
                    preferences.Save(path);
                }

                return preferences;
            }
            catch (Exception exception) when (exception is IOException or JsonException
                or UnauthorizedAccessException)
            {
                return new UserPreferences();
            }
        }

        public bool Save(string? filePath = null)
        {
            var path = filePath ?? FilePath;

            try
            {
                AudioSettingsVersion = 1;
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                var temporary = path + ".tmp";
                File.WriteAllText(temporary, JsonSerializer.Serialize(
                    this,
                    new JsonSerializerOptions { WriteIndented = true }));
                File.Move(temporary, path, true);
                return true;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }
    }
}

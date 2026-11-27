using Playnite.SDK;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace TrailerAudioNormalizer
{
    /// <summary>
    /// Small built-in localization (English + Turkish). Falls back to English.
    /// To add a language, add a dictionary below and a check in Init().
    /// </summary>
    internal static class Loc
    {
        // Assigned in Init(); null-checked in Get() because static initializers run in order.
        private static Dictionary<string, string> current;

        public static void Init(IPlayniteAPI api)
        {
            string lang = null;
            try
            {
                // Read via reflection so the plugin also loads on SDK versions without this property.
                var settings = api.ApplicationSettings;
                var prop = settings?.GetType().GetProperty("Language");
                lang = prop?.GetValue(settings) as string;
            }
            catch { }
            if (string.IsNullOrEmpty(lang) || lang.Equals("english", StringComparison.OrdinalIgnoreCase))
            {
                lang = CultureInfo.CurrentUICulture.Name;
            }

            current = lang != null && lang.StartsWith("tr", StringComparison.OrdinalIgnoreCase) ? Tr : En;
        }

        public static string Get(string key)
        {
            string value;
            if (current != null && current.TryGetValue(key, out value)) return value;
            if (En.TryGetValue(key, out value)) return value;
            return key;
        }

        public static string Format(string key, params object[] args)
        {
            return string.Format(CultureInfo.CurrentCulture, Get(key), args);
        }


        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            ["TrailerSection"] = "Trailer Audio",
            ["MenuNormalizeSelected"] = "Normalize trailer audio",
            ["MenuNormalizeAll"] = "Normalize all trailers that are not normalized yet",
            ["FfmpegMissing"] = "ffmpeg.exe was not found.\n\nSet its path in Add-ons → Extension settings → Trailer Audio Normalizer.\nffmpeg can be downloaded from https://ffmpeg.org/download.html",
            ["NoTrailers"] = "No trailer videos found for the selected game(s).\n\nTrailers are downloaded by the Extra Metadata Loader extension.",
            ["NothingToNormalize"] = "All trailers are already normalized.",
            ["ProgressTitle"] = "Normalizing trailer audio...",
            ["ProgressItem"] = "Normalizing trailer audio ({0}/{1})\n{2}",
            ["Summary"] = "Trailer normalization finished.\n\nNormalized: {0}",
            ["SummaryWaiting"] = "Waiting (video was playing): {0}",
            ["SummaryFailed"] = "Failed: {0}",
            ["SummaryPendingNote"] = "Trailers that were playing will be replaced automatically as soon as you select another game.",
            ["SummaryErrors"] = "Errors:",
            ["Cancelled"] = "Cancelled.",
            ["SettingsTrailerHeader"] = "Trailer audio normalization",
            ["SettingsTrailerHelp"] = "Normalizes the audio of trailers downloaded by Extra Metadata Loader with ffmpeg loudnorm. Video is copied, only audio is re-encoded. Runs only when you start it from the menu.",
            ["SettingsFfmpeg"] = "ffmpeg.exe path (leave empty to detect automatically):",
            ["SettingsBrowse"] = "Browse...",
            ["SettingsDetected"] = "Detected: {0}",
            ["SettingsNotDetected"] = "ffmpeg was not detected automatically.",
            ["SettingsLoudness"] = "Target loudness (I, LUFS):",
            ["SettingsTruePeak"] = "True peak (TP, dBTP):",
            ["SettingsLra"] = "Loudness range (LRA):",
            ["SettingsBitrate"] = "Audio bitrate:",
            ["SettingsMicro"] = "Also normalize micro trailers (VideoMicrotrailer.mp4)",
            ["SettingsReset"] = "Reset audio values to defaults",
            ["ErrLoudness"] = "Target loudness must be between -70 and -5.",
            ["ErrTruePeak"] = "True peak must be between -9 and 0.",
            ["ErrLra"] = "Loudness range must be between 1 and 50.",
            ["ErrBitrate"] = "Audio bitrate must look like 192k.",
            ["ErrFfmpeg"] = "The ffmpeg path does not exist.",
        };

        private static readonly Dictionary<string, string> Tr = new Dictionary<string, string>
        {

            ["TrailerSection"] = "Fragman Sesi",
            ["MenuNormalizeSelected"] = "Fragman sesini normalize et",
            ["MenuNormalizeAll"] = "Normalize edilmemiş tüm fragmanları normalize et",

            ["FfmpegMissing"] = "ffmpeg.exe bulunamadı.\n\nYolunu Eklentiler → Eklenti ayarları → Trailer Audio Normalizer bölümünden ayarla.\nffmpeg'i https://ffmpeg.org/download.html adresinden indirebilirsin.",
            ["NoTrailers"] = "Seçilen oyun(lar) için fragman videosu bulunamadı.\n\nFragmanları Extra Metadata Loader eklentisi indirir.",
            ["NothingToNormalize"] = "Tüm fragmanlar zaten normalize edilmiş.",
            ["ProgressTitle"] = "Fragman sesleri normalize ediliyor...",
            ["ProgressItem"] = "Fragman sesi normalize ediliyor ({0}/{1})\n{2}",
            ["Summary"] = "Fragman normalizasyonu bitti.\n\nNormalize edilen: {0}",
            ["SummaryWaiting"] = "Bekleyen (video oynuyordu): {0}",
            ["SummaryFailed"] = "Hata: {0}",
            ["SummaryPendingNote"] = "Oynayan fragmanlar, başka bir oyun seçtiğinde otomatik olarak değiştirilecek.",
            ["SummaryErrors"] = "Hatalar:",
            ["Cancelled"] = "İptal edildi.",
            ["SettingsTrailerHeader"] = "Fragman ses normalizasyonu",
            ["SettingsTrailerHelp"] = "Extra Metadata Loader'ın indirdiği fragmanların sesini ffmpeg loudnorm ile normalize eder. Video kopyalanır, sadece ses yeniden kodlanır. Yalnızca menüden başlattığında çalışır.",
            ["SettingsFfmpeg"] = "ffmpeg.exe yolu (otomatik bulması için boş bırak):",
            ["SettingsBrowse"] = "Gözat...",
            ["SettingsDetected"] = "Bulunan: {0}",
            ["SettingsNotDetected"] = "ffmpeg otomatik olarak bulunamadı.",
            ["SettingsLoudness"] = "Hedef ses yüksekliği (I, LUFS):",
            ["SettingsTruePeak"] = "Gerçek tepe (TP, dBTP):",
            ["SettingsLra"] = "Ses yüksekliği aralığı (LRA):",
            ["SettingsBitrate"] = "Ses bit hızı:",
            ["SettingsMicro"] = "Mikro fragmanları da normalize et (VideoMicrotrailer.mp4)",
            ["SettingsReset"] = "Ses değerlerini varsayılana döndür",
            ["ErrLoudness"] = "Hedef ses yüksekliği -70 ile -5 arasında olmalı.",
            ["ErrTruePeak"] = "Gerçek tepe -9 ile 0 arasında olmalı.",
            ["ErrLra"] = "Ses yüksekliği aralığı 1 ile 50 arasında olmalı.",
            ["ErrBitrate"] = "Ses bit hızı 192k gibi olmalı.",
            ["ErrFfmpeg"] = "ffmpeg yolu bulunamadı.",
        };
    }
}

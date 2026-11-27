using Playnite.SDK;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace TrailerAudioNormalizer
{
    public class PluginSettings : ObservableObject, ISettings
    {
        public const double DefaultLoudness = -31;
        public const double DefaultTruePeak = -4;
        public const double DefaultLra = 5;
        public const string DefaultBitrate = "192k";

        private readonly TrailerAudioNormalizerPlugin plugin;
        private PluginSettings editingClone;

        private string ffmpegPath = string.Empty;
        private double targetLoudness = DefaultLoudness;
        private double truePeak = DefaultTruePeak;
        private double loudnessRange = DefaultLra;
        private string audioBitrate = DefaultBitrate;
        private bool includeMicrotrailers = true;

        public string FfmpegPath { get => ffmpegPath; set => SetValue(ref ffmpegPath, value); }
        public double TargetLoudness { get => targetLoudness; set => SetValue(ref targetLoudness, value); }
        public double TruePeak { get => truePeak; set => SetValue(ref truePeak, value); }
        public double LoudnessRange { get => loudnessRange; set => SetValue(ref loudnessRange, value); }
        public string AudioBitrate { get => audioBitrate; set => SetValue(ref audioBitrate, value); }
        public bool IncludeMicrotrailers { get => includeMicrotrailers; set => SetValue(ref includeMicrotrailers, value); }

        // Needed by LoadPluginSettings<T>
        public PluginSettings() { }

        public PluginSettings(TrailerAudioNormalizerPlugin plugin)
        {
            this.plugin = plugin;
            var saved = plugin.LoadPluginSettings<PluginSettings>();
            if (saved != null)
            {
                CopyFrom(saved);
            }
        }

        private void CopyFrom(PluginSettings other)
        {
            FfmpegPath = other.FfmpegPath ?? string.Empty;
            TargetLoudness = other.TargetLoudness;
            TruePeak = other.TruePeak;
            LoudnessRange = other.LoudnessRange;
            AudioBitrate = string.IsNullOrWhiteSpace(other.AudioBitrate) ? DefaultBitrate : other.AudioBitrate;
            IncludeMicrotrailers = other.IncludeMicrotrailers;
        }

        public void ResetAudioDefaults()
        {
            TargetLoudness = DefaultLoudness;
            TruePeak = DefaultTruePeak;
            LoudnessRange = DefaultLra;
            AudioBitrate = DefaultBitrate;
        }

        public void BeginEdit()
        {
            editingClone = new PluginSettings();
            editingClone.CopyFrom(this);
        }

        public void CancelEdit()
        {
            if (editingClone != null)
            {
                CopyFrom(editingClone);
            }
        }

        public void EndEdit()
        {
            plugin.SavePluginSettings(this);
        }

        public bool VerifySettings(out List<string> errors)
        {
            errors = new List<string>();
            if (TargetLoudness < -70 || TargetLoudness > -5) errors.Add(Loc.Get("ErrLoudness"));
            if (TruePeak < -9 || TruePeak > 0) errors.Add(Loc.Get("ErrTruePeak"));
            if (LoudnessRange < 1 || LoudnessRange > 50) errors.Add(Loc.Get("ErrLra"));
            if (string.IsNullOrWhiteSpace(AudioBitrate) || !Regex.IsMatch(AudioBitrate.Trim(), @"^\d{2,4}k$", RegexOptions.IgnoreCase))
            {
                errors.Add(Loc.Get("ErrBitrate"));
            }
            if (!string.IsNullOrWhiteSpace(FfmpegPath) && !File.Exists(FfmpegPath.Trim()))
            {
                errors.Add(Loc.Get("ErrFfmpeg"));
            }
            return errors.Count == 0;
        }
    }
}

using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace TrailerAudioNormalizer
{
    /// <summary>
    /// Settings page, built in code (no XAML) so the project builds with just "dotnet build".
    /// Playnite sets DataContext to the PluginSettings instance.
    /// </summary>
    public class SettingsView : UserControl
    {
        private readonly TrailerAudioNormalizerPlugin plugin;
        private readonly TextBlock detectedText;

        public SettingsView(TrailerAudioNormalizerPlugin plugin)
        {
            this.plugin = plugin;

            var root = new StackPanel { Margin = new Thickness(20) };

            root.Children.Add(Header(Loc.Get("SettingsTrailerHeader"), false));
            root.Children.Add(Help(Loc.Get("SettingsTrailerHelp")));

            root.Children.Add(Label(Loc.Get("SettingsFfmpeg")));
            var ffmpegRow = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var browse = new Button { Content = Loc.Get("SettingsBrowse"), Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(10, 2, 10, 2) };
            browse.Click += Browse_Click;
            DockPanel.SetDock(browse, Dock.Right);
            ffmpegRow.Children.Add(browse);
            var ffmpegBox = new TextBox();
            ffmpegBox.SetBinding(TextBox.TextProperty, new Binding(nameof(PluginSettings.FfmpegPath)) { UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
            ffmpegBox.LostFocus += (s, e) => UpdateDetected();
            ffmpegRow.Children.Add(ffmpegBox);
            root.Children.Add(ffmpegRow);

            detectedText = new TextBlock { Opacity = 0.7, Margin = new Thickness(0, 0, 0, 10), TextWrapping = TextWrapping.Wrap };
            root.Children.Add(detectedText);

            root.Children.Add(NumberRow(Loc.Get("SettingsLoudness"), nameof(PluginSettings.TargetLoudness)));
            root.Children.Add(NumberRow(Loc.Get("SettingsTruePeak"), nameof(PluginSettings.TruePeak)));
            root.Children.Add(NumberRow(Loc.Get("SettingsLra"), nameof(PluginSettings.LoudnessRange)));
            root.Children.Add(NumberRow(Loc.Get("SettingsBitrate"), nameof(PluginSettings.AudioBitrate)));
            root.Children.Add(Check(Loc.Get("SettingsMicro"), nameof(PluginSettings.IncludeMicrotrailers)));

            var reset = new Button
            {
                Content = Loc.Get("SettingsReset"),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 10, 0, 0),
                Padding = new Thickness(10, 2, 10, 2)
            };
            reset.Click += (s, e) =>
            {
                var settings = DataContext as PluginSettings;
                if (settings != null) settings.ResetAudioDefaults();
            };
            root.Children.Add(reset);

            Content = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = root
            };

            Loaded += (s, e) => UpdateDetected();
        }

        private void UpdateDetected()
        {
            var path = plugin.Trailers.FindFfmpeg();
            detectedText.Text = path != null
                ? Loc.Format("SettingsDetected", path)
                : Loc.Get("SettingsNotDetected");
        }

        private void Browse_Click(object sender, RoutedEventArgs e)
        {
            var settings = DataContext as PluginSettings;
            if (settings == null) return;
            var file = plugin.PlayniteApi.Dialogs.SelectFile("ffmpeg.exe|ffmpeg.exe|*.exe|*.exe");
            if (!string.IsNullOrEmpty(file))
            {
                settings.FfmpegPath = file;
                UpdateDetected();
            }
        }

        private static TextBlock Header(string text, bool spaceAbove)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, spaceAbove ? 24 : 0, 0, 6)
            };
        }

        private static TextBlock Help(string text)
        {
            return new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Opacity = 0.75, Margin = new Thickness(0, 0, 0, 10) };
        }

        private static TextBlock Label(string text)
        {
            return new TextBlock { Text = text, Margin = new Thickness(0, 0, 0, 4) };
        }

        private static CheckBox Check(string text, string property)
        {
            var box = new CheckBox { Content = text, Margin = new Thickness(0, 0, 0, 8) };
            box.SetBinding(CheckBox.IsCheckedProperty, new Binding(property));
            return box;
        }

        private static FrameworkElement NumberRow(string label, string property)
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var text = new TextBlock { Text = label, Width = 260, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(text, Dock.Left);
            row.Children.Add(text);
            var box = new TextBox { Width = 100, HorizontalAlignment = HorizontalAlignment.Left };
            box.SetBinding(TextBox.TextProperty, new Binding(property) { UpdateSourceTrigger = UpdateSourceTrigger.LostFocus });
            row.Children.Add(box);
            return row;
        }
    }
}

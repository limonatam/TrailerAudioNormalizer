using Playnite.SDK;
using Playnite.SDK.Events;
using Playnite.SDK.Plugins;
using System;
using System.Collections.Generic;
using System.Windows.Controls;

namespace TrailerAudioNormalizer
{
    public class TrailerAudioNormalizerPlugin : GenericPlugin
    {
        private static readonly ILogger logger = LogManager.GetLogger();

        public override Guid Id { get; } = Guid.Parse("c2f5e8da-8e73-4a4f-a442-afb2bd31c4e7");

        internal PluginSettings Settings { get; private set; }
        internal TrailerNormalizer Trailers { get; private set; }

        public TrailerAudioNormalizerPlugin(IPlayniteAPI api) : base(api)
        {
            Loc.Init(api);
            Settings = new PluginSettings(this);
            Properties = new GenericPluginProperties { HasSettings = true };
            Trailers = new TrailerNormalizer(this);
        }

        public override void OnApplicationStopped(OnApplicationStoppedEventArgs args)
        {
            Safe(() => Trailers.TryApplyPending(null));
        }

        public override void OnGameSelected(OnGameSelectedEventArgs args)
        {
            // Only does work if a normalized trailer is waiting because it was playing.
            Safe(() => Trailers.TryApplyPending(args.NewValue));
        }

        public override IEnumerable<GameMenuItem> GetGameMenuItems(GetGameMenuItemsArgs args)
        {
            yield return new GameMenuItem
            {
                Description = Loc.Get("MenuNormalizeSelected"),
                MenuSection = Loc.Get("TrailerSection"),
                Action = a => Safe(() => Trailers.NormalizeGames(a.Games))
            };
        }

        public override IEnumerable<MainMenuItem> GetMainMenuItems(GetMainMenuItemsArgs args)
        {
            yield return new MainMenuItem
            {
                Description = Loc.Get("MenuNormalizeAll"),
                MenuSection = "@" + Loc.Get("TrailerSection"),
                Action = a => Safe(() => Trailers.NormalizeAllNew())
            };
        }

        public override ISettings GetSettings(bool firstRunSettings)
        {
            return Settings;
        }

        public override UserControl GetSettingsView(bool firstRunSettings)
        {
            return new SettingsView(this);
        }

        private void Safe(Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                logger.Error(e, "Trailer Audio Normalizer error");
            }
        }
    }
}

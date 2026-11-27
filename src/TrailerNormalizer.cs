using Playnite.SDK;
using Playnite.SDK.Data;
using Playnite.SDK.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace TrailerAudioNormalizer
{
    public class NormalizedEntry
    {
        public long Size { get; set; }
        public long WriteTicksUtc { get; set; }
        public bool Success { get; set; }
    }

    /// <summary>
    /// Normalizes the audio of trailer videos downloaded by Extra Metadata Loader
    /// (ExtraMetadata\games\{gameId}\VideoTrailer.mp4 / VideoMicrotrailer.mp4)
    /// using: ffmpeg -i in.mp4 -c:v copy -af loudnorm=I=..:TP=..:LRA=.. -c:a aac -b:a 192k out.mp4
    /// Only runs when started by the user from a menu.
    /// </summary>
    internal class TrailerNormalizer
    {
        private const string TrailerFile = "VideoTrailer.mp4";
        private const string MicrotrailerFile = "VideoMicrotrailer.mp4";
        private const string TempSuffix = ".pltn-tmp.mp4";
        private const string ReadySuffix = ".pltn-normalized.mp4";

        private static readonly ILogger logger = LogManager.GetLogger();

        private readonly TrailerAudioNormalizerPlugin plugin;
        private readonly IPlayniteAPI api;
        private readonly string statePath;
        private readonly object sync = new object();
        private Dictionary<string, NormalizedEntry> state = new Dictionary<string, NormalizedEntry>(StringComparer.OrdinalIgnoreCase);

        // Normalized files that could not replace the original yet because the trailer was playing.
        private readonly HashSet<string> pendingReplace = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private class Job
        {
            public string GameName;
            public Guid GameId;
            public string VideoPath;
        }

        public TrailerNormalizer(TrailerAudioNormalizerPlugin plugin)
        {
            this.plugin = plugin;
            api = plugin.PlayniteApi;
            statePath = Path.Combine(plugin.GetPluginUserDataPath(), "normalized_trailers.json");
            LoadState();
        }

        #region State

        private void LoadState()
        {
            try
            {
                if (File.Exists(statePath))
                {
                    var loaded = Serialization.FromJson<Dictionary<string, NormalizedEntry>>(File.ReadAllText(statePath));
                    if (loaded != null)
                    {
                        state = new Dictionary<string, NormalizedEntry>(loaded, StringComparer.OrdinalIgnoreCase);
                    }
                }
            }
            catch (Exception e)
            {
                logger.Error(e, "Failed to load trailer normalization state.");
            }
        }

        private void SaveState()
        {
            try
            {
                string json;
                lock (sync) { json = Serialization.ToJson(state, true); }
                var tmp = statePath + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(statePath)) File.Replace(tmp, statePath, null, true);
                else File.Move(tmp, statePath);
            }
            catch (Exception e)
            {
                logger.Error(e, "Failed to save trailer normalization state.");
            }
        }

        private bool IsAlreadyProcessed(string path)
        {
            var fi = new FileInfo(path);
            lock (sync)
            {
                NormalizedEntry entry;
                return state.TryGetValue(path, out entry)
                    && entry.Size == fi.Length
                    && entry.WriteTicksUtc == fi.LastWriteTimeUtc.Ticks;
            }
        }

        private void Remember(string path, bool success)
        {
            var fi = new FileInfo(path);
            lock (sync)
            {
                state[path] = new NormalizedEntry { Size = fi.Length, WriteTicksUtc = fi.LastWriteTimeUtc.Ticks, Success = success };
            }
            SaveState();
        }

        #endregion

        #region Paths

        private string GamesMetadataDir
        {
            get { return Path.Combine(api.Paths.ConfigurationPath, "ExtraMetadata", "games"); }
        }

        private IEnumerable<string> GetVideoFiles(Guid gameId)
        {
            var dir = Path.Combine(GamesMetadataDir, gameId.ToString());
            if (!Directory.Exists(dir)) yield break;

            var names = plugin.Settings.IncludeMicrotrailers
                ? new[] { TrailerFile, MicrotrailerFile }
                : new[] { TrailerFile };

            foreach (var name in names)
            {
                var path = Path.Combine(dir, name);
                if (File.Exists(path)) yield return path;
            }
        }

        public string FindFfmpeg()
        {
            var configured = plugin.Settings.FfmpegPath;
            if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured.Trim()))
            {
                return configured.Trim();
            }

            // 1) PATH
            var pathVar = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            foreach (var dir in pathVar.Split(Path.PathSeparator))
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(dir)) continue;
                    var candidate = Path.Combine(dir.Trim().Trim('"'), "ffmpeg.exe");
                    if (File.Exists(candidate)) return candidate;
                }
                catch { }
            }

            // 2) ffmpeg folders next to Playnite (user data dir and install dir), e.g. "ffmpeg-8.1-essentials_build\bin\ffmpeg.exe"
            var roots = new[] { api.Paths.ConfigurationPath, api.Paths.ApplicationPath }
                .Where(a => !string.IsNullOrEmpty(a) && Directory.Exists(a))
                .Distinct(StringComparer.OrdinalIgnoreCase);
            foreach (var root in roots)
            {
                var direct = Path.Combine(root, "ffmpeg.exe");
                if (File.Exists(direct)) return direct;

                try
                {
                    foreach (var dir in Directory.GetDirectories(root, "ffmpeg*"))
                    {
                        foreach (var candidate in new[] { Path.Combine(dir, "bin", "ffmpeg.exe"), Path.Combine(dir, "ffmpeg.exe") })
                        {
                            if (File.Exists(candidate)) return candidate;
                        }
                    }
                }
                catch { }
            }

            return null;
        }

        #endregion

        #region Public actions

        /// <summary>Normalize trailers of the given games (always re-processes them).</summary>
        public void NormalizeGames(IEnumerable<Game> games)
        {
            var jobs = new List<Job>();
            foreach (var game in games)
            {
                foreach (var path in GetVideoFiles(game.Id))
                {
                    jobs.Add(new Job { GameId = game.Id, GameName = game.Name, VideoPath = path });
                }
            }

            if (jobs.Count == 0)
            {
                api.Dialogs.ShowMessage(Loc.Get("NoTrailers"), Loc.Get("TrailerSection"));
                return;
            }

            Run(jobs);
        }

        /// <summary>Normalize every trailer that has not been processed yet (or was re-downloaded since).</summary>
        public void NormalizeAllNew()
        {
            var jobs = new List<Job>();
            if (Directory.Exists(GamesMetadataDir))
            {
                foreach (var dir in Directory.GetDirectories(GamesMetadataDir))
                {
                    Guid id;
                    if (!Guid.TryParse(Path.GetFileName(dir), out id)) continue;
                    var game = api.Database.Games.Get(id);
                    if (game == null) continue;

                    foreach (var path in GetVideoFiles(id))
                    {
                        if (!IsAlreadyProcessed(path))
                        {
                            jobs.Add(new Job { GameId = id, GameName = game.Name, VideoPath = path });
                        }
                    }
                }
            }

            if (jobs.Count == 0)
            {
                api.Dialogs.ShowMessage(Loc.Get("NothingToNormalize"), Loc.Get("TrailerSection"));
                return;
            }

            Run(jobs);
        }

        /// <summary>
        /// Tries to put waiting normalized files in place. Called when the selected game changes,
        /// because a trailer can't be replaced while it is playing.
        /// </summary>
        public void TryApplyPending(IEnumerable<Game> selectedGames)
        {
            List<string> pending;
            lock (sync)
            {
                if (pendingReplace.Count == 0) return;
                pending = pendingReplace.ToList();
            }

            var selectedDirs = new HashSet<string>(
                (selectedGames ?? Enumerable.Empty<Game>()).Select(g => Path.Combine(GamesMetadataDir, g.Id.ToString())),
                StringComparer.OrdinalIgnoreCase);

            foreach (var original in pending)
            {
                if (selectedDirs.Contains(Path.GetDirectoryName(original))) continue;
                var ready = original + ReadySuffix;
                if (!File.Exists(ready))
                {
                    lock (sync) { pendingReplace.Remove(original); }
                    continue;
                }
                if (TryReplace(ready, original, 1))
                {
                    lock (sync) { pendingReplace.Remove(original); }
                    Remember(original, true);
                    logger.Info($"Replaced pending normalized trailer: {original}");
                }
            }
        }

        #endregion

        #region Processing

        private void Run(List<Job> jobs)
        {
            var ffmpeg = FindFfmpeg();
            if (ffmpeg == null)
            {
                api.Dialogs.ShowErrorMessage(Loc.Get("FfmpegMissing"), Loc.Get("TrailerSection"));
                return;
            }

            var s = plugin.Settings;
            var filter = string.Format(CultureInfo.InvariantCulture,
                "loudnorm=I={0}:TP={1}:LRA={2}", s.TargetLoudness, s.TruePeak, s.LoudnessRange);
            var bitrate = (s.AudioBitrate ?? PluginSettings.DefaultBitrate).Trim();

            var done = 0;
            var waiting = 0;
            var errors = new List<string>();
            var cancelled = false;

            var options = new GlobalProgressOptions(Loc.Get("ProgressTitle"), true)
            {
                IsIndeterminate = false
            };

            api.Dialogs.ActivateGlobalProgress(progress =>
            {
                progress.ProgressMaxValue = jobs.Count;
                for (var i = 0; i < jobs.Count; i++)
                {
                    if (progress.CancelToken.IsCancellationRequested) { cancelled = true; break; }

                    var job = jobs[i];
                    progress.CurrentProgressValue = i;
                    progress.Text = Loc.Format("ProgressItem", i + 1, jobs.Count, job.GameName);

                    string error;
                    var result = ProcessFile(ffmpeg, filter, bitrate, job.VideoPath, progress.CancelToken, out error);
                    switch (result)
                    {
                        case ProcessResult.Done: done++; break;
                        case ProcessResult.Waiting: waiting++; break;
                        case ProcessResult.Cancelled: cancelled = true; break;
                        default: errors.Add($"{job.GameName} ({Path.GetFileName(job.VideoPath)}): {error}"); break;
                    }
                    if (cancelled) break;
                }
                progress.CurrentProgressValue = jobs.Count;
            }, options);

            var message = new StringBuilder();
            if (cancelled) message.AppendLine(Loc.Get("Cancelled")).AppendLine();
            message.Append(Loc.Format("Summary", done));
            // Only show these lines when they say something.
            if (waiting > 0) message.AppendLine().Append(Loc.Format("SummaryWaiting", waiting));
            if (errors.Count > 0) message.AppendLine().Append(Loc.Format("SummaryFailed", errors.Count));
            if (waiting > 0) message.AppendLine().AppendLine().Append(Loc.Get("SummaryPendingNote"));
            if (errors.Count > 0)
            {
                message.AppendLine().AppendLine().AppendLine(Loc.Get("SummaryErrors"));
                foreach (var e in errors.Take(10)) message.AppendLine("• " + e);
            }
            api.Dialogs.ShowMessage(message.ToString(), Loc.Get("TrailerSection"));
        }

        private enum ProcessResult { Done, Waiting, Failed, Cancelled }

        private ProcessResult ProcessFile(string ffmpeg, string filter, string bitrate, string videoPath, CancellationToken token, out string error)
        {
            error = null;
            var tmp = videoPath + TempSuffix;
            var ready = videoPath + ReadySuffix;
            try
            {
                if (File.Exists(tmp)) File.Delete(tmp);
                if (File.Exists(ready)) File.Delete(ready);
            }
            catch { }

            string ffmpegLog;
            var exitCode = RunFfmpeg(ffmpeg,
                $"-hide_banner -loglevel error -nostdin -y -i \"{videoPath}\" -c:v copy -af \"{filter}\" -c:a aac -b:a {bitrate} -f mp4 \"{tmp}\"",
                token, out ffmpegLog);

            if (token.IsCancellationRequested)
            {
                TryDelete(tmp);
                return ProcessResult.Cancelled;
            }

            if (exitCode != 0 || !File.Exists(tmp) || new FileInfo(tmp).Length == 0)
            {
                TryDelete(tmp);
                error = string.IsNullOrWhiteSpace(ffmpegLog) ? $"ffmpeg exit code {exitCode}" : ffmpegLog;
                logger.Error($"ffmpeg failed for {videoPath}: {error}");
                // Remember the failure so "normalize all" doesn't retry the same broken file every time.
                Remember(videoPath, false);
                return ProcessResult.Failed;
            }

            try
            {
                File.Move(tmp, ready);
            }
            catch (Exception e)
            {
                TryDelete(tmp);
                error = e.Message;
                return ProcessResult.Failed;
            }

            if (TryReplace(ready, videoPath, 5))
            {
                Remember(videoPath, true);
                return ProcessResult.Done;
            }

            // Most likely the trailer is playing in Playnite right now; replace it later.
            lock (sync) { pendingReplace.Add(videoPath); }
            return ProcessResult.Waiting;
        }

        private static bool TryReplace(string source, string destination, int attempts)
        {
            for (var i = 0; i < attempts; i++)
            {
                try
                {
                    File.Replace(source, destination, null, true);
                    return true;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                if (i < attempts - 1) Thread.Sleep(1000);
            }
            return false;
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }

        private static int RunFfmpeg(string ffmpeg, string arguments, CancellationToken token, out string log)
        {
            var lastLines = new Queue<string>();
            var info = new ProcessStartInfo(ffmpeg, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                StandardErrorEncoding = Encoding.UTF8,
                StandardOutputEncoding = Encoding.UTF8
            };

            using (var process = new Process { StartInfo = info })
            {
                DataReceivedEventHandler collect = (s, e) =>
                {
                    if (string.IsNullOrWhiteSpace(e.Data)) return;
                    lock (lastLines)
                    {
                        lastLines.Enqueue(e.Data.Trim());
                        while (lastLines.Count > 4) lastLines.Dequeue();
                    }
                };
                process.ErrorDataReceived += collect;
                process.OutputDataReceived += collect;

                try
                {
                    process.Start();
                }
                catch (Exception e)
                {
                    log = e.Message;
                    return -1;
                }

                process.BeginErrorReadLine();
                process.BeginOutputReadLine();

                while (!process.WaitForExit(250))
                {
                    if (token.IsCancellationRequested)
                    {
                        try { process.Kill(); } catch { }
                        process.WaitForExit(5000);
                        break;
                    }
                }
                process.WaitForExit(); // flush async output

                lock (lastLines) { log = string.Join(" | ", lastLines); }
                return token.IsCancellationRequested ? -2 : process.ExitCode;
            }
        }

        #endregion
    }
}

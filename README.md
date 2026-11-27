# Trailer Audio Normalizer

A [Playnite](https://playnite.link) extension that normalizes the audio of trailer videos downloaded by [Extra Metadata Loader](https://github.com/darklinkpower/PlayniteExtensionsCollection). Without it, trailers can be much louder than your normalized game music.

UI languages: English, Türkçe.

## Requirements

- **ffmpeg** ([download](https://ffmpeg.org/download.html)). The extension looks for it in `PATH` and in `ffmpeg*` folders inside the Playnite folder, or you can set the path in the extension settings.
- Trailers downloaded by Extra Metadata Loader (`ExtraMetadata\games\{id}\VideoTrailer.mp4` / `VideoMicrotrailer.mp4`).

## Usage

- Right-click a game → **Trailer Audio → Normalize trailer audio**
- Main menu → Extensions → Trailer Audio → **Normalize all trailers that are not normalized yet**

Each file is processed with:

```
ffmpeg -i VideoTrailer.mp4 -c:v copy -af loudnorm=I=-31:TP=-4:LRA=5 -c:a aac -b:a 192k
```

- The video stream is copied and only the audio is re-encoded.
- The `I`, `TP`, `LRA` and bitrate values can be changed in settings.
- The extension remembers which files it has already processed. A trailer that gets re-downloaded is treated as new.
- It never runs on its own, only when you start it from a menu.
- A trailer that is playing at that moment can't be replaced. The extension replaces it automatically as soon as you select another game.

## Building

Requires the [.NET SDK](https://dotnet.microsoft.com/download). Visual Studio is not needed.

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Install
```

The command creates `dist\*.pext` and opens it, so Playnite installs it. Pushing a tag such as `v1.0` makes GitHub Actions build the package and attach it to a release.

## License

MIT

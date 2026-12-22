# Subtitle Filter

A Jellyfin server plugin that shows each user only the subtitle languages they are allowed.

> [!WARNING]
> Early development: filtering is not implemented yet, and there is no release.

## Why

Many files carry dozens of embedded subtitle tracks, and Jellyfin lists them all in the player's menu, with no setting
to hide the languages nobody in the house reads. Removing the tracks from the files means rewriting them, which breaks
hardlinks and takes extra disk space.

The plan is to trim the track list on the server, before it reaches the client. That should cover every client at once
and leave the media files untouched.

## Requirements

- Jellyfin 12.4 or later

## Development

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet build
dotnet test
```

The project started from the [official Jellyfin plugin template](https://github.com/jellyfin/jellyfin-plugin-template).
Plugin metadata is in `build.yaml`. Its version must match the one in `Directory.Build.props`, which a test checks.

## Licence

[GPL-3.0](LICENSE)

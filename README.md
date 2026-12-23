# Subtitle Filter

> [!WARNING]
> # 🚧 Still being tested
>
> **This plugin is not ready for general use, and there is no release yet**, so the install steps below do not work yet.
> It has not been fully tested on real TVs and phones.

A Jellyfin server plugin that hides the subtitle languages nobody in the house reads.

Many files carry dozens of embedded subtitle tracks, and Jellyfin lists them all in the player's menu. Removing them from
the files means rewriting the files, which breaks hardlinks and takes extra disk space. This plugin only trims the list
the server sends to the apps. Your media files are never changed.

It is about clutter, not access control: a hidden track can still be fetched by someone who knows its address.

## Install

You need Jellyfin 12.4 or later.

1. In the dashboard, open **Plugins**, then **Manage Repositories**, and add
   `https://room-elephant.github.io/jellyfin-plugin-subtitle-filter/manifest.json`.
2. Install **Subtitle Filter** from the catalogue and restart Jellyfin.

## Set up

Open **Plugins**, then **Subtitle Filter**, and pick the languages to show. The list applies to everyone.

- An empty list hides nothing.
- **Pick the general language**, such as Portuguese, not Portuguese (Brazil). It covers its regions too, and most files
  only say `por`, so a regional choice would miss them.
- "Also show tracks with no known language" is on by default, because a missing language is often a missing label.
- Forced tracks follow the same rule as any other.

Each person's own subtitle preferences still work, but only choose among the tracks that are shown.

## Which apps are filtered

| App | Filtered |
|---|---|
| Web player | Yes |
| LG TV (webOS) and Samsung TV (Tizen) | Yes |
| Android phones and tablets | Yes |
| Android TV | Yes, once a title is prepared |
| Jellyfin Desktop and Jellyfin Media Player | Yes, once a title is prepared |
| iPhone, iPad, Apple TV, Roku, Xbox, Kodi and other official apps | Not yet, they show the full list |
| Third-party apps, such as Infuse | No, they show the full list |

### Preparing titles

Android TV and the desktop app find a track by counting, so hiding one would make them play the wrong language. For
those apps the plugin has Jellyfin send the subtitles as separate files, and extracts them in advance so that films still
start at once.

This is the scheduled task **Prepare subtitles**. It runs every night, after each library scan and when you change the
settings. The first run reads every affected file from start to finish, so it can take an hour or more on a large library.
The settings page shows how many titles are waiting.

## Limits

- On Android TV and the desktop app, a title keeps its full list until it is prepared. It also keeps it for good if the
  tracks to show include image-based ones (PGS, VobSub) and a hidden track comes before one to show, or if a subtitle in
  it cannot be extracted. If the cause was temporary, such as a full disk, the settings page can try those titles again.
- The web app's subtitle manager uses the same list. To delete a hidden subtitle file, add its language first.
- An app may keep showing a list it already loaded until you refresh the page.
- Audio tracks and live TV are not filtered.

## Development

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet build
dotnet test
python3 -m unittest discover scripts
```

The design, and what was tested, is in [docs/superpowers/specs](docs/superpowers/specs). Plugin metadata is in
`build.yaml`. Its version must match the one in `Directory.Build.props`, which a test checks.

To release, set the new version and changelog, merge, and push a tag with the same version, such as `v1.0.0.0`. The
release workflow builds the plugin and adds it to the plugin repository, which GitHub Pages serves from the `gh-pages`
branch.

The project started from the [official Jellyfin plugin template](https://github.com/jellyfin/jellyfin-plugin-template).

## Licence

[GPL-3.0](LICENSE)

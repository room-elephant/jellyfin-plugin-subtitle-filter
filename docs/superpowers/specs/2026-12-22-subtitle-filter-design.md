# Subtitle Filter: design

Status: approved, 22 December 2026. Written against Jellyfin 12.4.

## Why

Many files carry dozens of embedded subtitle tracks, and Jellyfin lists them all. In the library this was designed for,
71 of 182 titles have more than 10 subtitle tracks and one has 60. Jellyfin has no setting to hide languages. Removing
the tracks from the files would break hardlinks and take extra disk space.

The plugin cuts the menu down to the languages people read. It is about clutter, not about restricting access.

## Goals

- One list of subtitle languages that applies to everyone.
- Works in the Jellyfin web player and in the Android apps. **This is the most important requirement.** If it cannot
  work in both, the plugin should not be built. The first release also covers LG and Samsung TVs and the desktop app.
- Generic: it uses the languages and codes Jellyfin already knows, with no rules for one particular language.

## Non-goals

- Changing media files, or extracting and deleting subtitles.
- Access control. A hidden track can still be fetched by someone who knows its address, and a downloaded file still
  contains every track.
- Supporting third-party apps, such as Infuse. Only official Jellyfin apps are supported.
- Filtering audio tracks or live TV.
- Reading the language from a track's title.
- Different languages for different people. There is one list, set by an administrator.

## What would make it a failure

- Showing a different track from the one chosen.
- Making a film start later, or transcode when it would have played directly.

A long menu is better than any of these, so whenever the plugin cannot avoid them it leaves the list alone.

## Behaviour

### Settings page

```
Subtitle languages
  Show:   [Portuguese ×] [English ×]  [+ add]
  [✓] Also show tracks with no known language
```

- Languages come from Jellyfin's own list, shown with their code because some names repeat (`zh-CN` and `zh-Hans` are
  both "Chinese (Simplified)").
- An empty list hides nothing, so a new installation changes nothing.
- The checkbox is ticked by default.
- There is no setting for forced tracks. They follow the same rule as any other.

### Which tracks are shown

A subtitle track is shown if its language is on the list, or if it has no known language and the checkbox is
ticked. Nothing else is considered. If nothing qualifies, the menu offers only "Off".

| Choice | Shows |
|---|---|
| A general language, such as Portuguese | `por`, and its regions `pt-PT` and `pt-BR` |
| A regional language, such as Portuguese (Brazil) | Only tracks tagged `pt-BR` |

- Codes for the same language are equal: `fre` and `fra` both match French.
- "No known language" means no code, or a code Jellyfin itself treats as undefined: `und`, `unknown`, `undetermined`,
  `mul`, `zxx`. A code that is not in Jellyfin's list also counts.
- Embedded tracks usually carry only the general code. Someone who picks only Portuguese (Brazil) will miss Brazilian
  tracks tagged `por`. The README must say so and suggest the general language.

### User preferences

Jellyfin's subtitle mode, preferred language and remembered selections keep working, but choose only among the tracks
that are shown.

- A remembered track that is now hidden is ignored and Jellyfin chooses again. A remembered visible track, or a
  remembered "Off", is kept.
- A preferred language that is hidden matches nothing. Depending on the mode, playback starts with no subtitles, or
  with a forced or unknown track.
- In "Default" mode, a forced track with no known language can start by itself while the checkbox is ticked.

## Approaches considered

**A. Filter where Jellyfin prepares a user's tracks (chosen).** Wrap the service that lists a title's media sources
(`IMediaSourceManager`). Calls for the menu and for playback negotiation include the user. The playback engine's calls
do not, so it still sees every track. Jellyfin's own code then chooses the starting subtitle from the filtered list.
Trade-off: it wraps an internal part of Jellyfin, and a major update can break it.

**B. Edit the finished responses.** Change each API response just before it is sent. By then Jellyfin has chosen the
starting subtitle and built the transcoding address, so the plugin would have to redo both.

**Ruled out: changing the web page**, as File Transformation does. It cannot reach the TV app.

## How it works

1. **Wrap the service.** Register the wrapper through `IPluginServiceRegistrator`. Filter only the results of
   `GetStaticMediaSources` and `GetPlaybackMediaSources`, and only when a user is given.
2. **Relabel, do not remove.** Replace each hidden subtitle with a placeholder of type `Data` that keeps its index and
   its external flag. The web and phone apps look tracks up by position, so the list must keep its length and order.
3. **Choose the starting subtitle again** with Jellyfin's `SetDefaultAudioAndSubtitleStreamIndices` on the relabelled
   list.
4. **For apps that count tracks, send subtitles separately when needed.** See below.

### Apps that count tracks

The Android TV app and the desktop app find an embedded track by counting only the subtitle tracks, so hiding one shifts
every track after it. For each playback request from them, the plugin takes the first case that applies:

| Situation | What the plugin does |
|---|---|
| No visible embedded track comes after a hidden one | Relabel only. The positions still match |
| A visible embedded track is image-based | Leave the list unfiltered. Sending it separately would force a transcode |
| The title is not prepared yet | Leave the list unfiltered. The film starts at once, as it does today |
| The title is prepared | Relabel, and remove the `Embed` subtitle methods from the device profile |

With the `Embed` methods gone, Jellyfin delivers text tracks as separate files, which these apps match by index. If a
title has several versions, all the versions in the response must qualify.

### Preparing titles

Jellyfin extracts embedded subtitles the first time one is requested, and must read the whole file to do it. **The TV
app does not start the film until that finishes.** On a disk that reads 215 MB/s, that is about 50 seconds for 11 GB and
nearly 5 minutes for 60 GB. So the plugin extracts them in advance:

- A scheduled task uses Jellyfin's own extraction (`ISubtitleEncoder.ExtractAllExtractableSubtitles`) and cache. It
  handles only titles whose tracks would shift, and skips those already prepared.
- It runs after each library scan, when the plugin's settings change, and once a night. As with any
  Jellyfin task, an administrator can change the schedule, run it by hand or turn it off.
- The plugin records the size and date of each file it prepared, and keeps the record across restarts. A title counts as
  prepared only while its file is unchanged and the extracted files exist.
- All of a title's tracks are extracted, not only the visible ones, because Jellyfin extracts them all on request if any
  is missing.

The first run is long: at most about an hour for the 709 GB of titles with embedded subtitles in the library this was
designed for. The settings page says how many titles are still waiting.

A title whose subtitles cannot be extracted is not tried again until its file changes, because each try reads the whole
file. The settings page counts these titles and has a button to try them again, in case the cause was temporary.

### Which apps are filtered

Only official Jellyfin apps are supported, as listed on jellyfin.org. Each one is filtered only after it
has passed the acceptance checks. The filter itself is the same for every app, but apps find the chosen track in
different ways, and an untested one could play the wrong language. The plugin recognises an app by the client name in the
request.

| App | Treatment |
|---|---|
| Jellyfin Web | Relabel |
| Jellyfin for WebOS (LG TVs) | Relabel |
| Jellyfin for Tizen (Samsung TVs) | Relabel |
| Jellyfin for Android, also seen as "Jellyfin Android" | Relabel |
| Jellyfin for Android TV, also seen as "Jellyfin Android TV" and "Android TV" | The rules for apps that count tracks |
| Jellyfin Desktop, seen as "Jellyfin Media Player" up to version 1.12 | The rules for apps that count tracks |
| Official apps not in the first release: iOS, Swiftfin, Roku, Xbox, Kodi and others | Full list until tested |
| Third-party apps, or a request with no app name | Full list, always |

Testing the iPhone and Apple TV apps needs Xcode, so they are left out for now. From reading its code, Swiftfin (iPhone
and Apple TV, listed as an official beta) also counts tracks, so relabelling alone would show the wrong language in it.

### When something goes wrong

- If filtering a title fails, return Jellyfin's original list and log the error.
- If the service cannot be wrapped at startup, log it clearly and leave Jellyfin running unfiltered.

## Known limitations

- **Android TV and desktop, new titles:** the full list is shown until the title has been prepared.
- **Android TV and desktop, image subtitles:** a title keeps its full list if a visible image track comes after a
  hidden one.
- **Subtitle manager in the web app:** it reads the same list, so hidden tracks do not appear there. An administrator
  who wants to delete a hidden external subtitle has to add its language to the list first.
- **Open pages:** an app may keep using a list it already loaded until the page is refreshed.
- **Requests for a title's streams without its media sources:** Jellyfin does not pass the user in this case, so the
  list is not filtered. No tested app builds its menu this way.

## Evidence

The finished plugin was tested on 22 December 2026 with a temporary Jellyfin 12.4 server and sample films whose
subtitles showed their own track number. Every track in the menu was picked and checked in the first six rows.

| Check | Web 12.4 | webOS adapter | Tizen adapter | Phone app 2.7.3 | TV app 0.20.2 | Desktop 1.12.0 and 2.1.0-pre2 |
|---|---|---|---|---|---|---|
| Embedded tracks only | Pass | Pass | Pass | Pass | Pass | Pass |
| Embedded and external files | Pass | Pass | Pass | Pass | Pass | Pass |
| MP4 subtitles (`mov_text`) | Pass | Pass | Pass | Pass | Pass | Pass |
| Styled subtitles (ASS) | Pass | Pass | Pass | Pass | Pass | Pass |
| Image subtitles (PGS) | Pass | Pass | Pass | Pass | Pass, unfiltered | Pass, unfiltered |
| Transcoding | Pass | Pass | Pass | Pass | Pass | Pass |
| Seven preference setups | Pass | Pass | Pass | Pass | Pass | Pass |
| Next episode | Pass | Not run | Not run | Not run | Pass, starting track only | Pass, 2.1.0-pre2 only |

- **Preferences:** all apps started on the same track in each setup. One had remembered a track that is now hidden, and
  started on the preferred language instead.
- **Same list everywhere:** the title page and playback listed the same tracks and the same starting one, for ten
  recognised client names and seven titles. iOS, Roku and Infuse names got the full list.
- **Unprepared titles:** on the TV and desktop apps they kept the full list, started on the right track, and caused no
  extraction. A replaced file went back to the full list until the next scan had prepared it.
- **Restart:** the record of prepared titles was kept, and filtering went on.
- **Triggers:** the task ran after a library scan and after a settings change, and was scheduled for 03:00.
- **Starting a film on the TV:** an earlier version, with an 11 GB film and a slowed extraction, did not start the film
  for as long as extraction ran (53 seconds in one run). That is why titles are prepared in advance.
- **No added transcoding:** films played directly with the filter on. The exception is styled subtitles on the TV app,
  which has the server draw them into the video by default, with or without the plugin.
- **Relabelling alone on the TV fails:** it showed Spanish when Brazilian Portuguese was chosen, and Arabic for English.

Limits of these tests:

- Both Android apps ran on an Android TV emulator, not on a real TV or phone. The phone app was its debug build, which
  sends the same client name. The TV app's debug build sends a different name, so it is not filtered.
- webOS and Tizen were tested by running their official adapters in Chrome, not on an LG or Samsung TV.
- Desktop was tested on macOS only. Its picks were checked from the player's own log of the selected track, not from the
  picture.
- Transcoding picks on both Android apps used only the film without external files.
- The nightly run was seen to be scheduled, but not waited for.

## Acceptance checks

For every filtered app, on a film with only embedded tracks and one that also has external files, by direct play and by
transcoding:

1. The menu shows only the allowed tracks.
2. Choosing each track shows that exact track.
3. The starting subtitle is an allowed one, and it appears.
4. Switching tracks and turning subtitles off work during playback.

5. The film starts as quickly as it does without the plugin, including a large one that has not been prepared.
6. Nothing is transcoded that would play directly without the plugin.

Also check image, styled and MP4 subtitles, a remembered track that is now hidden, each subtitle mode, a server restart,
a replaced file, and playing on to the next episode.

Automated tests cover the matching rules, the empty list, relabelling, the choice of app treatment, the rules for apps
that count tracks and the record of prepared titles.

Before the first release, repeat the checks on a real Android TV and a real Android phone.

## First release

The first release is the whole feature: filtering, the settings page, the preparation task, a
README that lists the tested apps and the limitations, and a plugin repository address, so that it installs and updates
from Jellyfin's dashboard.

## Left to the builder

- Whether the wrapper is a hand-written class or a dynamic proxy. The throwaway version used `DispatchProxy`, which does
  not need changing when Jellyfin adds a method to the interface.
- How the settings are stored and how the settings page is laid out in detail.
- Whether the throwaway test setup becomes a repeatable test in this repository.

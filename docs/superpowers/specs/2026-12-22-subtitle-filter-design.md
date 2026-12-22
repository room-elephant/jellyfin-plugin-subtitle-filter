# Subtitle Filter: design

Status: proposed, 22 December 2026. Written against Jellyfin 12.4.

Choices marked **(proposed)** were made while writing this and have not been agreed yet.

## Why

Many files carry dozens of embedded subtitle tracks, and Jellyfin lists them all. In the library this was designed for,
71 of 182 titles have more than 10 subtitle tracks and one has 60. Jellyfin has no setting to hide languages. Removing
the tracks from the files would break hardlinks and take extra disk space.

The plugin cuts the menu down to the languages people read. It is about clutter, not about restricting access.

## Goals

- One global list of subtitle languages that applies to everyone.
- An optional exception per person.
- Works in the Jellyfin web player and in the Android apps. **This is the most important requirement.** If it cannot
  work in both, the plugin should not be built.
- Generic: it uses the languages and codes Jellyfin already knows, with no rules for one particular language.

## Non-goals

- Changing media files, or extracting and deleting subtitles.
- Access control. A hidden track can still be fetched by someone who knows its address, and a downloaded file still
  contains every track.
- Filtering audio tracks or live TV.
- Reading the language from a track's title.
- Letting people choose their own languages. Only an administrator can.

## What would make it a failure

Showing a different track from the one chosen. A long menu is better than the wrong language, so whenever the plugin is
unsure it leaves the list alone.

## Behaviour

### Settings page

```
Subtitle languages
  Shown to everyone:   [Portuguese ×] [English ×]  [+ add]
  [✓] Also show tracks with no known language

Exceptions
  Person A             [Portuguese ×]              [remove]
  [+ add a person]
```

- Languages come from Jellyfin's own list, shown with their code because some names repeat (`zh-CN` and `zh-Hans` are
  both "Chinese (Simplified)").
- An empty global list hides nothing, so a new installation changes nothing.
- An exception replaces the global list for that person. It does not add to it. **(proposed)** An exception with no
  languages hides nothing for that person.
- The checkbox is ticked by default and applies to everyone, including people with an exception.
- There is no setting for forced tracks. They follow the same rule as any other.

### Which tracks are shown

A subtitle track is shown if its language is on the person's list, or if it has no known language and the checkbox is
ticked. Nothing else is considered. If nothing qualifies, the menu offers only "Off".

| Choice | Shows |
|---|---|
| A general language, such as Portuguese | `por`, and its regions `pt-PT` and `pt-BR` |
| A regional language, such as Portuguese (Brazil) | Only tracks tagged `pt-BR` |

- Codes for the same language are equal: `fre` and `fra` both match French.
- "No known language" means no code, or a code Jellyfin itself treats as undefined: `und`, `unknown`, `undetermined`,
  `mul`, `zxx`. **(proposed)** A code that is not in Jellyfin's list also counts.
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
4. **For the TV app, send subtitles separately.** It finds an embedded track by counting only the subtitle tracks, so
   hiding one shifts the rest. Before Jellyfin handles its `PlaybackInfo` request, remove the `Embed` subtitle methods
   from the device profile. Text tracks are then delivered as separate files, matched by index, and image tracks are
   drawn into the video. **(proposed)** Do this only when the title has a hidden embedded track, so that other titles
   are played as they are today.

### Which apps are filtered

**(proposed)** The plugin filters only for apps it has been tested with, recognised by the client name in the request.

| App | Treatment |
|---|---|
| Jellyfin Web | Relabel (to be confirmed, see Evidence) |
| Jellyfin for Android | Relabel |
| Jellyfin for Android TV | Relabel, and send subtitles separately |
| Any other app, or a request with no app name | Not filtered |

An app is added to this list once it passes the acceptance checks below. The webOS app is the first candidate: it
reports the web player's version number, but it has not been tested. The build must record the exact names each app
sends; the Android apps have used more than one over time.

### When something goes wrong

- **(proposed)** If filtering a title fails, return Jellyfin's original list and log the error.
- **(proposed)** If the service cannot be wrapped at startup, log it clearly and leave Jellyfin running unfiltered.

## Known limitations

- **TV app, image subtitles:** the server must transcode the video when some tracks are hidden.
- **TV app, text subtitles:** the server extracts them the first time, which may be slow for a large file. Not measured.
- **Subtitle manager in the web app:** it reads the same list, so hidden tracks do not appear there. An administrator
  who wants to delete a hidden external subtitle has to give themselves an exception that shows it.
- **Open pages:** an app may keep using a list it already loaded until the page is refreshed.
- **Requests for a title's streams without its media sources:** Jellyfin does not pass the user in this case, so the
  list is not filtered. No tested app builds its menu this way.

## Evidence

A throwaway version was tested on 22 December 2026 with a temporary Jellyfin 12.4 server and sample films whose
subtitles showed their own track number.

| Check | Web player 12.4 | Phone app 2.7.3 | TV app 0.20.2 |
|---|---|---|---|
| Menu shows only allowed tracks | Pass | Pass | Pass |
| Every track chosen is the one shown | Pass | Pass | Pass |
| "Off" works | Pass | Pass | Pass |
| Direct play and transcoding | Pass | Pass | Pass |
| Seven preference setups | Not run | Pass | Pass |
| Image subtitles | Not run | Pass | Pass, by transcoding |

- The web player was tested only with relabelling and separate delivery together. Relabelling alone is expected to be
  enough, because it looks tracks up by position, but **this must be confirmed before building on it**.
- The phone app passed with relabelling alone, except that its preference setups ran with separate delivery on.
- Transcoding was checked on one film each for the web player (embedded tracks) and the phone app (with external files).
- With relabelling alone, the TV app showed Spanish when Brazilian Portuguese was chosen, and Arabic when English was.
- On the server, 50 combinations of film, mode and preferred language never started on a hidden track.
- Both Android apps ran on an Android TV emulator. Neither has been tried on a real TV or phone.

## Acceptance checks

For every filtered app, on a film with only embedded tracks and one that also has external files, by direct play and by
transcoding:

1. The menu shows only the allowed tracks.
2. Choosing each track shows that exact track.
3. The starting subtitle is an allowed one, and it appears.
4. Switching tracks and turning subtitles off work during playback.

Also check image subtitles, a remembered track that is now hidden, and each subtitle mode.

Automated tests cover the matching rules, exceptions, the empty list, relabelling and the choice of app treatment.

Before the first release, repeat the checks on a real Android TV and a real Android phone, and measure how long the
first subtitle takes to appear on the TV with a large film.

## Left to the builder

- Whether the wrapper is a hand-written class or a dynamic proxy. The throwaway version used `DispatchProxy`, which does
  not need changing when Jellyfin adds a method to the interface.
- How the settings are stored and how the settings page is laid out in detail.
- Whether the throwaway test setup becomes a repeatable test in this repository.

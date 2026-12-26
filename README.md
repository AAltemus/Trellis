<img src="src/GuitarPractice.App/Assets/Icon/trellis-256.png" alt="" width="96" align="right">

# Trellis: guitar practice

A routine to grow your playing along. Trellis turns a weighted selection of practice tasks into a weekly plan and
times each session, with the tools you'd otherwise switch apps for in one place: metronome (clicks or drums), tuner and
bend trainer, recorder with looping, ear trainer, rhythm trainer, progress tracking, and a MIDI player for playing along with backing
tracks: import songs or routines from any MIDI file, slow them down without changing pitch, mute your
part, loop the bars you're working on, and link a song to a practice item. 

What's planned next is on the [roadmap](https://github.com/users/AAltemus/projects/1).

## Install

Download the installer for your computer from the
[latest release](https://github.com/AAltemus/Trellis/releases/latest):

| Your computer | Download |
|---|---|
| Windows 10 or 11 | `Trellis-win-Setup.exe` |
| Mac with Apple silicon (M1 or later) | `Trellis-osx-arm64-Setup.pkg` |
| Mac with an Intel processor | `Trellis-osx-x64-Setup.pkg` |
| Linux (64-bit) | `Trellis.AppImage` (`chmod +x`, then run it) |

The installers aren't signed with a paid certificate, so the first start shows a warning: on Windows click
**More info → Run anyway**; on macOS go to **System Settings → Privacy & Security → Open Anyway**. After that Trellis
starts normally and updates itself: when a new release is out it offers to update when it starts (or **Help → Check
for updates**; **File → Settings → Updates** turns the check off). Your practice data stays in its own folder (see
[Building from source](#building-from-source)); installing, updating and uninstalling never touch it.

## Screenshots

The week board with the timer and the day's log (dark theme):

![Week board with the timer and practice log](docs/screenshots/week.png)

Progress for one block: exercises, targets, BPM chart, minutes per day and the day table (light theme):

![Progress window](docs/screenshots/progress.png)

Metronome with the drum step grid (dark) and the tuner with the strobe display (light):

<p>
  <img src="docs/screenshots/metronome.png" alt="Metronome with drums" height="560">
  <img src="docs/screenshots/tuner.png" alt="Tuner with strobe display" height="560">
</p>

Recorder: a take with an A–B loop, attached to a practice item (dark):

![Recorder](docs/screenshots/recorder.png)

MIDI player: bar map with a loop, speed and per-track volume (light):

![MIDI player](docs/screenshots/midi-player.png)

Ear trainer: chords in a key, with the round's score (dark):

<img src="docs/screenshots/ear-trainer.png" alt="Ear trainer" width="600">

## Library model

`Category` (Legato, Rhythm, Songs…) → `Subcategory` (the weighted, schedulable unit).

- A routine stores one weight (1–10) per selected subcategory; the planner turns weights into minutes.
- Practice minutes are set per weekday (0 = rest day), with an "All" slider to set every day at once. The library
  tree is collapsible.
- Warmup subcategories are pinned to the start of each day: they're on/off, not weighted.
- **Songs** is a category of kind `Songs`. Its subcategories are songs with artist, tuning and status
  (Learning / Polishing / Maintaining) and are weighted and scheduled like any drill.
- 83 built-in subcategories across 11 exercise categories, each with practice notes and BPM ranges where relevant.
  Add your own categories and subcategories from the library panel.
- **ⓘ** beside each library item (and beside the timer's title) explains in plain words what the exercise is and how
  to start, followed by its practice tip; for your own items it shows your note.
- **Levels:** every built-in exercise is tagged Beginner, Intermediate or Advanced. **Show** at the top of the library
  limits it to one level (remembered); your own items, songs and anything in your routine always show.
- **Starter routines:** on first start a card asks for your level and sets up a Beginner (30 min a day),
  Intermediate (45) or Advanced (60) routine, or keeps the sample routine. Later, **Start from a preset…** swaps the
  routine's built-in exercises for a preset's (asks first; your own items, songs, minutes per day and history stay).
  Either way the library's Show filter switches to that level.
- Any subcategory, built-in or your own, can be removed with its ✕ (asks first). Removing hides it from the library
  and the routine but deletes nothing: its practice time and progress stay, and the Progress window still lists it
  ("removed from library") while it has history. **Removed items** at the bottom of the library lists them with
  **Restore**, which puts one back in its category at weight 0.
- A whole category can be removed too (**Remove category…** at the bottom of it, asks first) and restored from
  **Removed items** with the items it held.

## Practising

Click an item in the week (or a day's name to jump to its first unfinished item), then **Start**. The week opens
scrolled so today is in view.

- **Pause / Resume** keeps the session; switching items pauses and saves the running one.
- **Stop** finishes the item early: the time you played is kept and the rest comes off the day. Select it again
  later and **Resume** picks it up with the time it had left.
- **Reset** clears the item's logged time.
- The item and the day count down live; a ding plays when an item's time is up and the next unfinished item is lined up.
- Practised time is stored per (date, subcategory) in `PracticeLogs`
- **Log for the day** (collapsible section under the timer): the exercises you played in the block, each with BPM and
  note value, plus a 1–5 rating and notes. What you type is saved when you move on to another item or week, when the
  time is up and when you close the app; **Save log** saves it right away.
- **♩ Metronome** (Tools → Practice with metronome, Ctrl+Shift+M): opens the metronome for the selected item and starts
  it. It picks the exercise (the first named line in the log, else the one you logged last), starts at the tempo typed
  on that line or your latest logged tempo for it (else the block's start BPM), uses its note value as the subdivision
  and its target (own, else the block's) as the tempo trainer's target. On Stop the tempo reached is written into the
  log strip (same exercise line, else a new one); press Save log to keep it.
- **🎙 Record** (Ctrl+Shift+R): opens the Recorder for the selected item; new takes are attached to it, that day and
  the first exercise in the log, and show up in Progress for that day. The button counts the day's takes.
- Items left out of progress tracking (Progress → What's tracked) show a one-line note instead of the log.

## Weeks (Week menu)

- **◀ / ▶** (Alt+Left / Alt+Right) move between weeks; **Back to this week** (Alt+Home) returns. Unlocked weeks are
  generated from the routine with its saved seed, so previewing next week shows exactly what it will get. The routine
  is shared: weight changes apply to every unlocked week.
- **Lock week** (Ctrl+L) freezes the displayed plan. Weight/minute changes are still saved to the routine but a locked
  week doesn't regenerate until you unlock it.
- **Swap two items**: drag an item onto another (on any day, or the same day), or right-click it → **Swap with**. The
  exercises trade places and each slot keeps its minutes: 10 min Theory on Monday ↔ 15 min Legato on Tuesday gives 10
  min Legato on Monday and 15 min Theory on Tuesday, so every day's total stays the same. The first swap locks the week
  , since an unlocked week would regenerate and undo it. Warmups, items that already have practice time or a progress log on
  their day, and the item in a running timer stay put. 
- **Reshuffle from today** (this week, locked or not): the days before today stay as they are; today to Sunday are
  planned again from the routine so the whole week still matches your weights. Something added mid-week (a new song)
  catches up on the days left, items that already had their share get less, and the items furthest behind get full
  sessions first (if not everything fits, the warning says how many were left out). Items you've already practised
  today, and the one in a running timer, stay put. The week is locked afterwards.
- Overwrite protection: you can't load into a locked week (the menu says "unlock … first"). Unlock, then load.
- Loading into a week that already has practised time asks first: **Keep time** or **Clear time** (start the week
  fresh). Locking, unlocking, saving and deleting never touch practised time.

## Tools menu

- **Metronome…** (Ctrl+M): 20–300 BPM, tap tempo, 1–12 beats per bar,
  accent on beat 1, **only on 2 and 4**, volume. 
  - *Gap training*: play N bars, mute M bars.
  - *Tempo trainer*: +X BPM every N bars up to a target, stepping exactly on the downbeat.
  - *Sound*: the beep click or **drums**. Built-in patterns are included as a starting point.
  - Keys: Space start/stop, ↑/↓ ±1, PgUp/PgDn ±5, T tap (not while typing in a box).
  - *Output*: pick the device, listed once per audio driver with that driver's latency; the lowest number starts the
    click soonest (e.g. ~11 ms instead of ~110 ms on Windows' default driver).
- **Tuner…** (Ctrl+T): YIN pitch detection (±1 cent in tests), needle ±50 ¢, tunings from the library (Standard,
  Drop D, D Standard, Drop C, B Standard, 7-string) or chromatic, adjustable A4, input device/channel picker
  (pick your interface's guitar input; the system default may be a webcam mic).
  - *Bend trainer*: play a fretted note, bend it ½ / 1 / 1½ / 2 steps; the needle shows cents from the target.
  - Level readout in dBFS and **Save last 20 s** is a raw input as WAV, used for troubleshooting.
  - *Sensitivity* (−40 … −80 dBFS): for low-gain inputs, slide right until picked notes register but the idle input
    doesn't.
- **Recorder…** (Ctrl+R):
  - *Takes*: record from your input, play back, loop an A–B region
    seamlessly, **Speed** 50–100 % without changing pitch. Attach a take to a practice item, day and (optionally) exercise;
    Progress lists each day's takes with an **Open** button.
  - *Looper*: a loop of 1–16 bars at a tempo, with its own click and a one-bar count-in. **● Record layer** records the
    next whole pass as a layer (up to 8; press again while recording to record the layer after it too), or 2 or 4
    passes for a layer longer than the loop (a solo over a short chord loop: its passes play in turn). The bar before a
    recording counts in, even with the click off. Each layer has its own volume and **Mute**; **Undo layer**,
    **Clear**, **Save as take** mixes the layers into a take. It plays through the Metronome's output when that's on
    the input's driver. **Calibrate** measures your setup's round-trip latency
    once (8 clicks out, heard back on the input: pickups or a mic near the speakers, a cable, or an interface loopback
    input) so layers land on the beat; a slider fine-tunes it.
  - To hear yourself while playing along, use your interface's direct monitoring (the app doesn't route the live input
    to the output).
- **Ear Trainer…** (Ctrl+E): hear an interval or a chord, pick what it was, get scored. Choose the key (any of 12
  tonics, major or natural minor) and tick exactly what to practise: the 12 intervals (m2 … P8; ascending, descending,
  together or mixed; from the key's root or from any note of the key) or the key's diatonic chords (I … vii° triads
  and Imaj7 … viiø7 sevenths).
  - More chord types built from the key's notes, offered only on the degrees where they're real chords: sus2, sus4,
    add9, 6th and 9th chords (e.g. in C major Vsus4 but no IVsus4).
  - Chords from outside the key: **borrowed** from the parallel key (in C major iv, ♭III, ♭VI, ♭VII and their
    sevenths; in minor I, IV, ♮vi …) and, in minor keys, the **harmonic minor**'s (V, V7, vii°, vii°7, III+, i(maj7)).
  - **Ask the ones I miss more often** (on by default) weights the questions by your all-time results: an item you
    usually miss comes up 3–4 times as often as one you always get.
  - *Melodies* (dictation): hear a 3–8 note melody in the key (after the key chord) and write it down with the degree
    buttons 1–8 (or keys 1–8, Backspace, M to hear yours); scored per note and per melody.
- **Rhythm Trainer…** (Ctrl+Y): read and play rhythms in multiple time signatures. Each meter has built-in rhythms from level 1  to 5, with any BPM, 
  - **New random** makes up a one-bar rhythm at a level (1–5) in the meter, from the same building blocks as the
    built-in ones; it stays in the list until the next one.
  - **Your own rhythms**: build one by clicking notes and rests (whole … 32nd), with **Dotted**, **Triplet** and
    **Tie** for the next/last note. Notes that won't fit in what's left of the bar are greyed
    out and a full bar starts the next one (up to 4), so the bars always add up. **Listen** plays it once after a count-in. The selected rhythm
    is loaded to start from (keep a random one you like, or change a built-in one). Name it and **Add**: it's listed
    with a ★ for that meter; **Type it instead** is the same rhythm as text
    (`w h q e s t`, `.` dot, `r` rest, `~` tie, `[3 e e e]` tuplets incl. 5, 6, 7, `|` between bars), which you can
    also type or paste.
  - **♪ Rhythm** on a Rhythm item of the week (or Ctrl+Shift+Y) opens the trainer for it: **Log score** goes to that
    item's notes for its day.
  - **Score my playing** records your input during your bars on the same stream as the click, compensating the
    latency measured by Recorder → Looper → Calibrate. Each note you play is matched to the rhythm.  folder.
  - **Log score** adds the last take to today's notes of a Rhythm block (or Theory · Rhythm reading).
- **MIDI Player…** (Ctrl+I): play along with songs or routines from any MIDI file. **Import MIDI…**  so they're there
  every time; rename or delete them there (your original is never touched). Sounds come from the bundled GeneralUser GS
  SoundFont (see `src/GuitarPractice.App/Assets/SoundFont/README.md`). Practice controls: **Speed** 25–150 % (pitch
  unchanged), **Mute** a track to play that part yourself or **Solo** one to learn it, **Loop bars** (or *Loop this
  bar*, or **All** for the whole song), a one-bar **Count-in** at the song's tempo (optionally before every loop
  pass), a **Click** on every beat that follows the song's tempo changes, time signatures and your speed (bar starts
  accented; its own volume), volume (0–200 %; a soft limiter keeps it clean) and a volume per track. 
  - **♫ Play along** (timer row; Tools → Play along with MIDI, Ctrl+Shift+I) opens the player for the selected practice
    item; press **Link** to attach the current file to it, so next time it opens straight away.
- **Progress…** (Ctrl+P): per block: streak, recent rating, minutes practised; per exercise (name + note value): best
  and latest BPM and progress toward its target. Set your own targets per exercise, or a block target as the fallback.
  A BPM chart with a line per exercise (up to four) and dashed target lines, a minutes-per-day chart, and a day table
  you can edit for any date. 
  **What's tracked** (bottom left) leaves categories or single blocks out of tracking, e.g. Warmup or Theory; their
  history is kept. 

The metronome, tuner and recorder each open their own audio stream, so they can run at the same time.

**File → Settings…** (Ctrl+,): Appearance → Theme: Light (default) or Dark.

## Building from source

Requires the .NET 10 SDK.

```bash
dotnet run --file scripts/bootstrap.cs
dotnet run --project src/GuitarPractice.App
```

The same commands work on Windows, macOS and Linux (the scripts are C# files run by the .NET SDK). The bootstrap
restores the local tools (`dotnet-ef`, `vpk`), builds and runs the tests. `-- --reset` also deletes your local
database (not the migrations: released versions depend on them).

On Linux, a build from source uses the PortAudio library from the `PortAudioSharp2` package, which needs JACK's client
library: `sudo apt install libjack-jackd2-0` (Debian/Ubuntu). The released AppImage doesn't: it ships its own
PortAudio build with ALSA only.

Model changes: `dotnet run --file scripts/sync-db.cs` adds an `Auto_<timestamp>` migration when the model changed (VS
Code runs it before every F5 launch); commit the new files in `Persistence/Migrations`.

The database lives at `%LOCALAPPDATA%\GuitarPractice\practice.db` (Windows) or
`~/Library/Application Support/GuitarPractice/practice.db` (macOS) or `~/.local/share/GuitarPractice/practice.db` (Linux). It is backed up to `practice.db.bak` before any
migration runs. Delete it to start fresh. The same folder holds `recordings`, `midi` and `diagnostics` (Tuner input
recordings and `crash-….txt` reports: the newest 20 crashes, with the stack trace). The installed
app and a build from source share it. If a newer version has already upgraded the database, an older one refuses to
open it (with a message) instead of failing halfway.

## License

Trellis is free software under the GNU Lesser General Public License, version 3 ([COPYING.LESSER](COPYING.LESSER)),
which builds on the GNU General Public License, version 3 ([COPYING](COPYING)). The bundled GeneralUser GS SoundFont has its own license
([src/GuitarPractice.App/Assets/SoundFont/README.md](src/GuitarPractice.App/Assets/SoundFont/README.md)).

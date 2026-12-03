# QWERTY-Remap

Play the Roblox **visual piano** (88 keys, A0–C8) from your normal computer keyboard — **one note per key**, no Shift/Ctrl chords to remember. QWERTY-Remap sits between your keyboard and Roblox: you press *your* key, it sends the right Roblox key combination.

- **Default layout:** an EK398-style full keyboard (tested on a 98-key board with numpad), tuned with a computer search so common songs stay comfortable for two hands on one keyboard.
- **Remap any note to any key** and save it as a profile.
- **MIDI converter built in:** open a `.mid` file and get a sheet written with *your* keys, with a difficulty level, transpose, and a preview that plays the song and lights up the keys.
- Windows only. No AutoHotkey, no install: one `.exe`.

> **Status: v0.1, early test version.** Please report what works and what does not — see [TESTING.md](TESTING.md).

---

## 1. Download

1. Go to the **[Releases](../../releases)** page and download `QWERTY-Remap-win-x64.zip`.
2. Unzip it anywhere (e.g. your Desktop). You get a single file: `QWERTY-Remap.exe`.
3. Double-click it.

> **Windows SmartScreen / antivirus warning?** The app is not code-signed (certificates cost money), and a program that watches and blocks keyboard keys looks suspicious to Windows by nature. If you see "Windows protected your PC": click **More info → Run anyway**. The full source code is in this repository and the exe is built from it by GitHub Actions, so you can inspect or build it yourself (see [Building](#building-from-source)).

No administrator rights are needed. (If Roblox is run as administrator, run QWERTY-Remap as administrator too, otherwise Windows will not let it send keys to Roblox.)

## 2. Quick start (2 minutes)

1. Open **Roblox** and join a game with the visual piano. Press the piano's key to sit at it so the on-screen keys appear.
2. In QWERTY-Remap, stay on the **Play** tab and click **Start**.
3. Click into the Roblox window and play. Each key shows its note on the picture of the keyboard; e.g. `Space` plays G1, `a` plays F2, `q` plays F♯2.
4. When you are done, press **Pause** on your keyboard (or click **Stop** with the mouse) to get your normal keyboard back.

![Play tab](docs/images/1-play.png)

| # | What it is |
|---|---|
| 1 | **Start / Stop** button. While running it says **Stop**. |
| 2 | Status. Green *RUNNING* means the keyboard is remapped. |
| 3 | *Disable every other key while running* — keeps stray keys (Enter, Windows key, letters) from typing into Roblox chat. Leave it on. |
| 4 | Two pictures that light up green as you play: the **piano** (A0–C8, with the key you press written on each piano key) and the **keyboard** (each key shows its note). Dark tiles/keys are sharps. |

![Running](docs/images/4-running.png)

> ⚠️ **While running, every other key is disabled** — including Alt+Tab, the Windows key and Alt+F4. Use the mouse, or press **Pause** to stop. (Ctrl+Alt+Del always works; it cannot be blocked by any program.) Pause also **starts** the piano when it is stopped, even if the window is in the background.

### Shift/Ctrl hold (ms)

Roblox's piano plays black keys as `Shift + key`. If black notes sometimes sound like the white note next to them, raise **Shift/Ctrl hold** to about `15`. Leave it at `0` if everything sounds right.

## 3. Changing the layout

Open the **Layout** tab.

![Layout tab](docs/images/2-layout.png)

| # | What it is |
|---|---|
| 1 | Choose a saved layout. **EK398 (default)** is built in and cannot be overwritten — use *Save as…* to make your own copy. |
| 2 | **Save / Save as / Delete / Import / Export / Reset.** Export writes a small `.json` you can send to a friend; Import loads one. |
| 3 | The **piano**, laid out like the real thing. Each piano key shows the computer key mapped to it. Click a piano key to select that note. |
| 4 | The keyboard. Click a key to jump to the note on it. Pale keys (Shift, Ctrl, Alt, Win) cannot be used. |
| 5 | The 88 notes. *Your key* is the key you press; *Roblox key* is what the app sends to Roblox for that note. |
| 6 | **Assign key** — select a note (in the list or on the piano), click Assign key, then press the physical key you want. If that key already played another note, the two notes **swap**, so you never end up with a duplicate. **Clear** removes a note's key. |

**Built-in layouts** (pick them in the Layout box; they cannot be overwritten, use *Save as…* to make your own copy):

- **EK398 (default)** - tuned by computer search so common songs stay comfortable for two hands.
- **Piano flow (preset)** - laid out like a piano: white notes run low to high, left to right, along the number row, A row and Z row (numpad included), and sharps sit on a row above. Easier to learn by eye, but chords are generally harder to reach than with EK398.

Your layouts are saved in `%AppData%\QWERTY-Remap`.

Tip: keys on a laptop may need **Fn-lock** switched so F1–F12 act as plain F-keys (not volume/brightness). If an F-key does not register, try this first.

## 4. Converting a MIDI file to a sheet

Open the **MIDI converter** tab. The sheet uses the keys **of the layout you have selected**, so change layout first if you want a different one.

![MIDI converter](docs/images/3-converter.png)

1. **Open MIDI file…** (or start the app with a `.mid` file: drag it onto `QWERTY-Remap.exe`).
2. **Tracks** — tick the tracks to include (drums are off by default).
3. **Difficulty**
   1. Melody only
   2. Melody + bass
   3. Comfortable — chords of at most 4 notes that fit one hand
   4. Playable — everything except chords no hand can reach (default)
   5. Full — every note, even if impossible
4. **Transpose** shifts the song in semitones; **Auto** picks a shift that fits the 88 notes. **Notation** and **Show** change how the sheet is written (see below). **Bar lines** adds `|`.
5. The line under the options shows how many notes were kept, how many chords are *strained* or *impossible*, and a difficulty score.
6. **Copy sheet** copies the whole sheet as a single line. **Save .txt** saves it.
7. **Play preview** plays the song with a built-in piano sound at the chosen **Speed**. The sheet works as a guide: the **current token is highlighted green** and scrolls into view, the piano and keyboard pictures light up the keys to press, **amber** tokens are strained chords and **red** ones are impossible. **Click any token** to start from there.

### How to read the sheet

- One token = one note you press. `[ad]` = a chord: press those keys together.
- **Extended** notation: every slot is one 16th note (4 per beat). A `-` is an empty slot (a rest or a held note). So `a - - - a -` is two `a` presses with rests between. Every note, chord and `-` is separated by one space.
- **Standard** notation: notes separated by spaces, no timing slots.
- A key with a longer name is written in braces: `{Enter}`, `{N7}` (numpad 7), `{Bksp}`. Characters that are also notation symbols (`[ ] - | { }`) are written in braces too.

## Roblox key reference

The app translates your key into what Roblox expects:

| Notes | Roblox key |
|---|---|
| C2–C7 white keys | the plain key (`1234567890qwertyuiopasdfghjklzxcvbnm`) |
| C2–C7 black keys | **Shift** + key of the white note below |
| A0–B1 (lowest octaves) | **Ctrl** + `1234567890qwert` |
| C♯7–C8 (highest) | **Ctrl** + `yuiopasdfghj` |

## Troubleshooting

| Problem | Try this |
|---|---|
| Nothing happens in Roblox | Click inside the Roblox window after pressing Start. Sit at the piano so its keys are showing. If Roblox runs as administrator, run QWERTY-Remap as administrator too. |
| Windows blocks the exe | See [Download](#1-download). Choose *More info → Run anyway*. |
| Antivirus quarantines it | Add an exception for `QWERTY-Remap.exe`, or build it yourself from the source. |
| Black notes sound like white notes | Raise **Shift/Ctrl hold** to 15–25 ms. |
| An F-key does nothing | Switch Fn-lock so F1–F12 are real F-keys. |
| A numpad key plays the wrong note / nothing | The app identifies keys by their physical position, so NumLock on or off should not matter. If it does, please report it with your keyboard model. |
| I'm stuck and can't type | Press **Pause**. If the app is frozen, **Ctrl+Alt+Del → Task Manager → end QWERTY-Remap**. The keyboard hook is removed automatically when the program ends. |
| My keyboard has no numpad / different keys | Assign notes to the keys you do have in the Layout tab, or use a layout exported by a friend. |
| No sound in preview | Preview plays through your default audio output device. Check the Windows volume mixer; the keys still light up without sound. |
| Some keys never register when pressing many at once | Cheap keyboards can only report a limited number of simultaneous keys ("ghosting"). This is a hardware limit. |

## Building from source

Requires the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows.

```powershell
dotnet run --project src/QwertyRemap
```

Single-file release build (what GitHub Actions does):

```powershell
dotnet publish src/QwertyRemap/QwertyRemap.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

To publish a release: push a tag such as `v0.1.4` (keep it equal to `<Version>` in the csproj); the workflow in `.github/workflows/build.yml` builds the exe and attaches `QWERTY-Remap-win-x64.zip` to a GitHub Release.

## How it works

A low-level Windows keyboard hook (`WH_KEYBOARD_LL`) identifies each physical key by its scan code and swallows it; the app then sends the matching Roblox key (with Shift/Ctrl for black keys) using `SendInput`. Keys the app sends itself are ignored by the hook, so nothing loops. Nothing is sent over the network and no data is collected.

## License

[MIT](LICENSE)

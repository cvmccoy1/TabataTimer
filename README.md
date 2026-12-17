# Tabata Timer

A standalone WPF desktop application for Tabata and custom interval training. Create, manage, and run any number of named interval sequences, each with configurable wait, repeat, work, and rest times — optionally with spoken exercise call-outs via Windows text-to-speech. Sequences can be organised into a hierarchical folder structure for easy browsing.

<p align="center">
  <img src="docs/images/main-window.png" alt="Main screen with folders and sequence cards" width="560">
  &nbsp;
  <img src="docs/images/timer-window.png" alt="Timer screen during a Work phase with an exercise call-out" width="320">
</p>

<p align="center">
  <img src="docs/images/edit-sequence-window.png" alt="Sequence Editor with timing sliders and a Call Out list in Repeat mode" width="560">
</p>

---

## Requirements

| Requirement | Details |
|---|---|
| OS | Windows 10 or Windows 11 (64-bit) |
| IDE | Visual Studio 2022 (for building from source) |
| SDK | .NET 8 SDK — included with VS 2022, or download from https://dotnet.microsoft.com/download/dotnet/8.0 |

---

## Building

### Option A — Visual Studio 2022
1. Open `TabataTimer\TabataTimer.sln` in Visual Studio 2022 (it contains the app and the test project)
2. NuGet packages restore automatically on first open
3. Press **F5** to run, or **Build → Publish** to produce a standalone executable

### Option B — Command line (build.bat)
Run `build.bat` from the project root. The self-contained single-file executable is written to `.\publish\TabataTimer.exe`.

```cmd
cd C:\git\TabataTimer
build.bat
```

---

## Running Tests

Unit tests live in `TabataTimer.Tests` (xUnit). Run them from **Test → Test Explorer** in Visual Studio, or from the command line:

```cmd
cd C:\git\TabataTimer
dotnet test TabataTimer\TabataTimer.sln
```

| Test class | Covers |
|---|---|
| `CallOutEngineTests` | Follow / Repeat / Random selection, multi-option slots, `*` mid-work marker |
| `TimerWindowViewModelTests` | Phase flow, round counting, warning / phase-end / final beeps, call-outs, Pause / Stop / Exit, volume |
| `MainWindowViewModelTests` | Folder navigation, breadcrumbs, folder and sequence create / copy / edit / move, drag-drop reordering |
| `EditSequenceWindowViewModelTests` | Field validation, duplicate names, OK / Cancel results, Call Out list add / remove / reorder |
| `SettingsManagerTests` | JSON save / load round-trip, missing and corrupt settings files |
| `TabataSequenceTests` | Time and total-duration display formatting |
| `ConverterTests` | `BoolToVisibilityConverter` and `EnumToBoolConverter` |

The timer tests drive `TimerWindowViewModel.Tick()` directly (exposed to the test project with `InternalsVisibleTo`) and use fake audio and TTS services from `TabataTimer.Tests/Fakes`, so they run instantly and make no sound.

---

## Features

### Main Screen

The main screen shows the contents of the current folder level. Folders are listed first, followed by sequences.

**Header controls**

| Control | Description |
|---|---|
| ◀ BACK | Navigates up one folder level (hidden at root) |
| 📁 NEW FOLDER | Creates a new folder at the current level |
| + NEW SEQUENCE | Opens the sequence editor to create a new sequence |

**Breadcrumb bar** — displays the current navigation path (`Home › Folder › Subfolder`). Click any breadcrumb to jump directly to that level. Breadcrumbs also act as drag-drop targets.

**Folder cards** — each folder shows its name and item count, with buttons:

| Button | Behavior |
|---|---|
| ▲ / ▼ | Reorder the folder within the current level |
| 📂 OPEN | Navigate into the folder |
| ✏ EDIT | Rename the folder |
| ⎘ COPY | Deep-copy the folder (including all nested content) with a new name |
| 🗑 DELETE | Delete the folder and all its contents (with confirmation) |

**Sequence cards** — each sequence shows its **Wait / Repeat / Work / Rest** values, with buttons:

| Button | Behavior |
|---|---|
| ▲ / ▼ | Reorder the sequence within the current level |
| ▶ START | Launches the timer for this sequence |
| ✏ EDIT | Opens the sequence editor |
| ⎘ COPY | Duplicates the sequence with a new name |
| 🗑 DELETE | Deletes the sequence (with confirmation) |

**Drag and drop** — any folder or sequence card can be:
- Dragged onto another **folder card** to move it into that folder
- Dragged onto a **breadcrumb** to move it to that folder level
- Dragged **between cards** in the current view to reorder it — an orange insertion line shows the target position; folders can only be reordered within the folder section and sequences within the sequence section

---

### Folder Dialog (New / Rename)

A compact dialog used for both creating and renaming folders.

- Name field with live validation: empty names and duplicate names (case-insensitive, within the same level) are rejected inline
- Confirm button reads **Save Folder** when creating or **Update Folder** when renaming
- Enter confirms, Escape cancels

---

### Sequence Editor (New and Edit)

- Fields: **Name**, **Wait to Start**, **Repeats**, **Work Time**, **Rest Time**
- Each time field has a linked **slider + text box** — editing either one updates the other
- Sliders support click-to-position (clicking anywhere on the track jumps the thumb to that point)
- **Call Out section** — configure spoken exercise announcements (described below)
- **Validation** prevents saving when:
  - Name is blank
  - A sequence with the same name already exists at the current folder level (case-insensitive)
  - Any numeric field is outside its allowed range
- Validation errors shown inline; the Save button is disabled until all fields pass
- **Cancel** discards changes; **Save / Update** commits

#### Field Limits

| Field | Minimum | Maximum |
|---|---|---|
| Wait to Start | 0 sec | 30 sec |
| Repeats | 1 | 25 |
| Work Time | 1 sec | 120 sec |
| Rest Time | 1 sec | 30 sec |

All limits are defined once in `Constants.cs` (`TimerConstraints` class). Changing a value there automatically updates the sliders, validation logic, and error messages everywhere in the app.

---

### Timer Screen
Launched via the **Start** button on a sequence card.

#### Display Elements

| Element | Description |
|---|---|
| Sequence Name | Displayed at the top |
| Phase Label | Current phase — READY, WAIT, WORK, REST, or DONE — color-coded |
| Exercise Call-Out | Large text label showing the current exercise name (when TTS is active) |
| Countdown Timer | Large MM:SS display counting down the current phase |
| Total Time | MM:SS count-up of total elapsed workout time, starts at 00:00 |
| Round | Current repeat, e.g. `3 of 8`; shows `0 of N` before the first Work phase begins |

#### Phase Colors

| Phase | Color |
|---|---|
| Ready (idle) | Gray |
| Wait | Gray |
| Work | Green |
| Rest | Orange-Red |
| Done | Yellow |

#### Timer Flow

```
START -> [Wait] -> Work -> Rest -> Work -> Rest -> ... (N repeats) -> DONE
```

The Wait phase is skipped when Wait to Start is 0. The Round counter increments at the start of each Work phase. After the final Work phase completes, the timer stops and shows DONE, then speaks "Workout complete. Great job!"

#### Controls

| Button | Behavior |
|---|---|
| Start | Begins the sequence from the beginning |
| Pause | Freezes the timer and cuts off any speech in progress; label changes to Resume to continue |
| Stop | Stops, cuts off any speech in progress, and fully resets to the initial state |
| Exit | Stops the timer and closes the Timer window |

#### Audio — Tones

| Event | Sound |
|---|---|
| Warning countdown (3, 2, 1 sec before end of each phase) | Short single high tick (880 Hz, 90 ms) |
| End of phase transition | Double beep (660 Hz x2) |
| Workout fully complete | Ascending three-tone fanfare (C5, E5, G5) |

Tones are synthesized as PCM WAV files when the Timer window opens and played via WPF `MediaPlayer`, which correctly routes audio to the Windows default output device including HDMI and Bluetooth. Each tone's player is opened once up front and reused, so tones start on the second with no load delay.

#### Audio — TTS Call-Outs

A sequence can be configured to announce the current exercise aloud at the start of each Work phase using Windows text-to-speech. This is configured per-sequence in the editor.

**Call Out Modes**

| Mode | Behavior |
|---|---|
| Off | No spoken call-outs (default) |
| Follow | Speaks each entry in order once; blanks are skipped |
| Repeat | Cycles through the list repeatedly |
| Random | Picks a random exercise each time; refills the pool when all have been used |

**Call Out List** — each entry corresponds to one repeat slot:
- A slot may be a single exercise (e.g., `Jumping Jacks`) or multiple comma-separated exercises (e.g., `Burpees, Mountain Climbers, Squats`)
- When a slot has multiple exercises, one is chosen **randomly** without repeating any option that has already been called out earlier in the sequence; only after every option in the slot has been used will any option repeat
- In Follow mode the list is auto-sized to match the Repeats count; in Repeat and Random modes entries can be freely added or removed up to the Repeats limit
- Entries can be **dragged to reorder** using the `≡` handle on the left of each row

**Voice Selection** — any installed Windows TTS voice can be chosen; a **Test** button previews the selected voice. The chosen voice is stored per-sequence.

**Timing** — the exercise name is spoken 2 seconds after entering each Work or Rest phase, so the announcement does not overlap with the end-of-phase beep of the preceding phase.

**Pre-synthesis** — when the Timer window opens, every exercise in the sequence's Call Out list (plus "Switch" and "Workout complete. Great job!") is synthesized in the background and cached, so call-outs play immediately instead of waiting for speech to be generated. Speech never delays the countdown or the warning beeps.

#### Volume and Warning Beep

- **Volume slider** — adjusts the level of all sounds and TTS
- **Warning Countdown Beep checkbox** — when checked, a warning tick plays at 3, 2, and 1 seconds before the end of every phase. The end-of-phase beep and final fanfare always play regardless of this setting.

---

## Settings Persistence

All settings are saved and restored automatically between sessions. No manual save step is required.

| Setting | Persisted |
|---|---|
| Folder hierarchy (names, nesting) | Yes |
| All sequences (name, wait, repeats, work, rest, call-out config, voice) | Yes |
| Volume level | Yes |
| Warning Beep on/off | Yes |
| Main window position | Yes |
| Timer window position | Yes |
| Editor window positions (per sequence) | Yes |

Storage location: `%APPDATA%\TabataTimer\settings.json`

---

## Project Structure

```
TabataTimer/
├── build.bat                            <- Command-line build and publish script
├── README.md                            <- This file
├── CLAUDE.md                            <- AI assistant conventions for this project
├── docs/images/                         <- README screenshots
├── TabataTimer.Tests/                   <- xUnit test project (see Running Tests)
│   ├── Fakes/                           <- Fake audio, TTS and settings services
│   └── *Tests.cs                        <- One test class per service / ViewModel
└── TabataTimer/
    ├── TabataTimer.sln                  <- Solution: app + tests
    ├── TabataTimer.csproj               <- Project file (.NET 8, WPF, win-x64, self-contained)
    ├── App.xaml / App.xaml.cs           <- Application entry point and global dark theme styles
    ├── Constants.cs                     <- All field min/max limits (single source of truth)
    ├── Models/
    │   └── TabataSequence.cs            <- TabataSequence, SequenceFolder, WindowLayout, AppSettings
    ├── ViewModels/
    │   ├── ViewModelBase.cs             <- Base class (ObservableObject)
    │   ├── MainWindowViewModel.cs       <- Folder navigation, sequence/folder CRUD, drag-drop logic
    │   ├── FolderViewModel.cs           <- Wraps SequenceFolder for display
    │   ├── BreadcrumbItem.cs            <- Navigation breadcrumb data (name, folder ref, command)
    │   ├── TabataSequenceViewModel.cs   <- Wraps TabataSequence for display
    │   ├── EditSequenceWindowViewModel.cs  <- Sequence editor form logic and validation
    │   └── TimerWindowViewModel.cs      <- Active timer state, phase control, call-out dispatch
    ├── Views/
    │   ├── MainWindow.xaml / .cs        <- Main screen: folder/sequence list, breadcrumbs, drag-drop
    │   ├── FolderNameWindow.xaml / .cs  <- Folder create/rename dialog
    │   ├── EditSequenceWindow.xaml / .cs   <- Sequence editor
    │   └── TimerWindow.xaml / .cs       <- Active timer screen
    ├── Services/
    │   ├── Interfaces/
    │   │   ├── IAudioService.cs
    │   │   ├── ICallOutEngine.cs
    │   │   ├── ISettingsManager.cs
    │   │   └── ITtsService.cs
    │   ├── AudioService.cs              <- PCM WAV tone synthesis and reusable MediaPlayer playback
    │   ├── CallOutEngine.cs             <- Exercise selection logic (Follow/Repeat/Random modes)
    │   ├── MediaPlaybackThread.cs       <- Long-lived STA thread + Dispatcher that owns MediaPlayers
    │   ├── SettingsManager.cs           <- JSON persistence to %APPDATA%
    │   ├── TtsService.cs                <- Windows.Media.SpeechSynthesis TTS with phrase caching
    │   └── WindowLayoutService.cs       <- Window position/size helpers
    ├── Converters/
    │   ├── BoolToVisibilityConverter.cs <- bool → Visibility (supports ConverterParameter=Invert)
    │   └── EnumToBoolConverter.cs       <- Enum value → bool (for radio-button binding)
    └── Resources/
        └── tabata.ico                   <- Application icon
```

---

## Dependencies

| Package | Version | Purpose |
|---|---|---|
| CommunityToolkit.Mvvm | 8.2.2 | `[ObservableProperty]` and `[RelayCommand]` source generators |
| Newtonsoft.Json | 13.0.3 | Serializing settings to and from JSON |

TTS uses `Windows.Media.SpeechSynthesis` (WinRT API), available directly in .NET 8 Windows applications. No additional packages required. All other functionality uses the .NET 8 and WPF standard libraries.

---

## Developer Notes

**Changing field limits** — edit `TimerConstraints` in `Constants.cs` only. Slider bounds are set in the `EditSequenceWindow` constructor; validation messages are built dynamically from the same constants. No other files need to change.

**Folder navigation** — `MainWindowViewModel._folderPath` is a `List<SequenceFolder>` that tracks the current navigation level. An empty list means root. `CurrentSequences` and `CurrentSubFolders` are computed properties that read from either `AppSettings.Sequences`/`AppSettings.RootFolders` (root) or the current folder's own collections. All CRUD and reorder operations go through these properties so they work correctly at any depth.

**Drag-and-drop (main window)** — initiated in `MainWindow.xaml.cs` via `PreviewMouseLeftButtonDown` / `MouseMove` on each card. Button clicks inside cards are excluded via `IsInsideButton()`. The drag payload is the raw ViewModel object (`FolderViewModel` or `TabataSequenceViewModel`) under the format key `"TabataTimerItem"`. Three drop target types are supported:
- **Folder cards** (`FolderCard_Drop`) — move the dragged item into that folder; highlights the card's border in orange while hovering
- **Breadcrumbs** (`Breadcrumb_Drop`) — move the dragged item to that folder level
- **`ItemsGrid`** (the named `Grid` wrapping the `ScrollViewer`) — reorder the item within the current level; an orange 3px `InsertionIndicator` border is positioned at the midpoint of the nearest gap using `TranslatePoint` for scroll-aware coordinate conversion; folders are clamped to the folder section and sequences to the sequence section; the `ReorderItem` method on the ViewModel performs the actual move

**Drag-and-drop (Call Out list)** — initiated in `EditSequenceWindow.xaml.cs` via `PreviewMouseLeftButtonDown` / `PreviewMouseMove` on the DataTemplate row `Grid`. Drags from a `TextBox` source are suppressed so text editing is unaffected. The drag payload is a `CallOutItemViewModel` under format key `"CallOutItem"`. The `CallOutListGrid` named `Grid` is the drop target; it shows the same `InsertionIndicator` overlay on hover and calls `MoveCallOutItem` on the ViewModel on drop. `VirtualizingStackPanel.IsVirtualizing="False"` is set on the `ListBox` to ensure all item containers are in the visual tree for coordinate calculations.

**Button styles** — defined in `App.xaml`. Available styles: `AccentButton` (orange-red), `GreenButton`, `BlueButton`, `YellowButton`, `RedButton`, `CyanButton` (used for NEW FOLDER), `GhostButton`. All share `BaseButtonStyle` with a rounded template and pressed/disabled triggers.

**Audio routing** — `AudioService` and `TtsService` use WPF `MediaPlayer`. `Console.Beep()` and `SoundPlayer` were intentionally avoided as they use legacy Windows audio APIs that ignore the current default output device and fail silently on HDMI, Bluetooth, and Remote Desktop sessions.

**Audio threading** — each service owns a `MediaPlaybackThread`: one STA thread running a `Dispatcher` loop for the life of the Timer window. Every `MediaPlayer` is created on that thread and stays referenced until its sound ends. Creating players on short-lived threads, or letting them go unreferenced, makes sounds start late or get cut off when the garbage collector runs. `AudioService` opens one player per tone at startup and replays it with `Stop()` + `Play()`.

**TTS implementation** — `TtsService` uses the WinRT `SpeechSynthesizer` API. Each phrase is synthesized once to a temp WAV file (`TabataTts_*.wav`) and cached by voice and text; synthesis is serialized because `SpeechSynthesizer` does not support overlapping calls. `Prepare()` pre-synthesizes phrases in the background, `Speak()` returns a task that completes when playback ends, and `Stop()` cuts off any speech in progress. `TimerWindowViewModel` calls `Speak()` without awaiting it so the timer tick is never delayed. The `CallOutEngine` manages the Follow/Repeat/Random selection logic and feeds text to `TtsService`. Temp files are deleted when the Timer window closes.

**Remote Desktop audio** — if running over RDP, ensure the session is configured with "Play on this computer" under Local Resources, and that the Windows Audio and Windows Audio Endpoint Builder services are running on the remote machine. Group Policy on domain-joined machines may also need "Allow audio and video playback redirection" set to Enabled or Not Configured.

**Publishing a single-file executable** — the project is pre-configured for self-contained single-file publish targeting win-x64. Use `build.bat` or run the following from the project folder:

```cmd
dotnet publish TabataTimer.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o ..\publish
```

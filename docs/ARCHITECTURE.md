# Architecture

```
            ┌──────────────────────────── TsuFiles.App (Avalonia) ─────────────────────────────┐
 global     │ TriggerService ──► GestureDetector ──► RadialController ──► RadialWindow/DonutMenu │
 mouse/keys │   (SharpHook)        (pure state         (drag / click       (transparent,          │
 ─────────► │                       machine)            mode)               topmost window)       │
            │                                              │ drop / click                         │
 Explorer   │ SingleInstance (pipe) ── --convert files ──►│                                      │
 context    │ Home drop zone ─────────────────────────────┘                                      │
 menu       │                                              ▼                                      │
            │                                    ConversionService ──► ToastWindow (progress)     │
            │ MainWindow (settings pages) ◄──► UserDataStore (JSON in %APPDATA%\TsuMIND\TsuFiles)    │
            └──────────────────────────────────────────────┬──────────────────────────────────────┘
                                                           ▼
            ┌──────────────────────────── TsuFiles.Core ───────────────────────────────────────────┐
            │ JobQueue ──► RoutePlanner (Dijkstra over converter edges) ──► IConverter steps    │
            │ FormatRegistry · Preset · OutputPathResolver · ToolbarProfile · ProfileSelector   │
            └──────────────────────────────────────────────┬──────────────────────────────────────┘
                                                           ▼
            ┌──────────────────────────── TsuFiles.Engines ────────────────────────────────────────┐
            │ Built in: Magick (images, RAW) · PdfSharp · Pdfium · PdfPig · Svg.Skia             │
            │ DocxWriter + PDF renderer (HWPX + rhwp) over DocumentReaders (DOCX,                │
            │   XLSX, XLS, ODS, PPTX, PDF, HTML, EPUB, MOBI, FB2, Markdown) · Spreadsheets       │
            │   · OOXML variants · E-mail · Signed files · Data · E-books · CAD · Subtitles      │
            │   · Maps                                                                           │
            │ Bundled: rhwp (draws the PDFs) · 7-Zip (archives) · Markdig                        │
            │ Optional: FFmpeg · LibreOffice · Tesseract · ExifTool                              │
            └────────────────────────────────────────────────────────────────────────────────────┘
```

## Flow of a conversion

1. **Trigger** – `TriggerService` receives global input from SharpHook and feeds `GestureDetector`.
   A drag gesture (modifier + drag past the threshold) opens the donut *before* files are known.
2. **Donut** – `RadialWindow` is transparent, topmost and not activated, so Explorer's drag continues.
   The first `DragEnter` delivers the file list; `RadialViewModel` picks a `ToolbarProfile` by extension
   (`ProfileSelector`: the first normal profile that has every file's extension; for a mix of types the first
   mixed-selection profile whose checked extensions cover the files, else the one with nothing checked) and asks
   `PresetAvailability` which presets can run (disabled slices get a reason).
3. **Drop** – the slice under the cursor is a preset. `ConversionService.Start` enqueues a `ConversionJob`.
   The drop is always reported as *Copy* so Explorer never deletes the source files.
4. **Plan** – for every file, `RoutePlanner` finds the cheapest chain of converter edges from the source format to
   the target (at most 3 hops). Engine priority (Settings → Engines) breaks ties. Some edges are limited: tracing
   only starts from raster images (`ImageSourcesOnly`), and PDF → PPTX picture slides are only ever a route of their
   own (`DirectOnly`), never a step of a longer one. An envelope (a signed `.p7m`) is planned from the file inside
   it: its engine (`IEnvelopeOpener`) names that file's format, and the route opens it first, then goes on from there
   (`RoutePlanner.PlanThrough`: P7M → PDF → PNG).
5. **Run** – `JobQueue` runs steps with per-engine concurrency limits. Intermediate files live in a work folder only
   the user can open (`WorkFolders.Root`: `%TEMP%\TsuFiles` on Windows; `~/.cache/tsufiles` on Linux and
   `~/Library/Caches/TsuFiles` on macOS, mode 700, because `/tmp` is shared by every user); final outputs are named by `OutputPathResolver` (pattern, folder, conflict policy; the source is never overwritten).
   Each name stays reserved while a conversion holds it. A conversion that fails or is cancelled deletes what it began
   writing, but only at a path that was its alone: nothing was there before and no other conversion was handed the
   same name ("Overwrite"). It frees its names and removes an output folder it made if that is left empty.
   A PDF target's finishing (watermark, page numbers, password; `IPdfFinisher`) runs after the last step, on every
   PDF a file became, and once on a merged PDF.
   *Replace the original* (`OutputRule.ReplaceOriginal`, off by default) comes after that, for a finished result of
   the source's own format and extension, or another spelling of it (`.jpeg` / `.jpg`; TXT also covers scripts and
   logs, PPT also `.pps` and `.pot`, so those need the same extension). The result is first
   moved next to the source under a temporary name, then the source goes to the Recycle Bin / Trash
   (`IPlatformServices.MoveToTrash`, in the app and the command line), then the result takes its name. Windows only
   ever recycles (IFileOperation with a sink that refuses a delete it can't recycle). When the source can't go there
   (no Recycle Bin on the drive, a file open elsewhere, a read-only file), both stay and the file's notice says why,
   with a translated reason (`trash.*`). A result "Only if smaller" copied from the source leaves the source alone.
   Watch folders and files from a browser never replace.
   "Merge into one PDF" converts each file to PDF and merges with PDFsharp, preserving bookmarks, internal links,
   named destinations and page-backed AcroForm fields. Fields with colliding names get a file-position prefix.
   "Compress into one archive" packs the dropped files, unconverted, with the archive engine (`IFileCombiner`).
   "Merge videos", "Merge audio" and "Video from images" join the files, in the order picked in the merge order
   window, into one file with FFmpeg (`IMediaJoiner`); pictures become PNG through the image engines first. Like the
   other one-file jobs, the output follows "subfolder only for several files", and a join that fails or is cancelled
   is undone by the job's allocator, which deletes only paths that were the job's own.
   "Merge images" puts the pictures, in the order picked in the same window (with their layout: one under another or
   side by side, the same width or their own sizes, a gap and a background), into one image with ImageMagick
   (`IImageJoiner`), in the first picture's format. Pictures ImageMagick doesn't read become PNG first; a merged image
   over 200 megapixels is refused with its size.
6. **Report** – progress and results appear in the toast window and in Home → Recent conversions.
   Renderers check only the original source for referenced fonts. `ConversionStep.MissingFonts` reports any missing
   families to `FileResult.MissingFonts`; the toast card can offer one trusted source, while the CLI and watch jobs
   report the names without pausing conversion or installing anything.

## Files dragged from a web browser

A picture, a link to a file or a download dragged out of a browser opens the donut like a file from the file manager.
A drag gesture over a browser (`WebBrowsers`, by process name) counts as over the file manager, so the default scope
covers it; click and key gestures don't, as they read the file manager's selection.
`DraggedFiles.Read` asks `BrowserDrags` (App, reads Avalonia's drag data) first; `BrowserDrag` (Core, pure rules)
decides what in the drag is a file:

| Source | What the drag carries | What TsuFiles takes |
| --- | --- | --- |
| Chrome / Edge, Windows | the picture as a virtual file (`FileGroupDescriptorW` + `FileContents`, which Avalonia 12 gives as a storage item without a local path), a `.url` virtual file for links, `UniformResourceLocatorW`, `text/x-moz-url`, `HTML Format` | the picture's own bytes; for a link, its address |
| Firefox, Windows | the picture written to `%TEMP%` (`CF_HDROP`), `text/x-moz-url`, file promise formats | the temporary copy (a local file in the temp folder *and* a web address on the drag) |
| Chrome / Firefox, Linux | `text/x-moz-url`, `_NETSCAPE_URL`, `text/html` (Avalonia turns `text/uri-list` into local files only and drops http addresses) | the address |
| Safari / Chrome, macOS | file promises (not receivable through Avalonia), `public.url`, `public.html`, sometimes picture data | the address, else the picture data |

Rules, in order: files handed over with their bytes (never `.url` shortcuts or programs); the picture itself when the
drag carries it as a `data:` address or as pixels; a picture that only has an address (an HTML fragment that is one
`<img>` and no text, or a Firefox file promise); a `DownloadURL` a page sets; links only when the address ends in an
extension TsuFiles converts and isn't a web page (`.html`, `.php`, none). Plain text is never read. `data:` addresses are decoded.

Until the conversion runs, the files stand as **placeholders** (`WebDrop`): paths in `%TEMP%\TsuFiles\web\<drop>\drop\<n>\`
(`web/` in the work root on Linux and macOS) named like the file will be, so the donut picks the profile by extension without touching the network. No HEAD request
is made: a picture without an extension stands as `.jpg` and a link without one isn't offered. `ConversionService.Start`
gives the job a `WebDropFetcher` (`ISourceFetcher`): `JobQueue` saves every source first (half of its progress), then
converts. Failures are per file (`error.web_*`), cancelling stops the save, and the job toast/ring shows both phases.
While files are saved, a badge pops up above the donut's progress ring and above the toast's progress bar with the
speed and the amounts ("2.4 MB/s · 12.3 / 48.0 MB", "· 2 of 3 files" for several): `FileResult.Transfer` holds each
file's byte count, `ConversionJob.Transfer()` sums them, and `DownloadBadge` (App) averages the speed over the last
second with the Engines page's `TransferRate` and units, rewritten four times a second and shown after 300 ms.

- **Where** (`AppSettings.BrowserDrops`, no longer on a page): the user's Downloads
  folder (`IPlatformServices.DownloadsFolder`: the shell's known folder on Windows, `XDG_DOWNLOAD_DIR` on Linux,
  `~/Downloads` on macOS) or a chosen one. "Next to the source" means this folder for these files
  (`OutputRule.SourceFolder`, set per job, never saved), so subfolder rules apply there and fixed folders stay fixed.
- **Save only the converted file**: the original goes to the drop's work folder, which `Release` deletes when the job
  ends; leftovers from a crash are deleted at start-up after a day.
- **No downloads** ([ADR-0014](adr/0014-chi-chuyen-doi-word-excel-pdf-anh.md)): a drag that brought only an address stands in the donut
  under its name, and converting it fails with `error.web_links_off` ("save it from the browser first") without a
  request. `WebFileSaver` writes what the drag did bring: 2 GB cap, 30 s without data at most.
  Every network path of the product is declared in `network-egress.json` and checked by
  `.standards/scripts/check-network-egress.sh`.
- **Names and safety**: the name the browser gives, else the page's name, else the address; then the first bytes decide the
  extension of pictures and PDFs (`.jpg` that is WebP becomes `.webp`). Names are cut to a plain file name (no folders,
  no device names, at most 120 characters) and never replace an existing file (`name (2).ext`). Programs, installers and
  scripts are refused by extension and first bytes; nothing saved is ever run, and every file goes
  through the same converters as any other.
- **Mark of the Web** (`Platform/MarkOfTheWeb`, Windows): every saved file gets a `Zone.Identifier` stream as a
  browser's download would (`ZoneId=3`), so SmartScreen, Office's block on macros from the internet and Protected View still apply. `JobQueue`
  copies a source's mark onto the files converted from it (also for "Save only the converted file"), and onto an
  archive packed from many files when any of them has one (files inside folders too, links not followed); a folder
  result is left to its engine (the archive engine marks what it unpacked). A drive without NTFS streams gets no mark, and
  that never fails a conversion.

## Donut control

`Controls/DonutMenu.cs` draws the ring itself (no child controls) for speed. `DonutGeometry.cs` holds the pure math
(slice angles, hit testing) and is unit tested. Animations are small springs advanced per frame;
`Motion.Enabled == false` (*Reduce animations*) snaps them.

The donut has one face with the fixed presets of its `ToolbarProfile` (`BuiltInData.CreateProfiles`,
[ADR-0014](adr/0014-chi-chuyen-doi-word-excel-pdf-anh.md)); `RadialViewModel` greys out a slice that can't convert the
files and says why. In click mode the arrows move, Enter or Space converts and Esc closes (`DonutMenu.Keyboard.cs`).
During a drag the window has no keyboard focus and needs none.

## Crop video

"Crop video" (`crop-video`, after Cut a clip on the back of the video donut, #830) is a group of ordinary
conversions, not a window: each preset keeps the video's own format (MP4 for VOB and DV, whose fixed frame sizes would
stretch the crop back: `VideoCrop.TargetFor`) and sets `MediaOptions.CropFrame` to `auto` or a `width:height` ratio
(`Core/Presets/VideoCrop`).

- A ratio crops the largest centred box of the upright picture with square pixels (`MediaEncoding.RatioBox`); a video
  already that shape is refused (`error.crop_same_frame`).
- Auto runs `cropdetect` (limit as a part of the range, so 10-bit and HDR read alike) over a second at five points of
  the video (the first five seconds of a short one), takes each stretch's final box and the largest of those
  (`MediaEncoding.FinalCrop`, `LargestCrop`); no black bars, or a box under a quarter of the picture, refuses the file
  (`error.no_black_bars`), and cropdetect failing everywhere is an error with FFmpeg's message.
- The crop goes before the scale filter, so the video is always encoded: an HEVC or AV1 source stays in its codec where
  the target and FFmpeg allow it (keeping 10 bits and HDR tags), the sound is copied where the container takes it, and an
  MKV keeps its subtitles and attachments.

## Settings and data

`UserDataStore` owns `settings.json` and `history.json`
(System.Text.Json source generation, atomic writes, broken files are kept as `*.broken`). The conversions and the donut of
each kind of file are built in (`BuiltInData`, [ADR-0014](adr/0014-chi-chuyen-doi-word-excel-pdf-anh.md)); the `presets.json` and
`profiles.json` of versions up to 26.12.2602 are left on disk unread.
Bump `AppSettings.CurrentSchemaVersion` and add a step to `SettingsMigrations` when the format changes.

## Localization and theming

- `LocalizationService` loads `Assets/i18n/<lang>.json` into `Application.Resources`; XAML uses
  `{DynamicResource key}`, so switching language updates the UI live.
- `ThemeService` writes the accent colour, corner radii, fonts, the reading direction and Fluent's
  `SystemAccentColor*` into application resources. Arabic reads right to left: `Styles/Soft.axaml`'s Window style
  takes `FlowDirection` from that resource, so every window mirrors; the donut, the crop canvas and animated images
  stay left to right. Light/dark surface colours are theme dictionaries in `Styles/Soft.axaml`; a user's
  `theme.json` (`CustomTheme`, see [CUSTOM-THEMES.md](CUSTOM-THEMES.md)) overrides them with theme dictionaries in
  application resources, which are searched first.
- What sits on an accent fill is `OnAccentBrush`: white or dark, whichever has the higher WCAG contrast
  (`SoftPalette.OnAccent`). `SoftPalette.ApplyAccentStates` also gives Fluent's accent controls this label instead of
  their fixed white, and their hover and pressed fills, which move away from the label when they would cost it contrast.
  New text on `AccentBrush` takes `OnAccentBrush`, never a fixed colour.
- Window zoom (`Services/UiZoom`): Theme → *Window size* (− / + and *Reset*), and in any tracked window the
  platform's command key (`HotkeyConfiguration.CommandModifiers`: Ctrl, Cmd on macOS) with the mouse wheel, plus /
  minus (Shift allowed, Alt not: AltGr is Ctrl + Alt) or 0 for 100 %. 70–180 % in 10 % steps, every window at once.
  `UiZoom.Track(window)` wraps the window's content in a `LayoutTransformControl`, so layouts see the room they really
  have. Small wheel deltas (touchpads, smooth wheels, pinching on a Windows touchpad) add up to one step per whole notch.
  Windows that can't be resized grow with the zoom (their designed width × the zoom) up to their screen, cap their
  height to it and scroll; the engine setup keeps itself on screen and scrolls its own list (`fitsItself`).
  Tracked: the main window, the preset, group, rename and merge-order editors, the engine setup, LibreOffice options,
  close, what's new and update-progress windows and `WindowService`'s message dialog. Not tracked, so at
  100 %: the donut (it has its own size), the toast and the corner notices (update, engine update, format
  request, elevation), which are placed in a screen corner like system notifications, and the crop overlay, whose
  wheel zooms the crop. Drop-down lists, context menus and tooltips open in their own popup windows outside the
  transform and stay at 100 % too. The size is `UiScale` in settings.json (1 when missing, so no schema step); it is
  written by `UserDataStore.SaveUiScale` 0.6 s after the last change (and on exit), without raising `SettingsChanged`.

## Command line and watch folders

- `TsuFiles.Cli` (`tsufiles-cli.exe`, run as `tsufiles` through `cli\tsufiles.cmd`, which Setup can put on PATH) composes the same
  pipeline as the app without any UI (`CliHost`: `UserDataStore`, `EngineRegistry`, `ConverterCatalog`, `JobQueue`)
  and reads the app's presets and engine order. It is published into the app folder, so both share one runtime and
  the bundled engines; its name is `tsufiles-cli` because `tsufiles.exe` can't sit next to `TsuFiles.exe` on a case-insensitive file system.
- `TsuFiles.Core/Watching/FolderWatcher` watches one `WatchRule` with a `FileSystemWatcher` and converts a file once it
  has kept its size and time for a moment, opens without sharing and has data at its start (downloads and copies in
  progress are skipped). A file that didn't convert gets one more turn after 10 seconds. Temporary files, unknown
  formats and dedicated output and originals folders are ignored. Links (junctions, mount points, symbolic links to
  folders or files) are never followed or converted, neither as they arrive, nor in the scan of what is already there
  (`FolderWatcher.FilesInside`), nor when a file gets its second turn; other reparse points, such as OneDrive's
  online-only files, are converted like any file. A rule may also write
  into the watched folder itself. In that case, generated file versions (path, size and modification time) and
  generated result directories are recorded in `.filee-watch-<rule hash>.json` inside the watched root. The hidden
  state file prevents those results from becoming new inputs, including after an inbox watcher restarts; a changed
  file with an old output name is accepted again. A failure to save this state is logged because results may be
  retried after restart. Removing a rule's state file also forgets its results.
  The tray app runs one per rule (`WatchFolderService`, on the Settings page, conversions in the toast and
  history); `tsufiles watch` runs one on its own, with a stable `cli` rule identity across command restarts.

## Platform code

Everything OS-specific goes through `IPlatformServices` (`TsuFiles.Core/Platform`). Windows lives in
`TsuFiles.Platform.Windows`; macOS will get its own project. Global input uses SharpHook on both.

Home → Recent conversions opens a result with `OpenFile` (the shell on Windows, `open` on macOS, `xdg-open` on Linux,
so a file is handed to its app and never started itself; only formats TsuFiles knows are offered) and, where
`SupportsOpenWith` (Windows), the shell's "Open with" dialog (`SHOpenWithDialog`, on a thread of its own because it
blocks until closed). The cards' pictures come from `HistoryThumbnails`: Skia decodes them off the UI thread, scaled
down while decoding where the format allows, from a copy read in one go so the file isn't held open, and a small cache
keeps them while the files are unchanged. For video files, FFmpeg extracts and scales a representative frame off the UI thread without locking the file.

On macOS, files reach TsuFiles from file managers other than Finder too (issue #160). The "Convert with TsuFiles" service
(`MacOSServicesProvider`) and the donut's drags (`DraggedFiles`) read file URLs first, then the older
`NSFilenamesPboardType` array of paths (`PasteboardPaths`); the service also takes plain-text lines that are absolute
paths. The donut registers those types with AppKit next to Avalonia's own, so such a drag reaches it, and a drag or
service request without readable files is logged with the types it offered. File promises (`NSFilePromiseProvider`)
can't be received through Avalonia; for a browser drag TsuFiles reads the address and HTML it also offers, which the donut
registers too (see "Files dragged from a web browser"). A click-mode donut opened for a later launch or the service forgives one loss of
focus within a second of opening (`ActivationGrace`): TsuFiles becoming the active app can take focus away from it.

A keyboard shortcut with `TriggerGesture.Clipboard` reads the clipboard instead of the selection
(`IPlatformServices.ReadClipboard`, `MacOSClipboard`): copied files (file URLs, then `NSFilenamesPboardType`; copied
files that are gone give nothing, not Finder's icon), else a picture (`PasteboardPaths.PictureTypes`, PNG first, TIFF
last). With neither on the clipboard the shortcut does nothing — it never falls back to the file manager's selection,
which for an Everywhere shortcut could sit in a Finder window in the background. A picture becomes a one-item `WebDrop`
with `SaveOnlyConverted`, so it is saved into the browser-drop folder when it converts and only the result stays. The
donut's jobs are started with `toClipboard`, and `ConversionService` puts their outputs back on the clipboard when they
finish (`CopyToClipboard`: a file URL per item, a single picture also as itself; the log also carries how many files
failed). No shortcut has `Clipboard` on by default and no settings migration adds one: the global hook can't hold the
keys back, so a preset combination would also reach the app in front (Shift + Cmd + V is Paste and Match Style in most
text fields). Whoever wants it turns the switch on in Settings → Shortcuts for a shortcut with keys of their own choosing.

The donut, the toast and the notices are transparent windows. On Windows TsuFiles keeps Avalonia's rendering defaults
(ANGLE on Direct3D 11 composed through WinUI composition, then DirectComposition, then the window's redirection
surface; software rendering when Direct3D 11 fails): each of them keeps per-pixel transparency. The log says what was
picked (`Rendering: AngleEgl with WinUIComposition`), lists the graphics adapters, carries Avalonia's own errors from
starting the GPU paths (`AvaloniaLogForwarder`), and describes each kind of transparent window the first time it
shows (`TransparentWindows`). A system backdrop (Acrylic, Mica) or an accent blur on such a window turns its
transparent area into a blurred rectangle (issue #269). TsuFiles sets neither, so one found there came from another
program: each time the window shows, a backdrop is set back to none and the accent (which can't be read back) is
turned off. For a report that still shows the wrong thing, the `TSUFILES_RENDERING` environment variable picks another
way to draw (`WindowsRendering`): `dcomp` (skip WinUI composition), `redirection` (Direct3D into the redirection
surface) or `software` (no GPU); unset or `auto` keeps the defaults. TsuFiles reads it at start. On ARM64, Avalonia's
Adreno blocklist draws on the CPU through the Microsoft Basic Render Driver (issue #236), and three values try the GPU
there again: `gpu` (Direct3D on the first adapter that isn't the Basic Render Driver), `vulkan` and `wgl` (OpenGL), the
last two falling back to software when they can't start. On Linux (X11) only `software` applies: the GPU's driver stays
in memory for as long as TsuFiles runs, also with no window open, so this is the way to a smaller tray app (issue #957).

## Explorer integration

Settings → General → "Show “Convert with TsuFiles” in the Explorer context menu" (`AppSettings.ContextMenuEnabled`) is
applied by `WindowsPlatformServices.SetContextMenu` at start-up and whenever settings change (installed builds only):

- **Classic verb** `HKCU\Software\Classes\*\shell\Filee` (`TsuFiles.exe --convert "%1"`, `MultiSelectModel` `Player`) and
  a **Send To** shortcut. Per user, no admin rights. On Windows 10 this is the entry; on Windows 11 it sits under "Show
  more options". Explorer starts one process per selected file, out of order and over many seconds, and hides the
  entry above 100 files (Send To has no such limit). The processes reach the running instance through `SingleInstance`;
  the first asks Explorer for the selection, so the donut has all of it at once (`SelectionLaunches`). When that can't
  be read (another file manager), they are collected for 350 ms and later ones join the open donut
  (`RadialController.TryAddFiles`); once a conversion took its files, later ones get a donut of their own.
- **Windows 11 top-level entry** (optional): an `IExplorerCommand` in `FileeExplorerMenu.dll`
  (`src/TsuFiles.ExplorerMenu`, plain C, no C runtime) declared by the sparse package `FileeExplorerMenu.msix`
  (`ExplorerMenuPackage.CreateManifest`: `desktop4:FileExplorerContextMenus`, `desktop5:ItemType Type="*"`,
  `com:SurrogateServer`, `uap10:AllowExternalContent`, `AppListEntry="none"`). Both files ship next to TsuFiles.exe and the
  package's external location is the install folder (`C:\Program Files\TsuMIND\TsuFiles` for a new all-users install, `/ALLUSERS`; an update keeps its folder).
  - The package is **unsigned** (publisher contains `OID.2.25.311729368913984317654407730594956997722=1`; TsuFiles has no
    code-signing certificate). Windows only registers an unsigned package with executable content **with
    administrator rights** (it installs it for all users); a per-user attempt fails with 0x80073D2B "an unsigned
    package cannot include Executable activations". Setup (`src/TsuFiles.Setup`) has those rights anyway and
    registers it on Windows 11 x64 while its option is ticked. Later the General page offers "Add to the main menu",
    which runs `Add-AppxPackage -Path … -ExternalLocation … -AllowUnsigned` in Windows PowerShell through one UAC
    prompt (`ExplorerMenuRegistration`). A signed package would register per user without a prompt.
  - The manifest version (`ExplorerMenuPackage.ManifestVersion`) is independent of the app version, so app updates
    don't need a new prompt: the DLL is loaded from the install folder and updated with the app. Bump it only when the
    manifest changes; the page then offers to add the entry again ("Outdated").
  - The DLL shows the entry only for files (not folders or items inside ZIP folders) and only while
    `%APPDATA%\TsuMIND\TsuFiles\explorer-menu.txt` exists. The app writes the title in the UI language there while the setting is
    on and deletes it when the setting is off, so switching the setting takes effect without re-registering. While the
    package is registered the classic verb is removed (Windows lists packaged commands under "Show more options" too).
  - Invoke starts `TsuFiles.exe --convert "<path>"…` next to the DLL and returns at once. Selections longer than a
    command line go through `%TEMP%\TsuFiles-convert-*.txt` (`--convert-list`, one path per line), which the app deletes.
  - Updates: Setup asks the running TsuFiles to exit (`TsuFiles.exe --quit`), then renames a `FileeExplorerMenu.dll` that
    Explorer still has loaded into its backup folder (Windows allows renaming a loaded DLL, not replacing or deleting
    it) and has Windows delete the old copy at the next restart, so updating needs no restart. An update keeps the
    registration as it was and refreshes it. Uninstall runs `TsuFiles.exe --uninstall-cleanup` (`UninstallCleanup`): it
    removes the package, the title file, the classic verb, the startup entry and downloaded engines; the uninstaller
    then asks whether to delete the settings too (they stay by default).
  - Build: `pwsh build/build-explorer-menu.ps1` downloads a pinned Zig (SHA-256 checked) into `build/.cache`, compiles
    the DLL and packs the MSIX with `build/tools/make-explorer-package.cs` (Windows' own packaging API, no SDK).
    Output: `build/.cache/explorer-menu`; CI builds it for the tests, `build/build-installer.ps1` builds it into the
    publish folder.

Debugging: `Get-AppxPackage Filee.ExplorerMenu` shows the registration (`InstallLocation` is the external location);
`Get-AppPackageLog -ActivityID <id>` explains a failed deployment. To try a local build, copy
`FileeExplorerMenu.dll` + `.msix` next to an installed TsuFiles.exe and use the button, or run elevated:
`Add-AppxPackage -Path FileeExplorerMenu.msix -ExternalLocation <folder with TsuFiles.exe> -AllowUnsigned`. Explorer picks
the entry up for new menus; if not, restart Explorer. To remove it by hand:
`Get-AppxPackage Filee.ExplorerMenu | Remove-AppxPackage`.

## Windows installer

`tsudev-files-<version>-win-Setup.exe` is TsuFiles's own installer, `src/TsuFiles.Setup` (it replaced the Inno Setup script of
1.x). It is an Avalonia program with the app's look and translations: it links `Styles/Soft.axaml` (which therefore
styles only Avalonia's own controls; TsuFiles's controls are in `Controls.axaml`), `SoftPalette` (accent, radii, font
order), `AppLanguages` and `Assets/i18n/*.json` (Setup's texts are the `installer.*` keys). To stay small it uses
Windows' own UI fonts (Segoe UI, Nirmala UI and the UI language's CJK font first; titles bold, as those CJK fonts
have no semibold) instead of the app's embedded Noto fonts.

- **Look**: one borderless 640×420 card (`SetupWindow`, its own window buttons, drag to move) whose states crossfade
  (`Views/StateViews.axaml`): Welcome (the logo springing into place, `AppLogo`; one Install button; an Options sheet
  sliding up with the language, folder, options and engines), Progress (the logo, a thin
  `ShimmerBar`), Done (`CheckBurst`, "Launch TsuFiles"), Failed ("Copy details") and the uninstaller's states.
  `SoftBackdrop` draws slowly drifting accent blobs behind it.
  Every animation runs only while the window is visible and not minimized (`FrameLoop`) and is a still picture when
  Windows' "Show animations" is off (`SetupMotion`). `/SILENT` shows only the progress card. After an
  update Setup starts TsuFiles with `--background --whats-new`, and the app reopens what was on screen.

- **Build** (`build/build-installer.ps1`): Setup is published as one self-contained, trimmed file
  (`-p:TsuFilesSetupPublish=true`), so it runs on Windows 10 1809+ x64 without .NET. Skia and HarfBuzz are resources of
  `TsuFiles.Setup.dll` rather than files .NET unpacks at start: `NativeLibraries` writes them into a new folder of its
  own before the window opens (elevated, one in `%ProgramData%` only administrators can change) and loads them by full
  path; other libraries come from System32 only. Setup draws in software, so ANGLE isn't carried.
  `build/tools/make-setup.cs` appends
  the app's publish folder as the payload: `[program][LZMA streams of all files][manifest JSON][72-byte trailer]`
  (`SetupPayload`): ~48 MB segments compressed in parallel with SharpCompress's LZMA (48 MB dictionary), programs
  first through the x86 branch filter (`X86Filter`, from the LZMA SDK) as 7-Zip and Inno Setup do. The manifest lists
  every file with its size, SHA-256 and filter, the SHA-256 of the compressed data, the version and the engines to
  offer (from `EngineDownloads`). Setup.exe's signature goes after the trailer (Setup looks
  for the trailer in front of the certificate table; the manifest is padded so the file ends on the 8-byte boundary
  signtool needs), so Setup.exe is signed after packing. The Setup program is signed before: its signature stays at
  the end of the program, Setup.exe's header stops pointing to it, and the manifest's `programSignature` lets the
  uninstaller copied out of Setup.exe (`CopyProgramTo`) point to it again, so `uninstall.exe` is signed too. The code is trim- and AOT-safe
  (compiled bindings, source-generated P/Invoke and COM); Native AOT would need the MSVC linker on the build machine
  and still couldn't link SkiaSharp's native libraries in.
- **Scope** (Phase CN2a): `/ALLUSERS` or `/CURRENTUSER` decides; with neither, the scope of the TsuFiles already
  installed (an all-users one stays so on update, never changing scope halfway), else this user
  (`PreviousInstall.ScopeFor`). The elevated copy is passed `/ALLUSERS`, since its HKCU may belong to another account.
- **Rights**: Setup starts unelevated (asInvoker) and, for an install for all users, starts itself again with
  administrator rights (one UAC prompt) and waits. The elevated copy writes what to start at the end into a file
  (`/LAUNCHFILE`), and the unelevated one starts TsuFiles from it as the signed-in user. Elevated without such a parent
  (run as administrator, a package manager), it starts TsuFiles with Explorer's token. Files in the user's folders (the log
  passed with `/LOG=` + `/USERLOG`, the launch file) are written with the signed-in user's rights; a log nobody named goes into
  `%ProgramData%\TsuFiles-Log-*`, which only administrators can change. A per-machine install outside Program Files gets a folder
  only administrators can change, and is refused where standard accounts could replace it (`MachineInstallFolder`).
- **Install** (`Installer`): checks the free space and the payload's hash first, closes TsuFiles (`--quit`, then ends
  what still runs from the folder), unpacks into `<folder>\~setup-*\new` checking every file, checks that every
  program finds the Microsoft C++ runtime it imports (next to it or in System32; `RuntimeCheck`), then swaps the files
  in (`FileSwap`: replaced and obsolete files are renamed into a backup, which works for files in use) and writes the
  uninstall entry, the shortcuts and PATH. Any failure until then puts everything back. TsuFiles's own settings (Explorer
  menu, start at sign-in, engines, a picked language) are handed to TsuFiles on its command line, as before.
- **Updates from 1.x**: the uninstall key stays `{C8686E06-8327-40A2-B0F7-3DEDD61D9248}_is1` (Inno Setup's AppId), so
  Apps & Features keeps one entry. `PreviousInstall` reads the folder and choices of an Inno Setup installation; an
  update keeps the folder and what is registered now (desktop shortcut, PATH, the top-level menu package), removes
  `unins000.*` and every file 2.0 doesn't have, and rewrites the key without the `Inno Setup: …` values. The app
  counts as installed when `uninstall.exe` (or 1.x's `unins000.exe`) is next to it (`UpdateService.IsInstalled`).
- **Uninstall**: `uninstall.exe` is Setup without its payload. Run from the install folder it copies itself to
  `%TEMP%` and waits for the copy, which removes what `uninstall.json` lists (other files in the folder stay), the
  shortcuts, the PATH entry and the key. `TsuFiles.exe --uninstall-cleanup` runs as the signed-in user (`RunAsSignedInUser`):
  the startup entry, the classic verb and the engines are theirs, and the pipe of a TsuFiles without administrator rights
  refuses an elevated client (`CurrentUserOnly` compares the pipe's owner with the token's owner, which is
  Administrators when elevated), so that TsuFiles would never hear `--quit`. Files in use are moved out and deleted at the
  next restart. Only programs `uninstall.json` lists are ended. A TsuFiles that can't be ended, or a file that can't be
  moved or renamed, fails the uninstall and keeps the key, `uninstall.json` and `uninstall.exe`, so it can be run again;
  `uninstall.json` itself is never scheduled or renamed. A program without a payload is the uninstaller only as `uninstall.exe`, as `TsuFiles.Setup.exe` (a development build) or with `/UNINSTALL`
  (`SetupStart`); any other name is a Setup.exe whose download didn't finish, and it says so instead (exit code 1).
- **Command line**: Inno Setup's switches (`SetupOptions`, documented at the top of the file), because 1.x releases
  updates itself with `/SILENT /NORESTART` and winget passes `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART`. Exit codes as
  Inno Setup's: 0 done, 1 could not start, 2 cancelled before installing (also a declined UAC prompt), 4 failed.
- **Testing**: `TsuFiles.Setup.Tests` runs installs, updates (also over a simulated 1.x installation) and uninstalls
  against `MemoryRegistry`, a fake `ISetupSystem` and scratch folders, and renders every page. `/SANDBOX=<folder>`
  runs the real Setup with a registry file and all folders inside `<folder>`; `build-installer.ps1 -CheckOnly` (CI)
  installs, updates and uninstalls that way.

- **Scoop and winget copies** (Phase CN2c-4): a copy under `<root>\apps\<name>\…` next to a Scoop `shims` folder, or
  under `…\WinGet\Packages\<id>_<source>` (a portable winget package), is detected from its folder
  (`PackageManagerInstall`, Core) and never overwritten. Update asks winget first (`winget list --upgrade-available`, by the
  absolute path of the App Installer alias, never a bare name the current folder could answer; nothing yet ⇒
  `UpdateFailure.Pending`, TsuFiles stays open), asks about unsaved edits, then starts a hidden, detached PowerShell that
  waits for TsuFiles to exit (still running after 120 s ⇒ marker, nothing updated), runs `scoop update` / `winget upgrade`
  silently and starts TsuFiles again. An unchanged version leaves `.update-failed` like Setup does (CN2c-3): `pending` when
  the manager exited 0 (or winget said 0x8A15002B), else the path of its log; a missing program after the update leaves
  the marker and starts nothing. A Scoop copy installed for all users needs administrator rights: Update only names the
  command (`UpdateFailure.Manual`). Values reach the
  script through environment variables only. A winget package of `Setup.exe` lives in the normal install folder: Setup
  updates it and winget reads the new version back from the uninstall entry. `tsufiles update [--json]` prints the right
  command and changes nothing.

## Linux installer and updates

On Linux, TsuFiles is distributed as a self-contained archive (`tsudev-files-<version>-<rid>.tar.gz` for `linux-x64` and
`linux-arm64`) containing the application, `tsufiles-cli`, bundled conversion engines, application icon, `.desktop` launcher,
and standalone shell scripts (`install.sh`, `uninstall.sh`).

- **Installation**: `install.sh` installs for the current user into `~/.local/share/filee/application` without root,
  creating a launcher symlink at `~/.local/bin/tsufiles` and desktop registration at
  `~/.local/share/applications/com.filee.app.desktop`. A `.filee-package` marker containing `com.filee.app` identifies
  the directory as an authentic managed installation. Running without `--upgrade` refuses to overwrite an existing
  installation.
- **In-app updates** (`UpdateService`): Checks GitHub releases for matching `<rid>.tar.gz` and `<rid>-SHA256SUMS.txt`
  assets. The tarball is verified against SHA-256 before extraction; a build that carries the update key
  (`TsuFilesUpdatePublicKey`) first checks the checksum file's signature (`<rid>-SHA256SUMS.txt.sig`, `UpdateSignature`). Archive extraction validates that all entries stay
  within the target directory, rejecting absolute paths, directory symlinks, and escaping links, and masks permissions to
  standard rwx bits (excluding setuid/setgid/sticky bits).
- **Transactional upgrade**: `UpdateAsync` stages the payload in a private directory (`~/.local/share/filee/.update-*`),
  spawns a detached `/bin/sh` helper, and requests application shutdown (`App.Quit`). Once the old process exits, the
  helper executes `install.sh --upgrade` (which safely moves the existing installation to a backup directory, validates the
  new files, and rolls back on failure or signal interruption), and restarts TsuFiles with `--background --whats-new`.
  Output and rollback diagnostics are appended to TsuFiles's daily log (`~/.config/TsuFiles/logs/`). Downloaded conversion engines
  (`~/.local/share/TsuFiles/engines`) and user settings (`~/.config/TsuFiles`) remain untouched.
- **Uninstallation**: `uninstall.sh` removes the application directory, desktop launcher, and `~/.local/bin/tsufiles` symlink
  after verifying the `.filee-package` marker. User settings and converted files are kept.

## Vị trí cài đặt và dữ liệu (bộ quy ước `INSTALL_LOCATIONS.md`)

Đối chiếu 04/12/2026 (phiếu `DP-0003.tsufiles`, bộ quy ước v13.23.1) giữa bản đang phát hành `v2.4.1-vn.1` (= `main`) và
`INSTALL_LOCATIONS.md` mục 2-3. Công cụ đóng gói: bộ cài riêng `src/TsuFiles.Setup` (không Velopack/MSIX); đường dẫn lấy qua
`Environment.GetFolderPath` (`SetupPaths.Real`, `UserDataStore.DefaultDirectory`, `EngineEnvironment`), không ghép cứng.

| Loại | Hiện tại (2.4.1) | Chuẩn | Kết luận |
| --- | --- | --- | --- |
| Phạm vi cài | CN2a: mặc định **theo người dùng** (`PreviousInstall.ScopeFor`); bản theo máy đang có giữ phạm vi khi cập nhật; `/ALLUSERS` cài theo máy (menu tầng trên Windows 11) | Theo người dùng, không UAC (`MUST`) | ĐẠT cho bản cài mới (CN2a); bản theo máy cũ chuyển khi người dùng cài lại |
| Chương trình | CN2a: cài mới `%LOCALAPPDATA%\Programs\TsuMIND\TsuFiles` (`/ALLUSERS`: `C:\Program Files\TsuMIND\TsuFiles`); bản cập nhật giữ thư mục cũ | `%LOCALAPPDATA%\Programs\TsuMIND\TsuFiles` (`SHOULD`) | ĐẠT (CN2a) |
| Dữ liệu người dùng | CN2b: `%APPDATA%\TsuMIND\TsuFiles` (settings, presets, profiles, history); bản 2.4.1 ở `%APPDATA%\TsuFiles` được CHÉP lần chạy đầu và giữ tới TM11 | `%APPDATA%\TsuMIND\TsuFiles` (`MUST`) | ĐẠT (CN2b) |
| Dữ liệu lớn gắn máy | CN2b: `%LOCALAPPDATA%\TsuMIND\TsuFiles\Data\engines` (engine tải về); bản 2.4.1 ở `%LOCALAPPDATA%\TsuFiles\engines` được CHUYỂN (đổi tên thư mục) | `%LOCALAPPDATA%\TsuMIND\TsuFiles\Data` (`MAY`, ghi lý do) | ĐẠT (CN2b); lý do để ở `%LOCALAPPDATA%`: vài GB, gắn máy, không roaming; chuyển thay vì chép vì tải lại được, chép đôi tốn vài GB |
| Nhật ký | CN2b: `%LOCALAPPDATA%\TsuMIND\TsuFiles\Logs` (giữ 7 ngày); nhật ký cũ không chép | `%LOCALAPPDATA%\TsuMIND\TsuFiles\Logs` | ĐẠT (CN2b) |
| Tệp làm việc | `%TEMP%\TsuFiles` | bộ đệm `%LOCALAPPDATA%\TsuMIND\TsuFiles\Cache` | Chấp nhận: tệp tạm của một lần chuyển đổi, không cần giữ (luật 4 chỉ cấm `%TEMP%` cho dữ liệu cần giữ) |
| Lối tắt | CN2a: cài mới `Start Menu\Programs\TsuMIND\TsuFiles.lnk`; bản cập nhật có lối tắt ở gốc giữ chỗ đó (dời có thể mất mục đã ghim); gỡ xoá cả hai, xoá thư mục `TsuMIND` khi rỗng | `Start Menu\Programs\TsuMIND\TsuFiles.lnk` (`SHOULD`) | ĐẠT (CN2a) |
| Gỡ cài đặt | giữ dữ liệu trừ khi người dùng chọn xoá (`Uninstaller`); chọn xoá thì xoá cả bản mới, bản 2.4.1 còn giữ và nhật ký, bỏ thư mục `TsuMIND` khi rỗng | mặc định KHÔNG xoá dữ liệu | ĐẠT |
| Bản di động | `/PORTABLE=1`, gói `.zip` | `MAY`, khai rõ trên trang tải | ĐẠT |
| Registry | `HKCU`/`HKLM` theo phạm vi cài (menu chuột phải, khởi động, gỡ cài đặt) | chỉ `HKCU\Software\TsuMIND\<Sp>` cho cấu hình nhỏ; cấm `HKLM` | LỆCH theo phạm vi máy - hết khi cài theo người dùng |

Ràng buộc đã biết: menu tầng trên Windows 11 (gói thưa `TsuFilesExplorerMenu`) chỉ cài ở phạm vi máy (`Program.cs`
`modernMenu`). Chủ dự án chốt 04/12/2026 (Phase CN2): mặc định theo người dùng (mất menu tầng trên, mục cũ vẫn ở "Show more
options") cho tới khi có chứng chỉ ký tin cậy; ai cần menu đó cài bằng `Setup /ALLUSERS`.

Chuyển dữ liệu (CN2b, `INSTALL_LOCATIONS.md` mục 6; mã: `Core/Settings/DataLocations.cs`, `LegacyDataMigration.cs`): chạy đầu
`Main` của ứng dụng và dòng lệnh. Dữ liệu người dùng chép vào thư mục tạm cạnh chỗ mới, kiểm cùng danh sách tệp + cỡ, ghi dấu
`.tsumind-chep-tu-2.4.1`, rồi đổi tên một lần (ứng dụng và dòng lệnh chạy cùng lúc thì chỉ một bản thắng). Chỉ chép khi chỗ
mới chưa có/trống; chép chưa xong thì `DataLocations.ResolveUserDataFolder` trả chỗ cũ để ứng dụng không ghi vào chỗ mới và
lần sau chép lại. Gói Explorer (`TITLE_FILE`) đọc `%APPDATA%\TsuMIND\TsuFiles\explorer-menu.txt`. Linux, macOS (tạm dừng,
ADR-0008) giữ chỗ của 2.4.1 - đổi khi mở lại, theo bảng `INSTALL_LOCATIONS.md` mục 2. `TSUFILES_DATA_DIR` không chuyển gì.

## Nền tảng theo giai đoạn

Theo bộ quy ước ADR-0009 (thứ tự nền tảng TUYỆT ĐỐI Website → Windows → Android, `v12.0.0`; phiếu UT1 02/12/2026) và
[ADR-0008](adr/0008-tam-dung-linux.md) của repo. Thay thứ tự GĐ cũ của `LANGUAGE_SELECTION.md` 5.3 (v11.0.0).

- **Loại sản phẩm**: phần mềm máy tính + công cụ dòng lệnh (`tsufiles-cli`) đi kèm.
- **Thứ tự**: **Website** (`files.tsumind.com`) → **Windows** (`.exe` + lệnh cài Scoop/winget). Không có kế hoạch Android.
  Linux, macOS: **tạm dừng**, thời điểm làm lại chờ chủ dự án ấn định (chưa có dòng `Lịch nền tảng (ADR-0009)`).
- **Đang ở**: Windows. Ngày đạt cổng Windows (ADR-0009 2.3): chưa đạt (chờ winget + Authenticode, `logs/STATE.md`).
- **Đã phát hành, giữ nguyên, không gỡ** (điểm 4): Windows x64 (bộ cài, portable, winget, Scoop; máy ARM chạy qua giả lập), Linux
  (`.tar.gz` + `install.sh`, kho APT/RPM ký GPG), macOS 13+ (`.dmg`, Homebrew cask; bản xem trước). Linux và macOS **tạm
  dừng**: bản cuối `v2.4.1-vn.1`, không nhận cập nhật mới (ghi rõ trên trang Tải về; `phien-ban.json` `platforms.*.paused`).
  Mã `src/TsuFiles.Platform.{Linux,MacOS}`, `installer/macos`, giữ để khỏi dựng lại khi bật lại; `portable.yml` đã xoá 04/12/2026, khôi phục theo [ADR-0008](adr/0008-tam-dung-linux.md) mục 2.1;
  `magick-native-macos.yml` đã xoá, khôi phục từ lịch sử git ([ADR-0010](adr/0010-chi-mot-target-windows-x64.md) mục 2.3).
- **CI**: dựng + test Windows x64 (target phát hành duy nhất, ADR-0010); bản ARM64 chỉ dựng khi chạy tay (`docs/vi/PHAT-TRIEN.md`); runner Linux chỉ chạy test (`metadata-linux`, `fuzz.yml`), không dựng gói. Không
  job dựng Linux/macOS cho tới khi chủ dự án ấn định ngày.
- **Khả năng chuyển nền tảng** (điểm 1): lõi `TsuFiles.Core`/`TsuFiles.Engines` không gọi API riêng của hệ điều hành
  (phần riêng ở `TsuFiles.Platform.{Windows,Linux,MacOS}`); định danh đã chốt cho mọi nền tảng: thư mục dữ liệu
  `TsuFiles`, macOS `com.tsumind.tsufiles`, Linux `com.tsumind.tsufiles.desktop` (TM7c, có bước chuyển + test nâng cấp).
- **Cổng sang GĐ kế** (điểm 2): GĐ hiện tại phát hành ổn định trên kênh chính (winget + Scoop cho Windows; APT/RPM cho
  Linux), 0 lỗi mức cao đang mở, đạt ngân sách khởi động mục 5.1 (ngoại lệ .NET ghi ở bảng mục 5.1) và cổng
  `APP_INTEGRITY.md`, `docs/THREAT_MODEL.md` đã rà cho nền tảng mới. GĐ3 macOS thêm điều kiện: có máy Mac + Apple
  Developer Program để công chứng (notarize) - `PRODUCT_POLICY.md` mục 2.1.
- Thứ tự không đảo so với bảng 5.3 (không cần AKB `decision`).

## Website sản phẩm

Theo `.standards/docs/PRODUCT_POLICY.md` mục 5.1 (v4.0.0). Mã ở `website/` (Astro tĩnh, Cloudflare Workers Static Assets,
Worker `tsufiles`; deploy và token: `website/README.md`).

- **Host**: `files.tsumind.com` (giữ `files.tsudev.com` trong `routes` tới TM11). Tên miền gom một chỗ:
  `website/src/lib/ten-mien.mjs` = `ForkDefaults.EcosystemDomain`.
- **Kiểu hero - "bảng thao tác"**: chữ lớn bên trái, bên phải là bảng tải về thao tác được ngay (ví dụ chuyển đổi
  `HEIC → JPG`..., nút "Tải cho Windows" kèm dung lượng bộ cài, liên kết hệ khác, lệnh Scoop chép một chạm, liên kết SHA-256). Nền là hoạ
  tiết chữ ký `quy-dao` (vòng quỹ đạo tĩnh nghiêng quanh vùng thao tác, màu `--accent`/`--glow`). Không ảnh thiết bị,
  không video: trang chủ là công cụ để tải, không phải trang giới thiệu.
- **Thứ tự khối**: hero bảng thao tác → ảnh ứng dụng lớn (Trang chủ, một hình) → "Ba bước, không cần mở ứng dụng"
  (kéo thả trong trình quản lý tệp) → Tính năng → "Định dạng nào cũng có đường" (bảng định dạng, liên kết `/formats/`)
  → Ảnh chụp (lưới) → Riêng tư và an toàn → "Có trên Windows" (thẻ nền tảng: Linux, macOS "Tạm dừng", không thu
  email) → Câu hỏi thường gặp (`<details>`, không JS) → Mã nguồn và ghi công → khối hệ sinh thái
  TsuMIND (chân trang, kèm `/privacy/`, `/terms/` riêng của TsuFiles).
- **Điểm nhấn riêng**: đếm "hơn 260 định dạng" + trang tra định dạng; trang dòng lệnh (`/cli/`); trang tin cậy
  (`/security/`, chính sách ký mã `/code-signing-policy/`, SHA-256 + chữ ký từng tệp tải).
- **Kỹ thuật**: tĩnh, 0 JS bên thứ ba (chỉ `theme.js`, 2,5 KB gzip); `_headers` có CSP không `unsafe-inline`, HSTS
  preload, `nosniff`, `frame-ancestors 'none'`, `Permissions-Policy` tối thiểu; `canonical`, Open Graph, `sitemap.xml`
  (`check-dist.mjs` đòi đủ mọi trang), JSON-LD `SoftwareApplication` ở trang chủ (`<script type="application/ld+json">`
  là dữ liệu, CSP không chặn); kiểm axe-core WCAG 2.2 AA + nút đổi giao diện + ngân sách tốc độ (`check:perf`: LCP <= 2,5
  giây, JS <= 170 KB gzip, CLS <= 0,1, giả lập 4G chậm + CPU chậm 4 lần) trong CI (`.github/workflows/website.yml`).
- **Lệch có lý do với mục 5.1** (Phase NN1-W):
  - Không `hreflang` (bộ quy ước ADR-0021, phiếu HD-0018): site chỉ tiếng Việt, `<html lang="vi">`; `/en`, `/en/*` chuyển 301 về
    trang chủ (`website/public/_redirects`); `check-dist.mjs` giữ cả ba điều.
  - Ảnh OG giữ `/og-image.png`: `BRAND_ASSETS.md` mục 12 (`MUST`) và mẫu `<head>` `ECOSYSTEM_IDENTITY.md` 2.2 dùng tên
    này; `PRODUCT_POLICY.md` 5.1 ghi `/og.png` - đã báo bộ quy ước, đổi theo khi hai văn bản thống nhất.
  - Header tài khoản `ECOSYSTEM_IDENTITY.md` 4.3 chỉ áp cho "site có đăng nhập": TsuFiles không có tài khoản (hạng C) nên
    không có khu vực tài khoản; thêm đúng mẫu disclosure 4.3 nếu sau này có lối vào tài khoản.

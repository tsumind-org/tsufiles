---
name: tsufiles
description: Convert files offline with the TsuFiles command-line tool (PDF, scanned PDF, Word, Excel and pictures to DOCX, XLSX or PDF). Use when the user asks to convert a file to another format, check whether TsuFiles can convert a format, or read TsuFiles's JSON result. Not for editing file contents.
---

# TsuFiles

TsuFiles converts files offline. The `tsufiles` command shares formats, presets and engines with the TsuFiles app.

The command is `tsufiles`. If the shell can't find it, TsuFiles may be installed but not on PATH. On Windows, run `cli\tsufiles.cmd` (or `tsufiles-cli.exe`) from the TsuFiles folder by its full path.

## 1. Check that TsuFiles is installed

```sh
tsufiles version
```

It prints something like `tsufiles 26.12.3101` and exits with 0. If the command doesn't exist and you can't find the install, tell the user to download TsuFiles from https://files.tsumind.com/download/ and stop.

## 2. Check the conversion first

Ask TsuFiles what a format can become before you convert:

```sh
tsufiles formats pdf --json
```

Look at two lists in the result:

- `targets`: formats TsuFiles can make right now.
- `withEngines`: formats TsuFiles can make once the user gets an extra engine in the app.

If the target is in neither list, TsuFiles can't do this conversion. Say so instead of trying.

TsuFiles reads PDF, DOCX, DOC, XLSX, XLS, JPG, PNG, TIFF, BMP, WEBP, HEIC and GIF. It writes only DOCX, XLSX and PDF.

## 3. Convert

Always pass `--json --quiet` and `-o <folder>`:

```sh
tsufiles convert <files or folders...> --to <format> -o <folder> --json --quiet
```

Why `--quiet`: without it `--json` also writes progress events to stderr, one object per line, which get in the way when a shell merges stderr into stdout. The JSON result on stdout stays the same.

Why `-o`: results land in one folder you chose instead of wherever the app's output settings put them (usually next to the originals), so you can find them.

Scanned PDFs and pictures have no text of their own: add `--ocr <languages>` (for example `--ocr vie` or `--ocr vie+eng`) to read it with Tesseract. Recognized text can contain mistakes, so tell the user to check the result against the original.

Other useful flags: `--preset <preset>` instead of `--to` (see `tsufiles presets --json`), `-r` for sub folders, `--sort <name|name-desc|modified|modified-desc|created|created-desc>` for the order files merge in, `--skip` to leave existing outputs alone, `--overwrite` to replace them. By default TsuFiles adds a number rather than overwriting.

## 4. Read the result

Exit code 0 doesn't mean every file was converted. It means no file failed or was cancelled. Always read the JSON on stdout.

| Exit code | Meaning | What to do |
|---|---|---|
| 0 | No file failed or was cancelled | Check `converted` and each file's `state`. A `skipped` file was not converted. |
| 1 | Some files failed or were cancelled | Read `error` (and `needsEngines`, if any) on each file whose `state` is `failed` or `cancelled`. |
| 2 | Wrong arguments or a missing input | Fix the command. No JSON; the reason is on stderr. |
| 3 | Nothing to convert | Check the input paths. No JSON; the reason is on stderr. |

In the JSON:

- `converted`, `skipped`, `failed`: counts for the whole run. `failed` also counts cancelled files.
- `files[].state`: `done`, `skipped`, `failed` or `cancelled` for each source.
- `files[].outputs`: the paths that were written. Use these exactly. Don't guess output names.

A file is converted only when its `state` is `done` and `outputs` isn't empty.

## 5. When a file fails

- If the failed file has `needsEngines`, TsuFiles is missing an engine for this conversion. Tell the user which engine it names and ask them to open TsuFiles, go to the "Công cụ chuyển đổi" (conversion tools) page, and install it. Then run the same command again.
- If the file's `state` is `cancelled`, the run was stopped before it finished. Tell the user it wasn't converted.
- Otherwise pass the file's `error` text on to the user. Don't retry blindly.

## Examples

### Convert one file

```sh
tsufiles convert report.docx --to pdf -o converted --json --quiet
```

Output, trimmed to the fields that matter here:

```json
{ "converted": 1, "failed": 0,
  "files": [ { "source": ".../report.docx", "state": "done",
               "outputs": [ ".../converted/report.pdf" ] } ] }
```

Exit code 0, `state` is `done`, and the new file is the path in `outputs`.

### A conversion that needs an engine

```sh
tsufiles convert scan.pdf --to docx --ocr vie -o converted --json --quiet
```

Output, trimmed:

```json
{ "converted": 0, "failed": 1,
  "files": [ { "state": "failed", "outputs": [],
               "errorKey": "error.no_route", "needsEngines": [ "tesseract" ] } ] }
```

Exit code 1. Tell the user something like: "TsuFiles needs the Tesseract engine for this. Open TsuFiles, open "Công cụ chuyển đổi", get it, then I'll try again."

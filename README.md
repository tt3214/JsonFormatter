# JSON Formatter

Format, minify, sort and check JSON, fully offline. Numbers and strings are copied exactly as written.
Part of Windows Utility Hub. One small `.exe`, no installer.

## Features
| Action | Notes |
|---|---|
| Format | Indent with 2 spaces, 4 spaces or a tab. |
| Minify | Removes all whitespace outside strings. |
| Validate | Checks strict JSON (RFC 8259) and shows counts, without changing anything. |
| Sort keys | Optional, recursive, ordinal order (by the decoded key). Arrays keep their order. |
| Escape non-ASCII | Optional. Off by default: accented letters, Chinese, emoji etc. stay as typed. On: written as `\uXXXX`. |
| Allow comments and trailing commas | Optional. Comments are not kept in the output. |
| Files | Open a `.json` file (up to 50 MB) or drag one onto the window. Save output (UTF-8, no byte order mark) and Copy output. |
| Counts | Size before and after, number of objects and arrays, and the deepest nesting. |

## How it works
- A small hand-written parser in `source/Core/JsonParser.cs`. No libraries. It does **not** use `JavaScriptSerializer` or any float conversion.
- Nothing is copied while parsing: each value points into the original text. Number text such as `-0`, `1.50`, `1E+2`, `1e400` and 30-digit integers therefore comes out exactly as it went in. String escapes (`\/`, `\u00E9`) also stay as written unless "Escape non-ASCII" is ticked.
- Key order is kept. Duplicate keys are kept too, and reported as warnings with their line and column.
- Errors name the line and column, show a short excerpt.
- The parser is iterative and refuses more than 1000 levels of nesting, so a hostile file cannot overflow the stack.
- Large inputs are processed on a background thread. Text boxes show only the first 1,000,000 characters of very large input or output; Format, Save and Copy still use all of it.

## Security
- No network access, no telemetry, nothing stored. The clipboard is only used when you press Paste or Copy output.

## Build and test
```powershell
cd source; dotnet build -c Release            # bin\Release\net48\JsonFormatter.exe
cd ..\tests; dotnet run -c Release            # unit tests (pure logic: no clipboard, files or windows)
```

## Screenshots
`WUH_SAMPLE=1` loads a made-up order and formats it. `WUH_SAMPLE=error` loads made-up JSON with a mistake and validates it.

## Download and verify
- Download `JsonFormatter.exe` and `SHA256.txt` from the [latest release](https://github.com/tt3214/JsonFormatter/releases/latest).
- Check the file before running it: `(Get-FileHash .\JsonFormatter.exe -Algorithm SHA256).Hash` must equal the value in `SHA256.txt`.
- Or build it yourself from this source with the .NET SDK: `dotnet build source -c Release`, and run the tests with `dotnet run -c Release --project tests`.
- The exe is not code-signed yet, so Windows SmartScreen may warn on first run.

## Repository layout
- `source/`: the app. `tests/`: dependency-free test runner. `docs/`: testing notes. `assets/`: icon and screenshots.
- `shared/`: the window, theme and button code that every NeatExe tool compiles into its exe (an identical copy is in each tool's repository).

## More free Windows tools
Part of **[NeatExe](https://neatexe.com)**, a collection of free, portable Windows tools. See the [full list of tools](https://github.com/tt3214/windows-utility-hub), each open source with checksummed releases.

Tool page with download and checksum: https://neatexe.com/tools/json-formatter

## Licence
[MIT](LICENSE).

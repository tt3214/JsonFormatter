# JSON Formatter: testing record

Only results that were actually observed are recorded here.

## Environment
| | |
|---|---|
| OS | Windows 11 Home 26H2 (build 26300) |
| Date | 2026-12-21 |
| Rights | Standard (not elevated) process |

## Automated tests
`cd tests; dotnet run -c Release`: 56 passed, 0 failed. Pure logic only. The clipboard, files and windows are not used.
- Valid RFC 8259 documents (all value kinds, whitespace, nesting, escapes, byte order mark, numbers) and over 100 invalid ones
  (structure, numbers such as `01` `1.` `.5` `+1` `NaN`, words, strings with raw control characters and bad escapes, odd whitespace, comments in strict mode).
- Lenient mode: comments and trailing commas accepted and dropped; real mistakes (`[,]`, `[1,,]`, unclosed comment) still rejected.
- Error line and column (LF, CRLF, lone CR), excerpt and caret for short, long and tab-containing lines.
- Escapes kept as written; non-ASCII kept by default; "escape non-ASCII" including emoji, keys and existing escapes; surrogate pairs vs lone surrogates (warnings).
- Numbers: `-0`, `1.0`, `1E+2`, `1e400`, `1e-400`, 30-digit and 400-digit integers kept as text; too-large numbers warned.
- Duplicate keys kept and reported (escaped spelling, nested levels, case, warning cap), and kept in order when sorting.
- Depth: 1000 levels accepted (arrays, objects, mixed); 1001 refused with a clear message; 1,000,000 and 5,000,000 levels refused quickly; format and minify at 1000.
- Format output for 2 / 4 / tab, empty containers, structural characters inside strings; minify; sort (recursive, ordinal, decoded keys, idempotent).
- Round trip: format then minify equals the original minified (12 fixed documents x indent styles, and 300 seeded random documents). Fuzz: 4000 damaged documents never throw and always report a valid position.
- Statistics, UTF-8 sizes, Validate/failed results, a 400,000-object (4 MB) performance check, sample data.

## Manual checks
- [x] The release exe was started with `WUH_SAMPLE=1` and `WUH_SAMPLE=error` (made-up data) and showed the formatted order and the parse error with its line and column, in light and dark mode, without clipped text (2026-12-21).
- [x] Release exe: 94720 bytes, Microsoft Defender found no threats.

## Not tested
- [ ] Open file, Save output, Copy output and Paste in the real window (the file dialogs and the clipboard were not used).
- [ ] Drag and drop of a file onto the window.
- [ ] That the cursor is placed at the error position in the input box (the code does this; it was not observed).
- [ ] The busy state and the background thread with a file near 50 MB, and the "too large" message for a file over 50 MB.
- [ ] The preview mode for input or output over 1,000,000 characters.
- [ ] Out-of-memory handling on a PC with little memory.
- [ ] Files that are not UTF-8 (UTF-16, legacy code pages) and files containing invalid UTF-8.
- [ ] The Sort keys, Escape non-ASCII, indent and lenient controls clicked in the real window (their logic is unit tested).
- [ ] Keyboard-only use and screen readers.
- [ ] Windows 10. High DPI (150 % and above).

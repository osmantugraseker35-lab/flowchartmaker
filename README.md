# flowchartmakerots

A flowchart editor for Windows, Linux and Android: draw a chart, run it step by step and test the output.

**[Download for Windows](https://github.com/osmantugraseker35-lab/flowchartmaker/releases/latest/download/flowchartmakerots.exe)** · [All downloads](https://github.com/osmantugraseker35-lab/flowchartmaker/releases/latest)

English · [Türkçe](README.tr.md)

![A flowchart running step by step](docs/screenshot-en.webp)

The current version is 3.4.5. A fresh install starts in English; use **Language → Türkçe** to switch to Turkish or **Dil → English** to switch back. The choice is remembered. Existing preferences and your own labels are preserved.

## Download

Get the file for your system from the [latest release](https://github.com/osmantugraseker35-lab/flowchartmaker/releases/latest). `SHA256SUMS.txt` there lists the checksums.

- [Windows x64](https://github.com/osmantugraseker35-lab/flowchartmaker/releases/latest/download/flowchartmakerots.exe): a single file with the .NET runtime included. Save your work, close the old app and open the downloaded file.
- [Linux x64](https://github.com/osmantugraseker35-lab/flowchartmaker/releases/latest/download/flowchartmakerots-linux-x64.tar.gz): `tar xzf flowchartmakerots-linux-x64.tar.gz`, then `./flowchartmakerots`. It uses the same chart engine and file formats (.akis, .json, .drawio, .fprg, .kdv). No EXE or SVG export and no printing.
- [Android 7+](https://github.com/osmantugraseker35-lab/flowchartmaker/releases/latest/download/flowchartmakerots.apk): open the file on your phone and allow installing from unknown sources if asked. Each build is signed with a temporary key, so uninstall the old app before installing; save your charts first. Long-press a shape for the menu, pinch to zoom.

The files and `update.json` in the repository root are copies of the latest release; the Windows "Check for updates" button reads them.

## Version 3.4.5

Charts can be exported as Python (`.kdv`) and small Python programs can be opened as charts.

## Python (.kdv)

A `.kdv` file is plain Python source (UTF-8, LF). It is the format of [Kodevi](https://github.com/Umvtt/kodevi), a Turkish Python editor. Kodevi is a separate program by another author; flowchartmakerots only reads and writes the same kind of file and does not register `.kdv` with Windows.

**File ▾ → Export as Python (.kdv)** writes the chart as code for Python 3. **Open** reads `.kdv` and `.py`. Nothing in a file is ever run while it is opened.

Translated both ways: input (alone or inside `int`, `float`, `str`), `print` with `sep` and `end`, f-strings without a format, assignment and `+=` `-=` `*=` `/=` `//=` `%=` `**=`, `if` / `elif` / `else`, `while`, `for x in range(...)`, comments and `pass`. Exported code may start with a few short helper functions so that input and output behave as in the app.

Not translated: functions, classes, lists, dictionaries, indexing, methods, `import`, `try`, `break`, `continue`, `return`, arrays and function shapes, and a flow that cannot be written as `if` / `while` blocks. The app says which line or shape stops it.

Also refused, because the two would give different results: printing `True` / `False`, text mixed with numbers, ordering texts with `<` / `>`, `round`, a variable that holds both text and numbers, and `//` on a variable that is a decimal anywhere in the program.

Differences that remain: the app keeps 15 digits and writes decimals with a comma (`2,5`, and `3` for `3.0`), where a hand-written `.py` prints `2.5` and `3.0`. Whole numbers are exact only up to 2^53. `len` counts an emoji as 2. Dividing by zero stops Python; the chart shows `∞`. If a text typed into an input of automatic type is added to a number, the app joins them, while Python stops with an error.

## Version 3.4.4

The top bar has a **Dark theme** / **Light theme** button. The first start follows the system setting and your choice is kept. Exported pictures and printing stay light.

## Version 3.4.2

- Changing the language now changes the chart too: the texts of the example chart (Enter a number), Start, End and the decision arrows (Yes, No) are written in the chosen language. Text you wrote yourself stays.
- Android version (APK).

## Version 3.4.1

- Fixed Turkish text left over when English was chosen: hints inside boxes, Yes / No / Cancel questions, the test report, error lines, the first example chart.
- Decision arrows are labelled Yes / No in English (Evet / Hayır also work).
- The name of the example chart (Odd or even?) no longer breaks the file name when saving.

## Version 3.4.0

- **Language ▾** button in the top bar: the interface in Turkish or English. The choice stays for the next start.
- Menus, buttons, editing windows, the runner, the problem list and error messages follow the chosen language. Text on shapes and variable names stay as they are.
- Linux x64 version (same chart engine and file formats).

## Version 3.3.0

- The **Manual input** and **Input** shapes have a **Value** box instead of an input type list. Put `a` as the variable name and `5` or `asd` as the value: a number is stored as a number, anything else as text, and you are not asked while running.
- Leave the value empty and you are asked while running. Anything you type is accepted: `42` becomes a number, `Ali` text.
- The **+ Add** section of the **Start** shape needs no type. Name and value are enough: `a` = `5` is a number, `name` = `asd` is text.
- A variable name must start with a letter. If you type one starting with a digit, such as `31312sad`, the window suggests a name like `a31312sad`.
- When exporting to Flowgorithm, a typed value is saved as an assignment.

## Version 3.2.1

- In the **Start** shape you can enter a variable's name, type and first value and press **+ Add**.
- In the **Process** window you can pick two numbers or variables and write the result to a new variable. For `width = 5` and `height = 3`, `area = width * height` gives 15.
- **View → Check for problems** shows an undefined variable and the shape that uses it.
- **Check for updates** asks before downloading a new version and verifies the SHA-256 of the downloaded file.

## Version 3.1.2

- `2^53 - 1` now gives `9007199254740991`. Very large finite numbers no longer turn into infinity while rounding.
- 646 extra samples with parenthesised logical values and `ToFixed` expressions were tested in four file formats. The 17 output differences found on the first try with `.fprg` were fixed.
- The two test groups ran 5,325 cases per format. In 21,300 comparisons the final output did not change and no error on re-running appeared.

## Version 3.1.1

- In the odd/even example and the **Ask for a whole number** step you can enter whole numbers between −9,007,199,254,740,991 and 9,007,199,254,740,991 without thousands separators. For `9007199254740991` the result is **Odd**. Input outside the range or with a fraction gives a warning that explains why.
- Fixed text joining, quotes, logical values, nested declarations and array sizes in Flowgorithm files.
- After drawing a new arrow, Delete removes only the arrow. Long arrow labels fit into PNG and SVG output. Resize and undo problems were fixed.
- The 4,679 samples of [bug report 5](https://github.com/osmantugraseker35-lab/flowchartmaker/issues/5) were tested again in four formats. For `.fprg`, 168 samples whose final output had changed and 67 that failed on re-running were fixed. No output difference or new run error appeared in 18,716 comparisons. This test runs every file again inside flowchartmakerots and compares the final output. [Running the tests](tools/README.md)

## Usage

1. Open the example and choose **Run** or **Step**. Enter a number and watch which branch the decision follows. On Windows F5 runs and F10 steps.
2. Add a shape from **Shapes** (it has Loop, Function and Window; a star marks favourites). Double-click it and open **What should it do?**. Connect shapes in order and label decision branches Yes and No.

- **File → Test scenarios** compares the actual output with the expected result.
- **View → Check for problems** lists errors that stop the run, and warnings for shapes that never reach End or are never reached.
- In screen output only the part after `=` that contains `{variable}` is calculated: `Result = {number} * 2` → `Result = 14`. A `\` before an operator keeps it as written: `Date = {d}\/{m}\/{y}` → `Date = 10/12/2026`, `Tel = {a}\-{n}` → `Tel = 212-5551234`.
- Drag an empty part of the canvas to pan. Hold **Ctrl** and drag to select several shapes. Save in the native `.akis` format before exporting.
- **File → Export as EXE** saves the open chart as a standalone Windows program.
- **File → Open / import chart** opens `.akis`, `.json`, `.drawio` (draw.io / diagrams.net) and `.fprg` (Flowgorithm) files. The **JSON**, **draw.io** and **Flowgorithm (.fprg)** export commands save in those formats.
- Integer and Boolean variables, arrays, user functions, `for` / `while` / `do` loops and built-ins such as `sqrt`, `len`, `Size`, `Sgn`, `Arcsin`, `Arccos`, `Arctan`, `ToFixed` (`ToFixed(3, 2)` → `3,00` in output), `ToInteger` / `ToReal`, `Char`, `ToString` from Flowgorithm files work. Recursive functions are not supported.
- When exporting to Flowgorithm, `floor`, `ceiling`, `round`, `sign`, `exp`, `tekmi` / `ciftmi`, which it does not have, are written so they give the same result with its functions; `x <<= n` becomes a multiplication. Flowgorithm has no bit operations, so charts with `>>=`, `&=`, `|=`, `^=` are not exported.

## Tests of earlier versions

No software can be guaranteed free of bugs, this project included. The reasons the chance of one is very low in normal use (lessons, homework, mid-sized algorithm charts):

- **Results were compared with the real Flowgorithm.** **2,948** charts were run both here and in Flowgorithm 4.5:
  - Of **2,600** randomly generated charts **2,456** gave identical results. All of the remaining **144** differences are cases where Flowgorithm stops with an error: **77** divisions by zero and **67** overflows in exponentiation. This app does not stop there: `1/0` is infinity (∞), `0/0` is "undefined".
  - Of **348** hand-written special cases **339** gave the same result. All **9** differences are known and chosen behaviour: Turkish alphabetical order, ∞ or "undefined" where Flowgorithm errors, forms Flowgorithm rejects such as `ToInteger(5+3)`, and expressions that cannot be exported to Flowgorithm.
- **Tried with real charts written by people.** **592** GitHub repositories were searched and **1,529** distinct Flowgorithm files found. The **500** hardest by loops, conditions, functions, arrays and nesting depth were chosen; **166** of them were run side by side with Flowgorithm 4.5 (every input given `5`).
  - **130** gave the same result as Flowgorithm. 19 of these are menu or game programs that never end in either, because the input is always `5`.
  - In **12** only Flowgorithm errored; the errors are in the file itself (undeclared variable, division by zero and the like).
  - **5** were rejected with a clear message because they use recursive functions, which this app does not support.
  - None of the remaining differences is a new bug: Turkish ordering, random numbers, unsupported `EOF()`, a file Flowgorithm itself cannot read. The one real bug found (files with a line break inside an expression) was fixed.
  - Of **5** draw.io files also found, 3 opened and ran. 2 stopped with a clear message because they have more than one start shape.
- **Save and reopen was tested.** **24,000** randomly generated charts were saved in each of the four formats (`.akis`, `.json`, `.drawio`, `.fprg`) and reopened. In **96,000** trials the result never changed.
- **Broken input does not crash it.** None of **300,000** randomly generated expressions crashed the program; invalid ones showed an error message. Saving writes a temporary file first, so an interrupted save does not damage the old file.
- Decimal arithmetic uses 15 significant digits. Version 3.1.1 also keeps the last digit of whole numbers in the safe range.

In total: **27,119** distinct charts (**171** of them real files from GitHub) and **300,000** expressions.

Known small differences (chosen on purpose, not bugs):

- Numbers are shown in the Turkish form, with a comma (`2,5`).
- Text is ordered with `<` / `>` by the Turkish alphabet; Flowgorithm uses the English order.
- `ToInteger(5+3)` does not error, it returns `8`.

The code of these tests is not in this repository; they were run on the development machine. Speed was not measured on very large charts with thousands of shapes; at worst expect them to be slow. Report bugs in [Issues](https://github.com/osmantugraseker35-lab/flowchartmaker/issues).

## Extra check of version b2410a1

Version `b2410a1` on the `main` branch was also checked in a clean working copy.

- The main project built with .NET 10: **0 errors**. The CA1416 warnings come from the Windows Forms and GDI+ APIs being Windows only.
- The `tools/validation-check.cs` check passed: **39/39 checks**.
- GitHub samples, an earlier GitHub sample archive and local real sample folders were scanned together. **826 files** were found; **818 unique** remained after removing empty and identical ones.
- Results of this batch run: **671 PASS**, **56 INFINITE_OR_LIMIT**, **54 LOAD_ERROR**, **37 STEP_ERROR**.
- Where a run asked for input, `5` was used for numbers, `true` for Boolean values and `test` for text.
- `INFINITE_OR_LIMIT` marks flows that did not finish in 100,000 steps or whose exit condition the given input did not meet. These were not automatically counted as app bugs; the source file and algorithm need a separate look.
- Unsupported Flowgorithm steps (`breakpoint`, file I/O steps and the like) are not silently ignored; they are reported as errors.
- Standalone user function calls (`Helper()`) are not processed twice on import; the function body is expanded once.
- XML depth is also checked after compressed draw.io drawings are unpacked; excessively deep content is rejected.
- A visual bug was recorded separately: in a far zoomed-out view, arrows cross the screen diagonally and look detached from shapes.
- A reflection-based attempt was made at fully automatic output comparison with the real Flowgorithm 4.5 executor. Its GUI execution layer did not give stable results from a batch driver, so this comparison is not counted as a completed test.

## Building from source

With the .NET 10 SDK on Windows:

```powershell
dotnet publish flowchartmakerots.csproj -c Release
```

Output: `bin/Release/net10.0-windows/win-x64/publish/flowchartmakerots.exe`.

On Linux:

```bash
dotnet publish linux/flowchartmakerots-linux.csproj -c Release -r linux-x64 -o dist
```

Android also needs the Android workload, JDK 21 and the Android SDK:

```bash
dotnet publish android/flowchartmakerots-android.csproj -c Release -f net10.0-android -o dist
```

Windows checks run with `dotnet run --project tools/checks.csproj -c Release`, Linux UI checks with `dotnet run --project tools/linux-ui-check/linux-ui-check.csproj -c Release`.

## License

Released under the [Chart Maker Osman Free Distribution License](LICENSE). You may share the app and your modified versions for free. Selling it, charging for downloads and bundling it in paid packages are prohibited. Older MIT releases keep their original terms.

The old `.akis` files in the `work` folder are backward compatibility samples.

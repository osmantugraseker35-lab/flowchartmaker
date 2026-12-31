# flowchartmakerots

[Türkçe](README.tr.md) · [Downloads](https://github.com/osmantugraseker35-lab/flowchartmaker/releases/latest)

Draw a flowchart, run it step by step and test the output on Windows, Linux or Android. Version 3.4.4 starts in English on a fresh install. Use **Language → Türkçe** to switch to Turkish or **Dil → English** to switch back. The application remembers your choice. Existing preferences and your own labels are preserved.

The **Dark theme** / **Light theme** button in the top bar switches the look. The first start follows the system setting and your choice is remembered. Exported pictures and printing stay light.

## Install

Download the package for your system from the [latest release](https://github.com/osmantugraseker35-lab/flowchartmaker/releases/latest). `SHA256SUMS.txt` there lists the checksums.

- [Windows x64](https://github.com/osmantugraseker35-lab/flowchartmaker/releases/latest/download/flowchartmakerots.exe): save your work, close the previous version and run `flowchartmakerots.exe`. The .NET runtime is included.
- [Linux x64](https://github.com/osmantugraseker35-lab/flowchartmaker/releases/latest/download/flowchartmakerots-linux-x64.tar.gz): extract with `tar xzf flowchartmakerots-linux-x64.tar.gz` and run `./flowchartmakerots`. Linux shares the chart engine and file formats with Windows. EXE and SVG export and printing are unavailable on Linux.
- [Android 7+](https://github.com/osmantugraseker35-lab/flowchartmaker/releases/latest/download/flowchartmakerots.apk): open the APK on your phone. Long-press a shape for the menu and pinch to zoom. Each build is signed with a temporary key, so remove the older app before installing; save your charts first.

The binaries and `update.json` in the repository root are still the 3.4.2 builds, so the Windows "Check for updates" button does not offer 3.4.4.

## First chart

1. Open the example and choose **Run** or **Step**. Enter a number and watch which branch the decision follows. On Windows use F5 to run or F10 to step.
2. Add a shape from **Shapes**. Double-click to set its action. Connect the source and destination in order. Label decision branches Yes and No. Turkish Evet and Hayır also work.
3. Use **View → Check for problems** to find unreachable shapes and paths that never reach End. Compare actual and expected output in **File → Test scenarios** where available.
4. Drag an empty part of the canvas to pan. Hold Ctrl while dragging to select multiple shapes. Save in the native `.akis` format before exporting.

A display step can evaluate `Result = {x} * 2`. If x is 7, the result is 14. Escape an operator with a backslash to print it literally.

## Files and limitations

**File → Open / import chart** accepts `.akis`, JSON, draw.io and Flowgorithm files. Export options vary by platform. The Windows editor can export a standalone executable. Flowgorithm imports support integer and Boolean variables, arrays, loops and nonrecursive functions. Unsupported recursion and some bitwise operations cannot be exported. String order follows the Turkish alphabet and decimal output uses a comma. Verify results after converting formats.

## Build with .NET 10

Run the command for your target. Android also requires the Android workload, JDK 21 and Android SDK.

```sh
dotnet publish flowchartmakerots.csproj -c Release
dotnet publish linux/flowchartmakerots-linux.csproj -c Release -r linux-x64 -o dist
dotnet publish android/flowchartmakerots-android.csproj -c Release -f net10.0-android -o dist
```

Windows checks run with `dotnet run --project tools/checks.csproj -c Release`. Linux UI checks use `dotnet run --project tools/linux-ui-check/linux-ui-check.csproj -c Release`. The [Turkish guide](README.tr.md) also contains historical test reports and release notes.

## License

The [Chart Maker Osman Free Distribution License](LICENSE) applies. Free redistribution of the application and modified versions is permitted. Selling it, charging for downloads and bundling it in paid packages are prohibited. Older MIT releases retain their original terms.

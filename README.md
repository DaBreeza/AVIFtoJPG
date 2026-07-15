# AVIFToJPG

Portable Windows app: scans the folder it sits in (plus every subfolder), finds
`.avif` / `.avifs` images, and writes JPEGs into a `Converted` subfolder next to
each source folder.

## Behaviour

- Root = the directory containing `AVIFToJPG.exe`. No folder picker; drop the exe
  where you want it to work.
- Recursive scan. Any folder named `Converted` is excluded, as are symlinks and
  junctions (loop protection).
- Output: `<source folder>\Converted\<name>.jpg`
- JPEG quality: **90**. Same-name files are **overwritten**.
- Alpha channel is flattened onto **white**.
- Animated AVIF: first frame only, with a warning in the log.
- 10/12-bit or non-sRGB sources: converted to 8-bit sRGB, with a warning.
- Original `.avif` files are **never** deleted or modified.
- `Convert to JPG` stays disabled until `Find AVIF` succeeds, and is disabled
  again after each conversion run (the cached file list goes stale).

## Decoding

Uses **Magick.NET-Q16-x64**, which bundles ImageMagick + libheif (dav1d) natively.
This means **no Microsoft Store codec is required** — the AV1 Video Extension /
HEIF Image Extension are irrelevant to this app.

On startup the app verifies that the AVIF delegate is present and prints a
specific diagnostic if it is not.

## Build

Requires .NET 8 SDK. Windows x64 only (the native codec is arch-specific).

```
dotnet publish src/AVIFToJPG/AVIFToJPG.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

CI: `.github/workflows/build.yml` builds on every push to `main` and attaches
`AVIFToJPG.exe` to a GitHub Release when a `v*` tag is pushed.

> Do **not** enable `PublishTrimmed` or `PublishAot` — Magick.NET is not
> trim-safe and the native delegates will be stripped.

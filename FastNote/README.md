# FastNote (WPF MVP)

High-performance Windows note app prototype focused on low-latency inking and Notability-style workflows.

## Run

```powershell
cd C:\Users\Wjy\Desktop\fastnote\FastNote
$env:DOTNET_CLI_HOME='C:\Users\Wjy\Desktop\fastnote\.dotnet'
dotnet build
# or
# dotnet run
```

## Implemented in this build

- Pen/highlighter/stroke eraser/pixel eraser/lasso/pan
- Pressure + tilt-responsive pen width
- Auto shape normalization (line / rectangle / ellipse)
- Rich text boxes mixed with ink
- Sticky notes, image insertion, basic layer ordering and rotation
- Paper templates: grid / ruled / plain / Cornell
- Vertical continuous multi-page canvas
- Audio recording and playback (speed + skip)
- Stroke-to-audio timestamp sync (tap stroke in lasso/pan mode)
- PDF import with mode selection: add to current note pages OR create a new note
- 3-level notebook hierarchy (Divider -> Subject -> Note) + quick create note
- Global search for typed text + OCR/PDF search extension hooks
- Save current note as .fnb snapshot (ink/text/images metadata)
- Export note pages to PDF
- Local snapshot sync adapter + cloud provider extension stubs

## Notes

- OCR and PDF text indexing are scaffolded with placeholder providers.
- Cloud adapters for OneDrive/Google Drive/Dropbox/WebDAV are defined as extension points in this MVP.


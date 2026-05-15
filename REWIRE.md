# Rewiring editors to use NesAudioLib

Both `nes-music-ed` and `nes-soundfx-ed` contain code that now lives in `NesAudioLib`.
This file tells a future session exactly what to delete, what to update, and what to keep.

Library path: `C:\clau\nes-audio-lib\NesAudioLib.csproj`
GitHub: https://github.com/BigMekBen2/nes-audio-lib

---

## Both projects

### 1. Add ProjectReference

In each `.Core.csproj`, add:

```xml
<ItemGroup>
  <ProjectReference Include="..\..\nes-audio-lib\NesAudioLib.csproj" />
</ItemGroup>
```

- `nes-music-ed`: `NESMusicEditor.Core\NESMusicEditor.Core.csproj`
- `nes-soundfx-ed`: `SoundFxEditor.Core\SoundFxEditor.Core.csproj`

### 2. Delete duplicated files

Files that are now provided by NesAudioLib and must be deleted from each project:

| File (relative to project root) | Replaces |
|---|---|
| `*/Synthesis/SquareOscillator.cs` | `NesAudioLib.Synthesis.SquareOscillator` |
| `*/Synthesis/TriangleOscillator.cs` | `NesAudioLib.Synthesis.TriangleOscillator` |
| `*/Synthesis/NoiseGenerator.cs` | `NesAudioLib.Synthesis.NoiseGenerator` |
| `*/Synthesis/NoteToFrequency.cs` | `NesAudioLib.Synthesis.NoteToFrequency` |
| `*/Export/WavExporter.cs` | `NesAudioLib.Export.WavExporter` |
| `*/Export/NsfExporter.cs` | see per-project notes below |

### 3. Add using directives

Wherever the deleted types are referenced, add:

```csharp
using NesAudioLib.Synthesis;
using NesAudioLib.Export;
```

---

## nes-music-ed specifics

### Additional files to delete

| File | Replaces |
|---|---|
| `NESMusicEditor.Core\Synthesis\Envelope.cs` | `NesAudioLib.Synthesis.Envelope` |
| `NESMusicEditor.Core\Models\Instrument.cs` | `NesAudioLib.Models.Instrument` |
| `Editing\UndoRedoManager.cs` | `NesAudioLib.Editing.UndoRedoManager` |

For `Instrument`, update its using in any file that references `NESMusicEditor.Models`:
```csharp
// before
using NESMusicEditor.Models;
// after
using NesAudioLib.Models;
```

Files that reference `Instrument` or `Envelope`:
- `NESMusicEditor.Core\Synthesis\SynthesisEngine.cs` — uses both; add both usings
- `NESMusicEditor.Core\Export\NsfExporter.cs` — uses `Song` which references `Instrument` indirectly

### NsfExporter — replace with thin wrapper

Delete `NESMusicEditor.Core\Export\NsfExporter.cs` and replace with a wrapper that calls the shared exporter.
The frame-building logic (`BuildFrameSequence`) stays in music-ed; only the export plumbing moves to the library.

New `NESMusicEditor.Core\Export\NsfExporter.cs`:

```csharp
using NesAudioLib.Export;
using NESMusicEditor.Models;

namespace NESMusicEditor.Export;

public class NsfExporter
{
    public void Export(Song song, string outputPath)
    {
        var frames = BuildFrameSequence(song);
        NesAudioLib.Export.NsfExporter.Export(song.Title ?? "Untitled", frames, outputPath);
    }

    // Keep BuildFrameSequence here exactly as-is (it depends on Song/Pattern/NoteDuration)
    private static List<byte[]> BuildFrameSequence(Song song) { ... }

    private static int DurationToSlots(NoteDuration d) => ...;
}
```

### SynthesisEngine — update type references only

`SynthesisEngine.cs` instantiates `SquareOscillator`, `TriangleOscillator`, `NoiseGenerator`,
`Envelope`, and calls `NoteToFrequency.Get`. After deleting the local copies, just add the using:

```csharp
using NesAudioLib.Synthesis;
using NesAudioLib.Models;
```

No logic changes needed.

### UndoRedoManager callers

Search for `NESMusicEditor.Editing` in the WPF project and replace with `NesAudioLib.Editing`.
Likely only `MainWindow.xaml.cs` or a viewmodel.

---

## nes-soundfx-ed specifics

### NsfExporter — replace with thin wrapper

Delete `SoundFxEditor.Core\Export\NsfExporter.cs` and replace with a wrapper.
The frame-building logic stays in soundfx-ed.

New `SoundFxEditor.Core\Export\NsfExporter.cs`:

```csharp
using NesAudioLib.Export;
using SoundFxEditor.Core.Models;

namespace SoundFxEditor.Core.Export;

public static class NsfExporter
{
    public static void Export(SoundEffect sound, string outputPath)
    {
        var frames = BuildFrameSequence(sound);
        NesAudioLib.Export.NsfExporter.Export(sound.Name ?? "Untitled", frames, outputPath);
    }

    public static void Export(SoundEffect sound, Stream output)
    {
        var frames = BuildFrameSequence(sound);
        NesAudioLib.Export.NsfExporter.Export(sound.Name ?? "Untitled", frames, output);
    }

    // Keep BuildFrameSequence here exactly as-is (it depends on SoundEffect/SynthChannel)
    private static List<byte[]> BuildFrameSequence(SoundEffect sound) { ... }
}
```

### SoundSynthesizer — update type references only

`SoundSynthesizer.cs` instantiates `SquareOscillator`, `TriangleOscillator`, `NoiseGenerator`.
After deleting local copies, add:

```csharp
using NesAudioLib.Synthesis;
```

No logic changes needed.

---

## Verification checklist

- [ ] `dotnet build` succeeds in both projects with zero errors
- [ ] WAV export produces identical output before and after (bit-for-bit)
- [ ] NSF export file size unchanged
- [ ] Undo/redo still works in music-ed UI
- [ ] Noise short mode toggle still works in soundfx-ed UI

# Divinity: Original Sin - Enhanced Edition: 6 Man Party Save Patcher

DosEE6MP is a save-game patcher for **Divinity: Original Sin - Enhanced Edition**. It adds support for a six-person party to a compatible DOS1 EE save.

The patcher is intended for the DOS1 EE save format (`.lsv`) and is not for the original Divinity: Original Sin or Divinity: Original Sin 2.

## What the patcher does

The `apply6mp` tool:

1. Unpacks the save-game package.
2. Converts the `globals.lsf` and `meta.lsf` resources to editable LSX files.
3. Adds the 6-Man Party mod entry to the save's metadata.
4. Updates the embedded Osiris story data:
   - adds `DB_CompMax(6)` when the party cap is not already at least six;
   - adds the `ZZZ_LastGoal` goal slot used by the mod.
5. Re-packs the save as a DOS1 EE package.
6. Unpacks the result and verifies that the story blob and mod metadata survived the round trip.

The patcher checks for existing changes before adding them, so it can safely be run again on an already-patched save.

## Usage

Download the `apply6mp.zip` release asset and extract it. Run the prebuilt executable from the extracted `apply6mp` directory:

```text
apply6mp.exe <save.lsv> [output.lsv]
```

For example:

```text
apply6mp.exe QuickSave_1.lsv QuickSave_1_6mp.lsv
```

If no output path is supplied, the patcher writes a new file beside the input using the name `<input>_6mp.lsv`.

### Before patching

- Back up the original save.
- Use a save made by the compatible DOS1 EE game version.
- Keep the 6-Man Party mod package enabled when you want the mod's runtime goal script available.

By default, the patcher creates a new output file and leaves the input file unchanged. Avoid specifying the input path as the output path.

### Full-party save note

If the source save was made with a full party, the game's internal "party full" event may remain set. Dismissing or re-recruiting a companion once causes the game to re-evaluate the party limit.

## Repository contents

- `apply6mp/Program.cs` - patcher source.
- `apply6mp/*.dll` - runtime libraries required by the executable.
- `unpacked_*` - unpacked save/resource samples used during development.
- `QuickSave_*` - save-game samples.
- `_tools/D-OS-Save-Editor` - a separate save-editor tool included for reference.

## Attribution

**Primary credit:** [6-Man Party on Nexus Mods](https://www.nexusmods.com/divinityoriginalsin/mods/105).

This patcher uses the following third-party libraries, which are bundled in `apply6mp`:

- [LSLib](https://github.com/Norbyte/lslib) by Norbyte - LSF/LSX resource handling, save-package access, and Osiris story parsing/writing.
- [LSLibNative](https://github.com/Norbyte/lslib) - native component used by LSLib.
- [LZ4](https://github.com/lz4/lz4) - LZ4 compression support used by save-package handling.
- [Newtonsoft.Json](https://www.newtonsoft.com/json) - JSON support used by the bundled runtime stack.
- [OpenTK](https://opentk.net/) - .NET graphics/math support used by the bundled runtime stack.
- [QUT.ShiftReduceParser](https://github.com/qphex/QUT.ShiftReduceParser) - parser generator runtime used by LSLib.
- [zlib.net](https://www.componentace.com/zlib.net) - zlib compression support used by the bundled runtime stack.

The corresponding library licenses and copyright notices remain with their respective projects and bundled binaries. This project does not claim ownership of those libraries.

## Disclaimer

Save-game patching can corrupt or invalidate a save if it is used with an incompatible game version or modified data. Always keep a backup of the original save and verify the generated output before replacing your normal save.

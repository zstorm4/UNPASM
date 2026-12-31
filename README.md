# unpasm

unpasm turns Metal Arms' mst file (the Xbox's `mettlearms_xb.mst`, or the GameCube's `mettlearms_gc.mst`) back into the files that
**pasm**, the studio's asset compiler, builds an mst from. Point pasm at unpasm's output and it
can compile the game's assets again, lightmaps included.

From the retail Xbox mst, the 2003 pasm compiles unpasm's output back to retail's own bytes, file by file, apart from
the bytes pasm writes from memory it never cleared and the game's textures, which are compressed a second time: see
"How close it comes to retail". Rebuilt Xbox msts have been played in the game: they load and work as retail's does.

It reads Metal Arms' Xbox msts: the retail game's, the E3 2003 build's (see "The E3 2003 mst" below), and the
E3 review and demo discs' (see "Other Xbox msts"); and the GameCube's, from the four release discs (see "GameCube
msts"). It says at the start which one it was given. Any other build is tried, with a warning that it is untested.

Download it from the repository's **Releases** page (https://github.com/zstorm4/UNPASM/releases):

```
unpasm-<date>.zip          unpasm.exe, lmtools.exe, run_unpasm.bat, Recovered Data\ and this README in one folder: unzip and run
unpasm.exe                 the tool on its own (it needs the Recovered Data\ folder from the zip beside it)
lmtools.exe                the project's own workbench (see "Two programs" below); you do not need it
```

`Recovered Data\` holds the script include library and a README; its world files and tables are downloaded on the
first run (below). This repository holds the source of both programs (`src\`, with `build.ps1`); building writes
them to `dist\`, which is not kept in the repository.

Nothing needs installing. unpasm is a .NET Framework 4 program; every Windows 10 / 11 PC runs it.
It needs the internet once, on its first run, to download the recovered lightmap data (below).

## Using it

### The menu: `run_unpasm.bat`

Double-click `run_unpasm.bat` (beside `unpasm.exe`) and pick one:

```
1. UNPASM an MST:      Process an MST into PASM compatible files
2. UNPASM AND REBUILD: Process an MST into PASM compatible files, then recompile them back into an MST
3. Rebuild Only:       Run PASM and compile files into an MST without an UNPASM extraction
                       (requires a prior UNPASM run or local folder contents)
```

Option 1 takes about 7 minutes (the five steps below); a rebuild about 3.5 hours more (`unpasm build`), after which
`unpasm verify` checks the new MST against the Xbox MST you started from.

It then asks where each file is. Each answer can be a folder (it looks there for the game's own file name) or a file's full path,
and a blank answer uses the folder `run_unpasm.bat` is in, so with your files there you can press Enter through it:

| It asks | A blank answer uses | Options |
|---|---|---|
| Directory to Xbox MST | `mettlearms_xb.mst` there | 1, 2; and 3, to check the new MST against (`none`: no check) |
| Directory to GameCube MST (optional) | `mettlearms_gc.mst` there, or none if it is not there (`none`: skip it). A European, German or French disc's MST adds we16multi16, the level only those discs have, rebuilt for the Xbox (see "we16multi16") | 1, 2 |
| Directory for UNPASM output | `unpasm_output` there | 1, 2 |
| Directory of the files to compile | `unpasm_output` there; `local` compiles what is already in PASM's local folder | 3 |
| Directory to PASM | `pasm.exe` there, or `pasm\pasm.exe` | 2, 3 |

- The build uses the patched copy of your pasm, `pasm_intel.exe`, beside it (made by `unpasm intelpasm` the first time, if it is not
  there): it compiles as an Intel CPU does, so the new MST is the same on an Intel or AMD PC ("A pasm that compiles the same on any
  CPU"). Your `pasm.exe` is not changed.
- Before a build it checks PASM's settings and folders (`unpasm build --check`) and stops with the reason if something is not ready.
  Set PASM up once first ("pasm's settings"), and close it. A build shows PASM's window while it works: leave it alone.
- The new MST is left in PASM's Xbox master folder, and the check's report is `<output folder>_verify.txt`. Move the MST out
  before the next build. A rebuild with we16multi16 lists that level's entries as only in the rebuilt MST: retail's Xbox MST has
  no such level.
- Without the menu: `run_unpasm.bat -Mode unpasm|rebuild|repasm -Mst <xbox .mst> -GcMst <gc .mst>|none -Out <folder>|local
  -Pasm <pasm.exe> -Yes` (`-Yes` asks nothing and takes every blank answer; `-AsGiven` compiles with `-Pasm` itself instead of its
  patched copy).

### unpasm.exe on its own

1. Drag your `.mst` file onto `unpasm.exe`. (Or double-click `unpasm.exe` and type or drag the path
   in when it asks.)
2. It asks for the output folder. Press Enter to take the default, a folder named
   `<mst name>_local` beside the mst, or type another.
3. It runs five steps and says what each wrote:

   | Step | Writes | Time (12 cores) |
   |---|---|---|
   | 1 Textures | `TGA\...\*.tga` and `.aid` (and empty `LightMaps\` and `VIS\` folders for pasm's bakes) | 45 s |
   | 2 Object meshes | `APE\*.ape` and `.aid` | 15 s with the saved mesh orders (one process a core); minutes without |
   | 3 Worlds | `<world>.wld` and `.aid` at the top, reports in `Worlds\<world>\`; `_second_compile.txt` (see "What pasm needs") | about 3 min |
   | 4 Other assets | `CAM CSV FPR RDX WVB SFB GT FNT SMA` (a GameCube mst: `RDG` too) | 10 s |
   | 5 Animations | `MTX\*.mtx` and `.aid` | about 2.5 min with the saved search results |

4. The window stays open until you press Enter. The full report of every step is in
   `_unpasm_log.txt` in the output folder.
5. Compile the output in pasm: "What pasm needs" below has pasm's settings, the command that does every compile for you
   (`unpasm build`), and the same steps by hand.
6. Check the new mst against the one you started from: `unpasm verify <retail .mst> <rebuilt .mst>` ("Checking your own rebuild").

The output folder is laid out as pasm's local folder. unpasm replaces files of the same name and
deletes nothing else.

From a command prompt:

```
unpasm [<mst .mst>] [<output folder>] [options]

  --art <folder>     the designers' art folder, if you have it (see below)
  --anims <kind>     auto (default), search, keys, exact or functional (see "Animations and your CPU")
  --steps <list>     only some steps: textures,meshes,worlds,assets,anims
  --layout <name>    pasm (default) or blender (see "Laid out for Vissova's Ape Library")
  --retail-lightmaps also decode retail's own baked lightmaps, into <output folder>_retail_lightmaps
  --data <folder>    another "Recovered Data" folder than the one beside unpasm.exe (nothing is downloaded)
  --offline          do not check GitHub for newer recovered data: use the copy already downloaded
  --update-data      download the recovered data again even when the copy here is the newest
  --yes              ask nothing: the default output folder; a folder that is not empty is accepted
  --cpucheck         only say whether this CPU does the arithmetic retail's build PC did
  --own-cpu          animations and cameras for the stock pasm on this PC's CPU (default: for Intel's arithmetic)
  --gc <.mst>        a GameCube mst too: worlds only it has are added (see "we16multi16")
```

If you name the output folder on the command line, unpasm asks nothing and does not wait at the end.

## The Recovered Data folder

A compiled mst no longer holds everything pasm read. Most of what is missing matters only to
pasm's lightmapper: lights that existed only for the bake, the sky and ambient settings, which
surfaces did not cast shadows, the art's colours under vertex lighting, the order of triangles.
`Recovered Data` holds that for the retail Xbox mst, one file per world, plus a few small tables,
the saved orders of some meshes' triangles (`Meshes\`), the animations' saved search results (`Animations\`, see
"30 fps animation output") and the script include library. The data repository's `FORMAT.txt` describes every part and the
file format, with an example of every kind of line.

The world files (`Worlds\`), the tables (`Tables\`), the mesh orders and the animation results live in their own repository, shared with other
projects: [Metal-Arms-Light-Map-Recovery-Data-Files](https://github.com/zstorm4/Metal-Arms-Light-Map-Recovery-Data-Files).
On every run unpasm asks GitHub for that repository's newest commit; when it is newer than the copy
it has, it downloads it into `Recovered Data` (the commit it holds is in `Recovered Data\download.txt`).
Offline, it uses the copy it already has. `--offline` skips the check; `--data <folder>` uses a folder
of your own instead. The files there are the clean published copy: the project's own copy also holds
the work notes (why each line is there); unpasm reads no note, so both give the same output.

A world's file is used only when it matches that world's bytes in your mst (a hash). For a world
without a matching file, unpasm writes what the mst alone gives and tells you; pasm will compile
it, but its baked lighting will be far from retail's.

## The E3 2003 mst

The E3 build's mst comes from the pasm build before retail's. unpasm writes its files for retail's
pasm, the one that still exists: the particle files (`.fpr`, an older version that pasm refuses) are
converted by the rule of the studio's own particle editor, and the AI graphs' older layout is read.
Its recovered data is in `Worlds\E3\`. What to know about it:

- `wfhu_droid` is almost retail's level: it has retail's lightmap lights and bakes like the E3 original.
- `we_e3_01` is not in the retail mst, and its lightmap-only lamps are **not** recovered, only its ambient
  floor: lamp-lit places come out darker than in the original.
- Four fonts (`tfh1ar18`, `tfh1ar24`, `tfh1msgxb0`, `tfh1test26`) have no page texture in that mst. They are
  written without it. Some twenty textures that its assets name are not in it either, and pasm's log says so.
- What pasm compiles is in retail's format. Whether the E3 game itself can load it is untested.

## Other Xbox msts

What differs between msts is chosen by the versions in the mst's own header, never guessed from the data
(`src\core\Mst.cs`):

| Header field | Value | What changes |
|---|---|---|
| file version | before 1.8 | directory entries are 32 bytes, without flags |
| `.ape` compiler (also `.wld`) | 0x42 | older material and cluster records; animations are tried at pasm's older key threshold too |
| `.gt` compiler | before 0x0C | 160-byte graph vertices |
| `.fpr` compiler | before 4 | particle files of version 7, converted to 8 |

- **E3 review** (file version 1.7, `.ape` 0x42, spring 2003): `we01multi01`, `we02multi02`, `we_e3_01`, `we_e3_02`, `we_e3_03`
  and `wfhu_droid`. Everything extracts and compiles.
- **Demo** (retail's versions, August 2003): `we_e3_01` and `wfhu_droid`. Its `wfhu_droid` is retail's own, byte for byte,
  so retail's recovered lights apply and it bakes the same.
- **No recovered lightmap data** exists for the rest of these levels, so they bake dark, and `we_e3_02` and `wfhu_droid` of
  the review mst get no lightmaps at all.

## GameCube msts

The American, English, French and German discs' `mettlearms_gc.mst` (signature in the GameCube's byte order, file version
1.8, `.ape` compiler 0x39, `.tga` 7). unpasm reads each file into the Xbox's layout (`src\core\GcMaster.cs`, `GcTex.cs`, `GcMesh.cs`)
and decompiles it as it does the Xbox's, so the output is the same kind: an ordinary local folder for pasm. The GameCube's
compiler versions are a numbering of their own and are never compared with the Xbox's.

What the GameCube's pasm threw away is not in its mst, and unpasm does not make it up:

- **Textures**: most were halved each way, and nearly all are S3TC compressed. They are written at the size they have in the
  mst. `gc_tex_format` / `gc_tex_scale=0` in a texture's `.aid` make pasm build it for the GameCube at that size and format
  again. A bump map is stored as the steps between neighbouring heights and is put back together from them.
- **Meshes and worlds**: positions are rounded (a world's to 1/32 of a unit, an object's by its size), texture coordinates to 1/256
  and wrapped at 128, normals to about a degree. Triangles that fell flat in the rounding are missing, and the ones left with their
  corners on one line are left out (they crash pasm's world conversion). Where the rounding moved a world's corner off the face of
  its room, unpasm puts it back on it (at most 0.03 of a unit), or pasm would cut the triangle there. In a mesh or world with
  vertex lighting, vertices at one place and normal share one colour.
- **Sounds**: each bank's sounds are decoded from the GameCube's ADPCM and written as an ordinary `.wvb`. A few sounds are
  shorter than the Xbox's, or other recordings: that is how the GameCube has them. Two of the American mst's banks name a
  sound (`CA_12i_130`) whose sample is not in it; it is written as silence, and the log says so. `RDG\` holds the GameCube's
  own files as they are (the MusyX banks, the memory card's pictures, the levels' load orders); pasm skips them when it
  compiles for the Xbox, and the load orders are also written as the Xbox's `.rdx`. Streamed music and speech are separate
  files on the disc, not in an mst.
- **Lightmaps**: no recovered lightmap data exists for these worlds' bytes, so they bake dark (see "The Recovered Data folder"),
  except `we16multi16` (below). The size of a lumel is worked out from the rounded coordinates.

The studio's GameCube pasm compiles the American mst's output whole (every file and all 59 worlds), and the three levels only the
European disc has. The result is not byte for byte the disc's: textures are compressed a second time, and the worlds are dark.

The European msts' level tables have a `$` in their names (`we01mult01$.csv` for `we01multi01.csv`); they are written under those names.

### we16multi16: the multiplayer level only the European discs have

`we16multi16` is on the English, French and German GameCube discs and on no Xbox disc. Its recovered data rebuilds what the disc's
compile no longer holds whole: the studio's 4,965 source triangles (the disc has them cut at the rooms' walls) in their order, their
corners' exact places and normals, and the six lights the bake used. Each number is a difference from unpasm's own decompile of the
world, so the data file rebuilds nothing without the disc's mst. One triangle, a sliver, is known only from a count the compiled
world keeps; where it stands is a choice.

- **For the GameCube** (`unpasm mettlearms_gc.mst <output>` with one of those discs): the studio's GameCube pasm bakes all seven of
  its lightmap textures to the disc's bytes. Its room meshes differ only in last bits where triangles are cut at the rooms' walls:
  the pasmGC.exe that exists rounds those cuts one way, the build that made the disc another.
- **For the Xbox**, add the GameCube mst to an Xbox run:

```
unpasm <xbox .mst> <output folder> --gc <mettlearms_gc.mst of the English, French or German disc>
```

  After the usual steps unpasm extracts the GameCube mst into `<output folder>_gc_temp` and copies from it only `we16multi16`
  (`.wld`, `.aid` and its reports) and the files it needs that the Xbox mst has none of (`gomp_rok01`, `gomp_16sky`, four terrain
  textures, its level table and AI graph), then deletes the temporary folder. It never replaces a file of the Xbox output.
  `_gamecube_worlds.txt` lists what was added. The Xbox `.aid` asks for a finer lightmap than the disc has (about 1.2 units a texel
  instead of 4.8): the same lights, baked sharper. The pickups it places use unpasm's stand-ins, as the Xbox worlds do.
  Without `--gc`, or with a disc that has no `we16multi16` (the American one), the output is exactly as before.

## What pasm needs

unpasm only writes files. To compile them you need pasm itself, the 2003 `pasm.exe` (it is not part of this folder). pasm also needs
the Visual Studio .NET 2002 runtime, `MFC70.DLL` and `MSVCR70.dll`, beside it or on the PATH (the Xbox SDK puts them in its `bin`
folder), and `binkw32.dll` and `XBADPCM.ACM` beside it, as it was installed with them.

### pasm's settings

Set these once. "Settings" is Edit, Configuration Settings; pasm opens it by itself when it has no `pasm.ini`.

| In pasm | Set to |
|---|---|
| Settings: Xbox master file dir | an empty folder: the new `mettlearms_xb.mst` goes there |
| Settings: GC master file dir, Log file dir, File extraction dir, Config file dir | any folders of your own, outside unpasm's output |
| Settings: Master file | `mettlearms` |
| Settings: Local dir, Library dir, Library lock dir | one folder, all three: unpasm's output folder (or, for `unpasm build`, a folder it copies the output into) |
| Settings: Do not compile these file extensions | must have `*.txt` (it does by default); add `*.vis;*.bat;*.rmp;` |
| Edit menu: Disable Library Support | ticked: pasm compiles from the local folder only |
| Platform menu | Xbox |
| View menu: Hold Compile Stats | not ticked (only `unpasm build` needs this) |
| Main window: Ignore VIS, Reuse perfect match VIS only, Disable Stripping, Cut textures by 1/2 | not ticked (pasm unticks them each time it starts) |

- The lighting quality and lightmap size in the main window do not matter: each world's `.aid` sets its own. Leave SubSampling at 0. pasm has no
  setting for vertex radiosity and needs none.
- pasm keeps these in `pasm.ini` (in the Windows folder, or `%LOCALAPPDATA%\VirtualStore\Windows` without admin rights) and
  in `default.cfg` in its config folder. It rewrites both as it works: edit them only while pasm is closed.

### Compiling the whole mst with one command

```
unpasm build --pasm <pasm.exe> [--out <unpasm's output folder>] [--from <step>] [--check] [--yes]
```

runs your own pasm through every step below ("by hand") and leaves the whole mst in pasm's Xbox master folder. It takes about
3.5 hours and asks nothing on the way. pasm must be closed, set up as in the table, and have no `mettlearms_xb.mst` in its master folder.

- **It checks first**: pasm's settings, its folders, and that no pasm is running. What is not as it must be is listed, and nothing is
  started. It never changes pasm's settings. `--check` does only this part.
- It empties `LightMaps\` and `VIS\` (it says what is in them, and asks if there is anything; `--yes` answers that), starts pasm for
  each step, asks it for its own Local Rescan & Compile, waits, and closes it.
- **After each step it checks** which worlds pasm baked and compiled. It stops if pasm closes or crashes, reports files with errors, or
  bakes a world it should not have. The mst is then put back as it was before that step (pasm cannot
  open one whose compile was cut off), and `--from second` or `--from bakeonly` goes on with it, so that the long first step need
  not be done again. The first step itself cannot be gone on with.
- It presses No on pasm's "Open the error log file?". Any other box pasm opens is shown in unpasm's window and waits for you.
- The log, and pasm's own messages of each step, are in `<pasm's local folder>_build\`. Messages about textures pasm could not open and
  warnings in scripts are normal: retail's worlds name textures its mst does not have.
- `--out <folder>` names unpasm's output folder (by default pasm's local folder). If pasm's local folder is another one, unpasm
  copies its output there first, every file with its own time. That folder must hold no files: if it does, unpasm lists them and
  asks you to back them up and move them out, and copies nothing until you have. It never moves or deletes them itself.
- pasm shows its window while it works. Ctrl+C ends unpasm, not a compile pasm has begun.
- When it is done, `unpasm verify <retail .mst> <rebuilt .mst>` checks the new mst against the one you started from ("Checking your
  own rebuild", below).

### Compiling the whole mst by hand

**1. Everything.** Start pasm with no mst in the master folder and press **Local Rescan & Compile**. It takes
**3 to 3.5 hours**; the lightmap bakes are most of that. pasm asks nothing during the run. Do not open or change
the output folder's files while it works.

After this compile pasm lists about **17,000 files again** at the next rescan. That is normal: they are lightmaps pasm itself
wrote for placed objects and left out of the mst. The next compile puts them in.

**2. The second compile of some worlds.** `_second_compile.txt` in the output folder lists the worlds (13 of the retail
mst's 58). In the mst, their bump mapping data (the basis vectors, two directions a vertex) is zero on some vertices. pasm
writes those zeros only when it compiles a world again from its own `VIS\` file, never in a world's first compile. Leave
`VIS\` and `LightMaps\` as they are, give only those `.wld` files a new time, and press Local Rescan & Compile again. For the
retail mst, in PowerShell, in the output folder:

    'we03multi03.wld','we06multi06.wld','we07multi07.wld','wecdsneak01.wld','wecrruins02.wld','wedmmines03.wld','wemccity_02.wld','wemccity_03.wld','wemccity_05.wld','wessstatn01.wld','wewjjourn02.wld','wewrresrch4.wld','wewtrace_01.wld' | ForEach-Object { (Get-Item $_).LastWriteTime = Get-Date }

No world is baked again, so it takes minutes. Do this for these worlds only: a second compile of any other world with bump maps
puts zeros where the mst has none. Skip it and only these bytes differ from the mst; the lighting is the same.

**3. Reactor 1.** Retail's bake of `werrreactr1` had an older version of the mesh `gormpmain1` than the one the mst ships.
unpasm writes it to `<output folder>_bake_only\`, with the steps in the `.txt` beside it. In short:

1. Keep `APE\gormpmain1.ape` somewhere outside the output folder, and put the older one in its place.
2. Delete `VIS\werrreactr1.vis` and the folder `LightMaps\werrreactr1`. pasm saves each world's visibility data in `VIS\` and,
   while the world's own geometry is unchanged, uses it again instead of baking the world anew. Swapping a placed mesh does not
   change the world's geometry, so without this step pasm keeps Reactor 1's first bake, made with the newer mesh.
3. Give `APE\gormpmain1.ape` and `werrreactr1.wld` a new time, then Local Rescan & Compile (about 10 minutes).
4. Put the kept `gormpmain1.ape` back, with a new time, then Local Rescan & Compile once more: only the mesh is compiled.

Skip it and only that world's lighting near the mesh is a little off.

### Good to know

- **With an existing mst, pasm compiles only the files whose time differs from their entry in it.** An empty master folder
  gives a whole new mst.
- **Keep `VIS\` and `LightMaps\` after a compile.** If you empty them and compile one of the listed worlds again, that is a first
  compile, and it needs its second one again.
- **`LightMaps\` and `VIS\` start empty**, and pasm fills them with its own bakes. unpasm does not put retail's
  lightmaps there, although the mst holds them: with retail's 2,004 lightmaps in `LightMaps\` the 2003 pasm
  crashes a few minutes into a whole build, and with the folder empty the same build goes through.
  pasm writes its bakes there under the same names. To look at retail's lightmaps, run with `--retail-lightmaps`:
  they are decoded into `<output folder>_retail_lightmaps`, beside the output, never inside it. Do not copy them in.
- unpasm's reports (`*.txt`, in the top folder and in `Worlds\`, `MTX\`, `SMA\`) can stay: pasm's scan skips them.
- **Use the 2003 `pasm.exe`.** The later `pasm3.exe` lays out some lightmap charts wrongly (faces at exactly 45 degrees), and
  the recovered data was tuned against the 2003 build.

## How close it comes to retail

Checked on 12/30/2026: this version run as a user would (the recovered data downloaded from GitHub), its output compiled
by the 2003 `pasm.exe` into one new mst with `unpasm build`, and that mst compared with retail's entry by entry,
on a PC whose CPU does Intel's arithmetic (see "Animations and your CPU"):

| Entries | Count | Against retail's |
|---|---|---|
| Worlds (`.wld`) | 58 | all equal apart from pasm's memory bytes (below), every vertex colour pasm's bake computes included |
| Lightmap textures (`.tga`) | 2,004 | all byte for byte |
| Object meshes (`.ape`) | 1,289 | 3 byte for byte, 1,286 equal apart from pasm's memory bytes |
| AI graphs (`.gt`) | 55 | all equal apart from pasm's memory bytes |
| Animations (`.mtx`) and cameras (`.cam`) | 588 and 20 | all byte for byte |
| Tables, particles, load lists, sounds, sound banks, fonts, scripts (`.csv .fpr .rdx .wvb .sfb .fnt .sma`) | 1,603 | all byte for byte |
| The game's textures (`.tga`, not lightmaps) | 2,005 | 96 byte for byte, 3 equal apart from compressor leftovers (below), 1,906 differ |

**The game's textures** are the one kind that does not come back. The mst holds them DXT compressed; unpasm writes each
as a `.tga` decoded from those blocks, and pasm compresses it again. Retail's were compressed from the designers' original
art, which the mst no longer holds, so a second compression of the decoded picture gives slightly different blocks.
The lightmap textures are not affected: pasm bakes them anew, and every one is retail's bytes.

**The mst file as a whole** is not retail's bytes: its header and directory differ (sizes, counts, where each entry
sits), and the rebuilt mst holds entries retail's does not. These are 8,572 lightmap textures that pasm bakes for placed objects and that nothing in the mst refers to,
and 4 stand-in meshes for meshes the worlds place but retail's mst lacks (`gosr_door2`, `grmrratnd00`, `gp_grenade1`,
`gp_plife01`). Retail's directory also marks three meshes vertex-lit that the rebuild does not (`godm_drill`,
`gomkskiff00`, `gowrcwalk02`); their own bytes are the same.

### Checking your own rebuild

```
unpasm verify <retail .mst> <rebuilt .mst>
```

compares the mst `unpasm build` made with the one you started from, entry by entry, leaving out only the bytes listed below,
and prints the table above for your two files (a few seconds). It ends with BYTE-MATCHED (exit code 0) or NOT BYTE-MATCHED and
the names of the entries that differ (exit code 1; `--all` names every one). The game's textures are listed apart and do not
count against the result. It reads both msts and writes nothing.

### pasm's memory bytes

pasm writes some records straight from memory it allocated and never cleared, so a few bytes in them hold whatever was
there before. They change from one compile to the next, on any PC, and the game does not use them. Only these bytes are
left out of the comparison, and each was traced to the line of pasm's code that writes it:

| Where | Bytes left out |
|---|---|
| Object meshes, and the meshes inside a world (`CKongToMLMesh::Convert`) | name fields: the bytes after the closing zero. Segment records: bytes 21-23. Materials: byte 35 (when bytes 32-34 are zero), byte 37 and the draw key, bytes 40-43. Collision tree nodes: byte 13, and byte 12 of a node that is not a leaf. Lights: bytes 31 and 47. The 2 bytes after an odd count of collision indices, the 4 after an odd count of collision normals |
| Object meshes and worlds | whether each material gets 20 spare motif bytes: pasm never sets the flag that decides it, so its leftover stack does. Where one side has them and the other not, they are taken out and the offsets after them moved back. Retail's mst has them in five worlds (City 5, Journey 1, Comm 2, Repair 1, Corrosion) and in 345 object meshes; pasm run normally gives them to every mesh that can have them (1,101), so 756 rebuilt meshes are 20 bytes a material longer than retail's |
| Worlds: the padding before the vis data, the streaming data and the init block | pasm writes one zero byte and then whatever follows it on its stack; the first byte must be zero, the rest is left out |
| AI graphs (`.gt`) | pasm saves the graph object as it sits in memory: header bytes 12-35 (heap pointers, which the game sets again when it loads the graph), bytes 36-47 (alignment, never set), and the pointer to each hazard name after the vertices |
| The game's textures | in a DXT1 block where only one texel is opaque, bytes pasm's compressor leaves from memory; they do not change how the block decodes |

One more field is not memory but depends on pasm's whole session: each vis volume's visit key (bytes 4-7 of each volume in a
world's vis data) is a counter pasm keeps running from one world to the next, so its starting value depends on what pasm compiled
before. It is left out only where the rebuilt keys differ from retail's by one and the same number in every volume of the world.

Nothing else is left out. The rest of a world's vis data, its init block and header are compared whole: pasm clears that memory
before it fills it.

## Animations and your CPU

Compiled by a pasm that does the arithmetic retail's build PC did, all 588 of retail's animations and all 20 cameras come back
as retail's exact bytes. That is pasm on an Intel CPU, or `pasm_intel.exe` (below) on any CPU. The stock pasm on another CPU
compiles them to keys that play like retail's but are not its bytes. Why:

pasm compresses animations with two CPU instructions (`rcpss`, `rsqrtss`) whose results differ
between CPU makes. Retail was built on an Intel CPU. So the same `.mtx` file compiles to
slightly different keys on an AMD CPU than on an Intel one.

unpasm writes its output for Intel's arithmetic on any CPU: its own copy of pasm's math uses Intel's tables, whatever CPU it runs
on. Only with `--own-cpu` does it write for the stock pasm on the PC it runs on, using that CPU's own instructions (`unpasm --cpucheck`
says whether they are Intel's). It writes each animation's `.mtx` in one of three kinds. All three are unpasm's output, written for pasm to compile;
none is the studio's original animation file.

| Kind | What the file holds | When unpasm writes it (`--anims auto`, the default) |
|---|---|---|
| **30 fps output** | A frame every 1/30 s, each a clean rotation, like an export from Max. The frames between keys are rebuilt so that pasm drops exactly the frames retail's pasm dropped and keeps exactly the keys retail kept (next section). | for an Xbox mst, when unpasm's port of pasm compiles it back to the mst's own bytes: all 588 of retail's |
| **Exact output** | Only retail's keys, one frame each, nothing between. Some values are adjusted so that a pasm doing Intel's arithmetic lands on retail's numbers, so they are not clean rotations. Built to compile to retail's bytes, but not a natural animation file. | for an animation the 30 fps rebuild does not give back (and for every animation of a GameCube mst), when the port brings it back as retail's keys or plays within 0.1 degrees of them |
| **Functional output** | Only retail's keys, adjusted so that the pasm it is written for plays the animation like retail's, though not byte for byte. | where it plays closer to retail than the exact output; with `--own-cpu` on a CPU that does not do Intel's arithmetic, every animation (for the stock pasm there) |

`--anims` chooses otherwise: `search` runs the full search (next section) for every animation without a saved result,
`keys` skips the 30 fps rebuild (exact or functional output, as above), and `exact` or `functional` force that kind.

Camera paths work the same way. Each camera is first rebuilt
as a file of true rotations at every frame (its orientation keys recovered as rotations from the
keys themselves, the frames between them put on the played path) and kept when unpasm's port of pasm
compiles it back to the mst's own bytes: all 20 of retail's cameras do, and real pasm agrees.
Otherwise (a camera that does not come back, `--anims keys | exact | functional`) the camera's rotations
are steered for Intel's arithmetic, or with `--own-cpu` for the stock pasm of the PC unpasm runs on. `CAM\_cams.txt`
lists every camera and how it was made. **On a PC whose CPU is not an Intel, compile with `pasm_intel.exe`** (below);
with the stock pasm there, `--own-cpu` gives animations that play like retail's. `unpasm --cpucheck` only prints the check's result.
`MTX\_anims.txt` in the output lists every animation, how it was made and how close it comes.

### A pasm that compiles the same on any CPU: `unpasm intelpasm`

The two instructions are not only in pasm's animation code. Fang, the engine library pasm is built on, uses them (and `rsqrtps`)
for its square roots, reciprocals, divisions and vector normalizing, and pasm calls those while it compiles meshes and worlds and
bakes lightmaps too. pasm.exe holds 288 of them, and nothing else in it depends on which company made the CPU.

```
unpasm intelpasm <pasm.exe>
```

writes `pasm_intel.exe` beside your pasm.exe (which it does not change). In the copy each of the 288 instructions jumps to a few lines
in a new section that give Intel's result from Intel's tables and jump back, so the copy computes on any CPU what pasm computes on an
Intel one. It accepts only the 2003 pasm.exe (checked by its code's bytes). Use it in place of pasm.exe: `unpasm build --pasm pasm_intel.exe`.

Checked on an Intel CPU: Intel's tables against the CPU's own instructions for every one of the 4,294,967,296 inputs, and each of the
288 replacements against the instruction it replaces on 2,000 random states of registers and memory, flags included; no difference;
and a whole mst compiled with `pasm_intel.exe` gives `unpasm verify` BYTE-MATCHED, as `pasm.exe` does. It compiles about a third slower
than `pasm.exe`. On an AMD CPU, `pasm_intel.exe` gave `unpasm verify` BYTE-MATCHED twice: compiling the output unpasm wrote on
the Intel PC, and a whole round trip on the AMD PC (unpasm there, then the build). A second Intel PC gave BYTE-MATCHED as well.

### 30 fps animation output

Exact and functional output have frames only at retail's key times, and to compile back to retail
some of their matrices are not plain rotations. The 30 fps rebuild takes another route: for each
animation it builds a 30 fps `.mtx` where every frame is a true rotation (with a uniform scale only where
retail stores one, and mirrored where the artist mirrored a node in Max), on the 1/30 s grid, and places
the frames so that pasm's own key test keeps exactly the keys retail kept. Like the game's exporter, it
leaves out the frames inside a held pose. Where retail was built with other settings it also writes the `.aid` (key threshold,
uncompressed keys).

Finding which frames the exporter left out is a search. For most animations it takes a second or two,
for some minutes, and for some it finds nothing. So what the search found for the retail mst is
saved in `Recovered Data\Animations` (a line an animation: the threshold and the left-out frames, used
only for an animation with the same compiled bytes). With a line, unpasm builds the file without
searching and checks it in its port of pasm. Without one (another mst, or no data folder) it
searches for a limited number of steps, the same on every PC. `--anims search` runs the full search
instead (hours for a whole mst). An animation the rebuild does not give back exactly is written as exact or
functional output (above). A GameCube mst's animations are not rebuilt: they are all exact or functional output.

`lmtools mtx30 <mst> [<anim> ...] -out <folder>` runs the rebuild on its own (`-effort <n>` widens the
search, `-maxwork <millions>` limits an animation's steps, `-jobs <n>` the cores used, `-hints <file>`
writes the lines to save, `-usehints <file or folder>` builds from saved lines, `-v` reports each bone
that failed). `lmtools mtxcheck <mst> <folder>` checks a folder of unpasm's `.mtx` files against an mst: compiled
the same in the port, frames on the 1/30 s grid, every matrix a rotation.

On the retail mst, all 588 animations come back this way, and pasm.exe compiles them to
retail's exact bytes. Nine of them have a bone (the Miner's bedroll) whose keys neither a rotation nor a mirror gives: its
node was scaled unevenly, and unpasm writes it as a rotation with the second and third axes longer by one constant factor;
one more (`aocf_dstryr`) has a node whose three axes are each a hair off 1. One (`aormbridge`) has 51 bones under one
scale of 0.494: pasm reads a whole band of row lengths as that scale, and its keys come out right only at the one
length the bones really had, which the search finds from the keys and the saved line keeps (`len=`). The frames between keys are
rebuilt, not the original motion: the game only plays the keys. Checked against two of the studio's original
animation files, the rebuilt in-between poses are usually within 0.05 to 0.5 degrees.

## The art folder option

If you have the designers' art folder (their TGA tree and `.max` scenes), `--art <folder>` lets
unpasm use it:

- **Textures go to the art's folders** instead of the shipped layout's.
- **Each texture's top-left texel is taken from the art's TGA** when the art's image is the same
  image. (Compression in the mst does not keep that texel exactly.)
- **Bump maps are written as the art's height maps.** The mst holds only the normal map pasm made
  from each; without the art, unpasm works a height map back out of the normal map, fitted so that pasm's
  compile of it (its normals, mips and DXT1) gives the mst's texels back as closely as it can.
- **A world whose data file has no stored colours takes its vertex colours from the art's `.max`
  scene**, if there is one.

**This can change the lightmaps pasm bakes, and unpasm tells you where.** pasm's lightmapper reads
exactly one texel of a transparency mask, the top-left one, to decide how much light passes and in
what colour, and it looks for the mask only in certain folders. The recovered lights were fitted
with the mst-only textures. So with `--art`, unpasm compares, for every file, what the
lightmapper will read against what it reads in the mst-only output, and lists each file that
differs, on screen and in `_art_lightmap_warnings.txt` in the output folder:

- a texture whose top-left texel from the art lets a different amount of light through;
- a texture the art's folders move into, or out of, the folders the lightmapper searches (a mask it
  cannot find blocks light like a solid wall);
- a world whose vertex-lit surfaces took art colours from a `.max` scene.

One case unpasm settles by itself: where the art's texel would block light that the mst's lets
through, the mst's is kept (the mst's is what retail's lightmaps show), and `_texel0.txt`
notes it as "kept".

Without `--art`, none of this applies: the output is the mst plus `Recovered Data` alone.

## Laid out for Vissova's Ape Library

`--layout blender` writes the textures into the folder tree of Vissova's Ape Library instead of pasm's local
folder: `Recovered Data\Tables\blenderlayout.csv` names the folder of each texture (`Textures\Levels\Ruins`,
`Textures\Robots`, ...). A file it does not name goes where unpasm writes it without any layout: a texture to
`TGA\`, a mesh to `APE\`, a world to `Worlds\<world>\`, another asset to its type's folder (`CAM\`, `CSV\`, ...).
That output is for Vissova's Ape Library, not for pasm (pasm's lightmapper looks for transparency masks in fixed folders).
`blenderlayout.csv` comes with the recovered data's tables; without it, `--layout blender` stops and says which
file is missing. `--layout pasm` (the default) is the layout described everywhere else here.

## Known limits

- The game's textures are compressed a second time and most differ slightly from retail's bytes (see "How close it comes
  to retail").
- Seven assets the worlds use are not in the retail mst at all (three textures, four meshes). unpasm writes stand-ins
  for the four meshes, built from what the game draws there, so the worlds bake as retail's did.
- Retail's exact bytes need the four compiles in "What pasm needs" (`unpasm build` does them).
- On a CPU that does not do Intel's arithmetic, the stock `pasm.exe` compiles animations and cameras that play like retail's but are
  not its bytes. `pasm_intel.exe` (`unpasm intelpasm`) compiles retail's bytes there too (see "Animations and your CPU").

## Two programs, one source

The source in `src\` builds two programs:

- **unpasm** (`unpasm.exe`): this tool, the mst back into pasm's local folder. `src\core\` + `src\unpasm\`.
- **lmtools** (`lmtools.exe`): the project's development tool, every command it has: the same extraction steps
  (as separate commands with more options), the lightmap simulator and light fitter the recovered data was made
  with, and the checks that compare a rebuilt mst with retail. `src\core\` + `src\lmtools\`, compiled with
  `LMTOOLS` defined. It reads its data beside `lmtools.exe` as the development tool did (`Recovered\<world>.txt`,
  `pasmlayout.csv`, `lmpass.csv`, `lmtexel.csv`, `standins.csv`, `small_include\`), not from `Recovered Data`.
  `lmtools` with no arguments lists its main commands.

`src\core\` is shared: what only lmtools needs is behind `#if LMTOOLS` there (`CUTS.md`), and the few parts each
program still has its own copy of are listed in `src\DUPLICATES.md`.

## Building from source

```
powershell -ExecutionPolicy Bypass -File src\build.ps1 [-OutDir <folder>]
```

uses the C# compiler that comes with Windows and builds both programs in one run: `dist\unpasm.exe`,
`dist\lmtools.exe`, `dist\README.md` (this file), `dist\run_unpasm.bat` and `.ps1` (the menu, from `src\`) and `dist\Recovered Data\` (its README and the script include library; the
world files and tables are downloaded at runtime). `-OutDir <folder>` writes them there instead of `dist\` (for a test build).
`CUTS.md` lists what lmtools has that unpasm leaves out.

The project's working scripts (the lightmap simulators and fitters, the cloud fitter's tuning scripts, the byte-match agents' one-off
scripts and the earlier world checks) are kept, as they were, on the branch
[`archive/tools`](https://github.com/zstorm4/UNPASM/tree/archive/tools/tools): not finished tools, and nothing unpasm or lmtools
builds or needs.

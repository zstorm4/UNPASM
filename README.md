# unpasm

unpasm turns Metal Arms' master file (the Xbox's `mettlearms_xb.mst`, or the GameCube's `mettlearms_gc.mst`) back into the source files that
**pasm**, the studio's asset compiler, builds a master from. Point pasm at unpasm's output and it
can compile the game's assets again, lightmaps included.

It reads Metal Arms' Xbox masters: the retail game's, the E3 2003 build's (see "The E3 2003 master" below), and the
E3 review and demo discs' (see "Other Xbox masters"); and the GameCube's, from the four release discs (see "GameCube
masters"). It says at the start which one it was given. Any other build is tried, with a warning that it is untested.

Download it from the repository's **Releases** page (https://github.com/zstorm4/UNPASM/releases):

```
unpasm-<date>.zip          unpasm.exe, lmtools.exe, Recovered Data\ and this README in one folder: unzip and run
unpasm.exe                 the tool on its own (it needs the Recovered Data\ folder from the zip beside it)
lmtools.exe                the project's own workbench (see "Two programs" below); you do not need it
```

`Recovered Data\` holds the script include library and a README; its world files and tables are downloaded on the
first run (below). This repository holds the source of both programs (`src\`, with `build.ps1`); building writes
them to `dist\`, which is not kept in the repository.

Nothing needs installing. unpasm is a .NET Framework 4 program; every Windows 10 / 11 PC runs it.
It needs the internet once, on its first run, to download the recovered lightmap data (below).

## Using it

1. Drag your `.mst` file onto `unpasm.exe`. (Or double-click `unpasm.exe` and type or drag the path
   in when it asks.)
2. It asks for the output folder. Press Enter to take the default, a folder named
   `<master name>_local` beside the master, or type another.
3. It runs five steps and says what each wrote:

   | Step | Writes | Time (12 cores) |
   |---|---|---|
   | 1 Textures | `TGA\...\*.tga` and `.aid` (and empty `LightMaps\` and `VIS\` folders for pasm's bakes) | 45 s |
   | 2 Object meshes | `APE\*.ape` and `.aid` | 15 s with the saved mesh orders (one process a core); minutes without |
   | 3 Worlds | `<world>.wld` and `.aid` at the top, reports in `Worlds\<world>\`; `_second_compile.txt` (see "What pasm needs") | 3 to 4 min |
   | 4 Other assets | `CAM CSV FPR RDX WVB SFB GT FNT SMA` (a GameCube master: `RDG` too) | 10 s |
   | 5 Animations | `MTX\*.mtx` and `.aid` | about 3 min on 12 cores |

4. The window stays open until you press Enter. The full report of every step is in
   `_unpasm_log.txt` in the output folder.
5. Compile the output in pasm: "What pasm needs" below has pasm's settings, the command that does every compile for you
   (`unpasm build`), and the same steps by hand.

The output folder is laid out as pasm's local folder. unpasm replaces files of the same name and
deletes nothing else.

From a command prompt:

```
unpasm [<master .mst>] [<output folder>] [options]

  --art <folder>     the designers' art folder, if you have it (see below)
  --anims <kind>     auto (default), search, keys, exact or functional (see "Animations and your CPU")
  --steps <list>     only some steps: textures,meshes,worlds,assets,anims
  --layout <name>    pasm (default) or blender (see "Laid out for Blender")
  --retail-lightmaps also decode retail's own baked lightmaps, into <output folder>_retail_lightmaps
  --data <folder>    another "Recovered Data" folder than the one beside unpasm.exe (nothing is downloaded)
  --offline          do not check GitHub for newer recovered data: use the copy already downloaded
  --update-data      download the recovered data again even when the copy here is the newest
  --yes              ask nothing: the default output folder; a folder that is not empty is accepted
  --cpucheck         only say whether this CPU does the arithmetic retail's build PC did
```

If you name the output folder on the command line, unpasm asks nothing and does not wait at the end.

## The Recovered Data folder

A compiled master no longer holds everything pasm read. Most of what is missing matters only to
pasm's lightmapper: lights that existed only for the bake, the sky and ambient settings, which
surfaces did not cast shadows, the art's colours under vertex lighting, the order of triangles.
`Recovered Data` holds that for the retail Xbox master, one file per world, plus a few small tables,
the saved orders of some meshes' triangles (`Meshes\`), the animations' saved search results (`Animations\`, see
"Clean 30 fps animation sources") and the script include library. `Recovered Data\README.txt` describes every part and the file format,
with an example of every kind of line.

The world files (`Worlds\`) and the tables (`Tables\`) live in their own repository, shared with other
projects: [Metal-Arms-Light-Map-Recovery-Data-Files](https://github.com/zstorm4/Metal-Arms-Light-Map-Recovery-Data-Files).
On every run unpasm asks GitHub for that repository's newest commit; when it is newer than the copy
it has, it downloads it into `Recovered Data` (the commit it holds is in `Recovered Data\download.txt`).
Offline, it uses the copy it already has. `--offline` skips the check; `--data <folder>` uses a folder
of your own instead. The files there are the clean published copy: the project's own copy also holds
the work notes (why each line is there); unpasm reads no note, so both give the same output.

A world's file is used only when it matches that world's bytes in your master (a hash). For a world
without a matching file, unpasm writes what the master alone gives and tells you; pasm will compile
it, but its baked lighting will be far from retail's.

## The E3 2003 master

The E3 build's master comes from the pasm build before retail's. unpasm writes its files for retail's
pasm, the one that still exists: the particle files (`.fpr`, an older version that pasm refuses) are
converted by the rule of the studio's own particle editor, and the AI graphs' older layout is read.
Its recovered data is in `Worlds\E3\`. What to know about it:

- `wfhu_droid` is almost retail's level: it has retail's lightmap lights and bakes like the E3 original.
- `we_e3_01` is not in the retail master, and its lightmap-only lamps are **not** recovered, only its ambient
  floor: lamp-lit places come out darker than in the original.
- Four fonts (`tfh1ar18`, `tfh1ar24`, `tfh1msgxb0`, `tfh1test26`) have no page texture in that master. They are
  written without it. Some twenty textures that its assets name are not in it either, and pasm's log says so.
- What pasm compiles is in retail's format. Whether the E3 game itself can load it is untested.

## Other Xbox masters

What differs between masters is chosen by the versions in the master's own header, never guessed from the data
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
  the review master get no lightmaps at all.

## GameCube masters

The American, English, French and German discs' `mettlearms_gc.mst` (signature in the GameCube's byte order, file version
1.8, `.ape` compiler 0x39, `.tga` 7). unpasm reads each file into the Xbox's layout (`src\core\GcMaster.cs`, `GcTex.cs`, `GcMesh.cs`)
and decompiles it as it does the Xbox's, so the output is the same kind: an ordinary local folder for pasm. The GameCube's
compiler versions are a numbering of their own and are never compared with the Xbox's.

What the GameCube's pasm threw away is not in its master, and unpasm does not make it up:

- **Textures**: most were halved each way, and nearly all are S3TC compressed. They are written at the size they have in the
  master. `gc_tex_format` / `gc_tex_scale=0` in a texture's `.aid` make pasm build it for the GameCube at that size and format
  again. A bump map is stored as the steps between neighbouring heights and is put back together from them.
- **Meshes and worlds**: positions are rounded (a world's to 1/32 of a unit, an object's by its size), texture coordinates to 1/256
  and wrapped at 128, normals to about a degree. Triangles that fell flat in the rounding are missing, and the ones left with their
  corners on one line are left out (they crash pasm's world conversion). Where the rounding moved a world's corner off the face of
  its room, unpasm puts it back on it (at most 0.03 of a unit), or pasm would cut the triangle there. In a mesh or world with
  vertex lighting, vertices at one place and normal share one colour.
- **Sounds**: each bank's sounds are decoded from the GameCube's ADPCM and written as an ordinary `.wvb`. A few sounds are
  shorter than the Xbox's, or other recordings: that is how the GameCube has them. Two of the American master's banks name a
  sound (`CA_12i_130`) whose sample is not in it; it is written as silence, and the log says so. `RDG\` holds the GameCube's
  own files as they are (the MusyX banks, the memory card's pictures, the levels' load orders); pasm skips them when it
  compiles for the Xbox, and the load orders are also written as the Xbox's `.rdx`. Streamed music and speech are separate
  files on the disc, not in a master.
- **Lightmaps**: no recovered lightmap data exists for these worlds' bytes, so they bake dark (see "The Recovered Data folder").
  The size of a lumel is worked out from the rounded coordinates.

The studio's GameCube pasm compiles the American master's output whole (every file and all 59 worlds), and the three levels only the
European disc has. The result is not byte for byte the disc's: textures are compressed a second time, and the worlds are dark.

The European masters' level tables have a `$` in their names (`we01mult01$.csv` for `we01multi01.csv`); they are written under those names.

## What pasm needs

unpasm only writes files. To compile them you need pasm itself, the 2003 `pasm.exe` (it is not part of this folder).

### pasm's settings

Set these once. "Settings" is Edit, Configuration Settings; pasm opens it by itself when it has no `pasm.ini`.

| In pasm | Set to |
|---|---|
| Settings: Xbox master file dir | an empty folder: the new `mettlearms_xb.mst` goes there |
| Settings: GC master file dir, Log file dir, File extraction dir, Config file dir | any folders of your own, outside unpasm's output |
| Settings: Master file | `mettlearms` |
| Settings: Local dir, Library dir, Library lock dir | unpasm's output folder, all three |
| Settings: Do not compile these file extensions | must have `*.txt` (it does by default); add `*.vis;*.bat;*.rmp;` |
| Edit menu: Disable Library Support | ticked: pasm compiles from the local folder only |
| Platform menu | Xbox |
| View menu: Hold Compile Stats | not ticked (only `unpasm build` needs this) |
| Main window: Ignore VIS, Reuse perfect match VIS only, Disable Stripping, Cut textures by 1/2 | not ticked |

- The lighting quality and lightmap size in the main window do not matter: each world's `.aid` sets its own. Leave SubSampling at 0. pasm has no
  setting for vertex radiosity and needs none.
- pasm keeps these in `pasm.ini` (in the Windows folder, or `%LOCALAPPDATA%\VirtualStore\Windows` without admin rights) and
  in `default.cfg` in its config folder. It rewrites both as it works: edit them only while pasm is closed.

### Compiling the whole master with one command

```
unpasm build --pasm <pasm.exe> [--out <unpasm's output folder>] [--from <step>] [--check] [--yes]
```

runs your own pasm through every step below ("by hand") and leaves the whole master in pasm's Xbox master folder. It takes about
3.5 hours and asks nothing on the way. pasm must be closed, set up as in the table, and have no `mettlearms_xb.mst` in its master folder.

- **It checks first**: pasm's settings, its folders, and that no pasm is running. What is not as it must be is listed, and nothing is
  started. It never changes pasm's settings. `--check` does only this part.
- It empties `LightMaps\` and `VIS\` (it says what is in them, and asks if there is anything; `--yes` answers that), starts pasm for
  each step, asks it for its own Local Rescan & Compile, waits, and closes it.
- **After each step it checks** which worlds pasm baked and compiled. It stops if pasm closes or crashes, reports files with errors, or
  bakes a world it should not have. The master is then put back as it was before that step (pasm cannot
  open one whose compile was cut off), and `--from second` or `--from bakeonly` goes on with it, so that the long first step need
  not be done again. The first step itself cannot be gone on with.
- It presses No on pasm's "Open the error log file?". Any other box pasm opens is shown in unpasm's window and waits for you.
- The log, and pasm's own messages of each step, are in `<output folder>_build\`. Messages about textures pasm could not open and
  warnings in scripts are normal: retail's worlds name textures its master does not have.
- `--out` is only a check: the folder pasm compiles is the one in its own settings, and the two must be the same.
- pasm shows its window while it works. Ctrl+C ends unpasm, not a compile pasm has begun.

### Compiling the whole master by hand

**1. Everything.** Start pasm with no master in the master folder and press **Local Rescan & Compile**. It takes
**3 to 3.5 hours**; the lightmap bakes are most of that. pasm asks nothing during the run. Do not open or change
the output folder's files while it works.

After this compile pasm lists about **17,000 files again** at the next rescan. That is normal: they are lightmaps pasm itself
wrote for placed objects and left out of the master. The next compile puts them in.

**2. The second compile of some worlds.** `_second_compile.txt` in the output folder lists the worlds (13 of the retail
master's 58). In the master, their bump mapping data (the basis vectors, two directions a vertex) is zero on some vertices. pasm
writes those zeros only when it compiles a world again from its own `VIS\` file, never in a world's first compile. Leave
`VIS\` and `LightMaps\` as they are, give only those `.wld` files a new time, and press Local Rescan & Compile again. For the
retail master, in PowerShell, in the output folder:

    'we03multi03.wld','we06multi06.wld','we07multi07.wld','wecdsneak01.wld','wecrruins02.wld','wedmmines03.wld','wemccity_02.wld','wemccity_03.wld','wemccity_05.wld','wessstatn01.wld','wewjjourn02.wld','wewrresrch4.wld','wewtrace_01.wld' | ForEach-Object { (Get-Item $_).LastWriteTime = Get-Date }

No world is baked again, so it takes minutes. Do this for these worlds only: a second compile of any other world with bump maps
puts zeros where the master has none. Skip it and only these bytes differ from the master; the lighting is the same.

**3. Reactor 1.** Retail's bake of `werrreactr1` had an older version of the mesh `gormpmain1` than the one the master ships.
unpasm writes it to `<output folder>_bake_only\`, with the steps in the `.txt` beside it. In short:

- Keep `APE\gormpmain1.ape` somewhere outside the output folder and put the older one in its place.
- Delete `VIS\werrreactr1.vis` and the folder `LightMaps\werrreactr1`. pasm uses a world's `.vis` again as long as the
  `.wld` has not changed, and then does not bake the world again.
- Give `APE\gormpmain1.ape` and `werrreactr1.wld` a new time, then Local Rescan & Compile (about 10 minutes).
- Put the kept `gormpmain1.ape` back, with a new time, then Local Rescan & Compile once more: only the mesh is compiled.

Skip it and only that world's lighting near the mesh is a little off.

### Good to know

- **With an existing master, pasm compiles only the files whose time differs from their entry in it.** An empty master folder
  gives a whole new master.
- **Keep `VIS\` and `LightMaps\` after a compile.** If you empty them and compile one of the listed worlds again, that is a first
  compile, and it needs its second one again.
- **`LightMaps\` and `VIS\` start empty**, and pasm fills them with its own bakes. unpasm does not put retail's
  lightmaps there, although the master holds them: with retail's 2,004 lightmaps in `LightMaps\` the 2003 pasm
  crashed four minutes into a whole build, and with the folder empty the same build went through (12/02/2026).
  pasm writes its bakes there under the same names. To look at retail's lightmaps, run with `--retail-lightmaps`:
  they are decoded into `<output folder>_retail_lightmaps`, beside the output, never inside it. Do not copy them in.
- unpasm's reports (`*.txt`, in the top folder and in `Worlds\`, `MTX\`, `SMA\`) can stay: pasm's scan skips them.
- **Use the 2003 `pasm.exe`.** The later `pasm3.exe` lays out some lightmap charts wrongly (faces at exactly 45 degrees), and
  the recovered data was tuned against the 2003 build.

## Animations and your CPU

pasm compresses animations with two CPU instructions (`rcpss`, `rsqrtss`) whose results differ
between CPU makes. Retail was built on an Intel CPU. So the same animation source compiles to
slightly different keys on an AMD CPU than on an Intel one.

Before the animation step unpasm runs both instructions over every possible mantissa and compares
them with Intel's tables. Then, by default (`--anims auto`):

- **CPU does Intel's arithmetic:** each animation is first rebuilt as a clean 30 fps source (next
  section) and kept when unpasm's port of pasm compiles it back to the master's own bytes. The rest
  are written as before: as an *exact* source where pasm then stores retail's own keys (or plays
  within 0.1 degrees of them); otherwise as whichever kind plays closer to retail.
- **CPU does not:** each animation is written as a *functional* source: built so that pasm on this
  PC produces an animation that plays like retail's, though not byte for byte.

Camera paths work the same way. Where the CPU does Intel's arithmetic, each camera is first rebuilt
as a source of true rotations at every frame (its orientation keys recovered as rotations from the
keys themselves, the frames between them put on the played path) and kept when unpasm's port of pasm
compiles it back to the master's own bytes: all 20 of retail's cameras do, and real pasm agrees.
Otherwise (another CPU, a camera that does not come back, `--anims keys | exact | functional`) the
camera's rotations are steered for the pasm of the PC unpasm runs on, as before. `CAM\_cams.txt`
lists every camera and how it was made. So **run unpasm on the PC that will
run pasm.** `--anims exact` or `--anims functional` force one kind (for example to prepare sources
on an AMD PC for an Intel one). `unpasm --cpucheck` only prints the check's result.
`MTX\_anims.txt` in the output lists every animation, how it was made and how close it comes.

### Clean 30 fps animation sources

unpasm's older animation sources have frames only at retail's key times, and to compile back to retail
some of their matrices are not plain rotations. The rebuild takes another route: for each
animation it builds a 30 fps `.mtx` where every frame is a true rotation (with a uniform scale only where
retail stores one, and mirrored where the artist mirrored a node in Max), on the 1/30 s grid, and places
the frames so that pasm's own key test keeps exactly the keys retail kept. Like the game's exporter, it
leaves out the frames inside a held pose. Where retail was built with other settings it also writes the `.aid` (key threshold,
uncompressed keys).

Finding which frames the exporter left out is a search. For most animations it takes a second or two,
for some minutes, and for some it finds nothing. So what the search found for the retail master is
saved in `Recovered Data\Animations` (a line an animation: the threshold and the left-out frames, used
only for an animation with the same compiled bytes). With a line, unpasm builds the source without
searching and checks it in its port of pasm. Without one (another master, or no data folder) it
searches for a limited number of steps, the same on every PC. `--anims search` runs the full search
instead (hours for a whole master); `--anims keys` skips the rebuild. An animation the rebuild does not
give back exactly is written the older way, as before. A GameCube master's animations are all
written the older way.

`lmtools mtx30 <mst> [<anim> ...] -out <folder>` runs the rebuild on its own (`-effort <n>` widens the
search, `-maxwork <millions>` limits an animation's steps, `-jobs <n>` the cores used, `-hints <file>`
writes the lines to save, `-usehints <file or folder>` builds from saved lines, `-v` reports each bone
that failed). `lmtools mtxcheck <mst> <folder>` checks a folder of sources against a master: compiled
the same in the port, frames on the 1/30 s grid, every matrix a rotation.

On the retail master, all 588 animations come back this way, and pasm.exe compiles them to
retail's exact bytes. Nine of them have a bone (the Miner's bedroll) whose keys neither a rotation nor a mirror gives: its
node was scaled unevenly, and its source is a rotation with the second and third axes longer by one constant factor;
one more (`aocf_dstryr`) has a node whose three axes are each a hair off 1. One (`aormbridge`) has 51 bones under one
scale of 0.494: pasm reads a whole band of row lengths as that scale, and its keys come out right only at the one
length the bones really had, which the search finds from the keys and the saved line keeps (`len=`). The frames between keys are
rebuilt, not the original motion: the game only plays the keys. Checked against two original source
animations, the rebuilt in-between poses are usually within 0.05 to 0.5 degrees.

## The art folder option

If you have the designers' art folder (their TGA tree and `.max` scenes), `--art <folder>` lets
unpasm use it:

- **Textures go to the art's folders** instead of the shipped layout's.
- **Each texture's top-left texel is taken from the art's TGA** when the art's image is the same
  image. (Compression in the master does not keep that texel exactly.)
- **Bump maps are written as the art's height maps.** The master holds only the normal map pasm made
  from each; without the art, unpasm works a height map back out of the normal map, fitted so that pasm's
  compile of it (its normals, mips and DXT1) gives the master's texels back as closely as it can.
- **A world whose data file has no stored colours takes its vertex colours from the art's `.max`
  scene**, if there is one.

**This can change the lightmaps pasm bakes, and unpasm tells you where.** pasm's lightmapper reads
exactly one texel of a transparency mask, the top-left one, to decide how much light passes and in
what colour, and it looks for the mask only in certain folders. The recovered lights were fitted
with the master-only textures. So with `--art`, unpasm compares, for every file, what the
lightmapper will read against what it reads in the master-only output, and lists each file that
differs, on screen and in `_art_lightmap_warnings.txt` in the output folder:

- a texture whose top-left texel from the art lets a different amount of light through;
- a texture the art's folders move into, or out of, the folders the lightmapper searches (a mask it
  cannot find blocks light like a solid wall);
- a world whose vertex-lit surfaces took art colours from a `.max` scene.

One case unpasm settles by itself: where the art's texel would block light that the master's lets
through, the master's is kept (the master's is what retail's lightmaps show), and `_texel0.txt`
notes it as "kept".

Without `--art`, none of this applies: the output is the master plus `Recovered Data` alone.

## Laid out for Blender

`--layout blender` writes the textures into the folder tree of a Blender project instead of pasm's local
folder: `Recovered Data\Tables\blenderlayout.csv` names the folder of each texture (`Textures\Levels\Ruins`,
`Textures\Robots`, ...). A file it does not name goes where unpasm writes it without any layout: a texture to
`TGA\`, a mesh to `APE\`, a world to `Worlds\<world>\`, another asset to its type's folder (`CAM\`, `CSV\`, ...).
That output is for Blender, not for pasm (pasm's lightmapper looks for transparency masks in fixed folders).
`blenderlayout.csv` comes with the recovered data's tables; without it, `--layout blender` stops and says which
file is missing. `--layout pasm` (the default) is the layout described everywhere else here.

## Known limits

- **Lighting:** with the recovered data and the steps above, all 58 retail worlds come out with the retail master's lightmaps, vertex
  colours and object colours exactly. A master without recovered data does not (see the sections on the other masters).
- **Textures** are not byte for byte retail's: they are compressed again from the decompressed pictures (1,909 of 2,005 differ).
- Some meshes the worlds place are not in the retail master. unpasm writes stand-ins for the four that had baked lighting.
- The rebuilt masters have not been tried in the games.

## Two programs, one source

The source in `src\` builds two programs:

- **unpasm** (`unpasm.exe`): this tool, the master back into pasm's local folder. `src\core\` + `src\unpasm\`.
- **lmtools** (`lmtools.exe`): the project's development tool, every command it has: the same extraction steps
  (as separate commands with more options), the lightmap simulator and light fitter the recovered data was made
  with, and the checks that compare a rebuilt master with retail. `src\core\` + `src\lmtools\`, compiled with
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
`dist\lmtools.exe`, `dist\README.md` (this file) and `dist\Recovered Data\` (its README and the script include library; the
world files and tables are downloaded at runtime). `-OutDir <folder>` writes them there instead of `dist\` (for a test build).
`CUTS.md` lists what lmtools has that unpasm leaves out.

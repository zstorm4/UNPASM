# unpasm

unpasm turns Metal Arms' master file (the Xbox's `mettlearms_xb.mst`, or the GameCube's `mettlearms_gc.mst`) back into the source files that
**pasm**, the studio's asset compiler, builds a master from. Point pasm at unpasm's output and it
can compile the game's assets again, lightmaps included.

It reads Metal Arms' Xbox masters: the retail game's, the E3 2003 build's (see "The E3 2003 master" below), and the
E3 review and demo discs' (see "Other Xbox masters"); and the GameCube's, from the four release discs (see "GameCube
masters"). It says at the start which one it was given. Any other build is tried, with a warning that it is untested.

Download it from the repository's **Releases** page (https://github.com/zstorm4/UNPASM/releases):

```
unpasm-<date>.zip          unpasm.exe, lmtools.exe and Recovered Data\ in one folder: unzip and run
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
   | 1 Textures | `TGA\...\*.tga` and `.aid` (and empty `LightMaps\` and `VIS\` folders for pasm's bakes) | 15 s |
   | 2 Object meshes | `APE\*.ape` and `.aid` | about 8 min on 12 cores (one process a core) |
   | 3 Worlds | `<world>.wld` and `.aid` at the top, reports in `Worlds\<world>\` | about 5 min |
   | 4 Other assets | `CAM CSV FPR RDX WVB SFB GT FNT SMA` (a GameCube master: `RDG` too) | 1 min |
   | 5 Animations | `MTX\*.mtx` and `.aid` | about 3 min on 12 cores |

4. The window stays open until you press Enter. The full report of every step is in
   `_unpasm_log.txt` in the output folder.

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
`Recovered Data` holds that for the retail Xbox master, one file per world, plus four small tables,
the animations' saved search results (`Animations\`, see "Clean 30 fps animation sources") and the
script include library. `Recovered Data\README.txt` describes every part and the file format,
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

unpasm only writes files. To compile them you need pasm itself (it is not part of this folder).

- **Local folder.** In pasm's Settings dialog set the local folder (and the library and library-lock
  folders) to unpasm's output folder, the master file name to `mettlearms`, and the Xbox master
  folder to where the new `mettlearms_xb.mst` should go. pasm keeps these in `pasm.ini` (in the
  Windows folder, or `%LOCALAPPDATA%\VirtualStore\Windows` without admin rights) and in a
  `default.cfg` in its config folder; with no `pasm.ini` it opens the Settings dialog by itself.
- **Disable library support** must be on (compile from the local folder only), **Xbox format** on,
  the other platforms off.
- **A whole master takes about two hours** to compile; the lightmap bakes are most of that.
- **An empty master folder gives a whole new master.** With an existing master, pasm compiles only
  the files that are new or newer than their entry in it.
- unpasm's reports (`*.txt`, in the top folder and in `Worlds\`, `MTX\`, `SMA\`) can stay: pasm's scan skips the
  file types in its `IGNORE FILE EXT` setting, which includes `*.txt` by default.
- **`LightMaps\` and `VIS\` start empty**, and pasm fills them with its own bakes. unpasm does not put retail's
  lightmaps there, although the master holds them: with retail's 2,004 lightmaps in `LightMaps\` the 2003 pasm
  crashed four minutes into a whole build, and with the folder empty the same build went through (12/02/2026).
  pasm writes its bakes there under the same names. To look at retail's lightmaps, run with `--retail-lightmaps`:
  they are decoded into `<output folder>_retail_lightmaps`, beside the output, never inside it. Do not copy them in.
- **`<output folder>_bake_only\`** holds a mesh retail's bake had in an older version than the one the master ships
  (Reactor 1's `gormpmain1`). It is for that world's bake only; the `.txt` beside it gives the steps. Skip it and only
  that world's lighting near the mesh is a little off.
- **Use the 2003 `pasm.exe`** if you have the choice. The later `pasm3.exe` lays out some lightmap
  charts wrongly (faces at exactly 45 degrees), and the recovered data was tuned against the 2003 build.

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

- One retail lightmap detail is not reproduced from the master and recovered data alone: the size of
  Repair 1's door stand-in (`NOTES.md`). (Ruins 1's glass, the other one until 12/02, now comes from the
  recovered data.)
- Five assets the worlds use are not in the retail master at all (three textures, two meshes).
  unpasm writes stand-ins for the two meshes where the game's data says what is drawn there.
- The bar for the rebuilt lightmaps is "looks the same", not byte-identical.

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
`dist\lmtools.exe` and `dist\Recovered Data\` (its README and the script include library; the world files and
tables are downloaded at runtime). `-OutDir <folder>` writes them there instead of `dist\` (for a test build).
`CUTS.md` lists what lmtools has that unpasm leaves out.

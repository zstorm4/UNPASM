# Unpasm-shipping: working notes

Started 12/01/2026 22:17. Everything here is inside `D:\unpasm-source\Unpasm-shipping`; nothing under
`Code\unpasm`, `Instances\` or `Original_Sources\` was written to, and no pasm process was touched.

## Folder

| Path | What |
|---|---|
| `src\` | the shipping sources, `build.ps1`, and the canonical `Recovered Data\` |
| `dist\` | `unpasm.exe` + `Recovered Data\` (what ships; made by `src\build.ps1`) |
| `README.md` | for end users |
| `CUTS.md` | every cut |
| `reference\` | `retailxbox.mst`, `Local_1201` (frozen copy of the main pasm's local folder, 12/01 21:50; made before fix8) |
| `work\` | scratch: `orig_src\` (the development sources as copied 22:17), `orig_src_fix8\`, the edit scripts, `ilscan\`, `baseline_exe\` (the unmodified copy built), outputs `out_base\`, `gateA_*\`, `out_art\`, logs in `logs\` |

## What the five commands use (traced from `fresh_unpasm.sh`)

| Step | Development command | Code | Data read besides the master |
|---|---|---|---|
| 1 | `textures <mst> <out>` | `Program._Textures` -> `XbTex`, `TextureAid`, `Tga`, `BumpHeight`, `XbMesh` / `XbWorld` (which textures are masks), `OutLayout` | `pasmlayout.csv`, `lmtexel.csv`, `lmpass.csv` |
| 2 | `meshes <mst> <out> --flat` | `Program._Meshes` -> `XbMesh`, `Decompile`, `NvStrip` (`StripOrder`), `Ape`, `StandIn`, `Shaders` | `pasmlayout.csv`, `standins.csv`, `lmpass.csv` |
| 3 | `worlds <mst> <out> --recover` | `Program._Worlds` -> `XbWorld`, `DecompileWorld`, `Decompile`, `PasmCells`, `LightFit.LmRecovery.FromStore / DecompileWith / SkyAid`, `LmApply.ParseLights`, `LightData` (`ApplyColors`, `ApplyLightFixes`, `ApplyOrder`, `SnapCells`, `SourceAreaMetric`, `ApplyAid`, `TriKeys`), `apetris` (through `Main`), `LightMapSettings`, `LightRefine.Write`, `ApeVis.Volumes`, `MaxFile` only with `--max` | `Recovered\<world>.txt` (58), `pasmlayout.csv` |
| 4 | `assets ... cam csv fpr rdx wvb sfb gt fnt sma` | `Assets.cs`, `Cam.cs` (`PasmCam`), `PasmMath`, `IntelSse`, `SmallAmx`, `SmallDecompile` | `small_include\*.inc`, `pasmlayout.csv` |
| 5 | `assets ... mtx` | `Assets.cs`, `Anim.cs`, `PasmAnim.cs`, `PasmMath`, `IntelSse` | `pasmlayout.csv` |

With every world having a matching data file, step 3 never entered the simulator (`LmRecovery.Run` is only the fallback),
so cutting it changes no output. `fresh_unpasm.sh` unsets `UNPASM_STORE UNPASM_ONLY UNPASM_MTX_EXACT UNPASM_MTX_FUNCTIONAL
UNPASM_CAM_INTEL`; the other variables the paths read are listed in `CUTS.md` (all experiments or diagnostics; the shipping
build has the unset behaviour).

## The CPU check (animations)

`PasmMath.NativeIsIntel()` executes `rcpss` and `rsqrtss` (a small code stub) over every mantissa at two exponents and compares
with Intel's tables (`IntelSse.cs`). pasm compresses animations with those instructions; retail's build PC was an Intel.
Kept as it was (automatic in step 5), with the choice moved from environment variables to `--anims auto|exact|functional`,
its result printed before the step, and `--cpucheck` to see it alone. Cameras (step 4) are steered with this PC's own
instructions, as the development tool did with `UNPASM_CAM_INTEL` unset. This PC: Intel (exact sources where they come back).

## Art option

`--art <folder>` = the development tool's `textures --layout <folder>\TGA` + `worlds --max <folder>`. New: per-file warnings
(`Program.ArtWarn`) wherever an art-derived value changes what pasm's lightmapper reads against the master-only output:
- top-left texel (after the clear-texel rule and `lmtexel.csv`, on both sides) letting a different amount of light through:
  a warning when a compiled material uses the texture as its transparency mask, a note (file only) otherwise;
- a texture whose art folder is searched by `CLightMapTex::LoadFile()` while the shipped layout's is not, or the reverse
  (`Textures.LmSearches`: the folder list and 37 level names are from pasm's `LightMapping\LightMapTex.cpp`);
- a world taking art colours from a `.max` scene (only possible for a world whose data file has no `#! colors`:
  we04, we06, Factory, Research 3 today).

Test (`work\out_art`, textures step, art = `D:\UNPASM\PASM\Art\MettleArms`): 119 warnings (9 folder moves: black, demorefl,
red, te_1invisi1, tog_oalpha1/2 out of the searched folders; tfm_blast01, trmggrunth1/2 into them; 110 mask texels, the
largest trmjjump_02 0.93 -> 0.07-0.12, tedm_lava, tecr_wall06, tegc_dsgril 0.1 -> 0.72) and 647 notes. The worlds half of
`--art` was not run: that art folder holds no `.max` scenes.

Found on the way: the development tool's "keep the master's texel where the art's would block light" test compares the art's
texel with the master's RAW texel, not with the cleared one the master-only run writes, so tecr_wall06 / tedm_lava /
trmjjump_02 (alpha 18-23 in the art, 17 in the master) take the art's and block far more than the master-only output. Not
changed (it is the development behaviour); the warnings now show it.

Also fixed: the art's bump TGAs are read-only and were copied read-only, so a second run into the same folder failed.

## fix8 (12/01 22:30, the main session's message)

The development unpasm was changed to fix8 (base + env materials collapsed to one layer where retail's texture-instance
block shows one) while this copy was being cut. Taken: `Code\unpasm\Decompile.cs` and `XbMesh.cs` as they were at 22:30
(identical to `Instances\w1\work\envfix\src\`); not taken: its diagnostics in `Program.cs` (`mtlst`, `envdiff`, `mtlbox`,
`normdump`, `worldenv`, `texstats`). `UNPASM_ENVLEGACY=1` (the old rule) is the one environment variable still read, kept
only to compare with references made before fix8; remove it when the gate is closed on a fix8 reference.

Check of the fix8 path in the shipping exe (`work\gateA_fix8`, steps 1-4 without the switch, 23:00-23:25):
- object meshes: 1818 of 1818 files identical to worker 1's gated fix8 output (`envfix\m_fix8\APE`);
- worlds: 111 of 116 `.wld` / `.aid` identical to worker 1's `envfix\g58_fix8`; the 5 others (we01, we04, we07, we08, we14)
  are exactly the worlds whose data file in `Recovered\` is newer than worker 1's `store\` copy (18:59);
- against `Local_1201`: 43 `.wld` and 284 `.ape` differ (+ the hand-edited `gosr_door2.ape`), the counts the main session gave.

## Gate A (byte compare)

Runs (all from `reference\retailxbox.mst`, data = `Code\unpasm\Recovered` and tables as copied 12/01 22:17):

| Run | Exe | Output | Result |
|---|---|---|---|
| baseline | `work\baseline_exe\unpasm.exe` = the development sources as copied (fix7), built unchanged; the five commands of `fresh_unpasm.sh`, steps 1-4 (its mtx step stopped) | `work\out_base` | the yardstick for the cuts |
| shipping, legacy | `dist\unpasm.exe` (22:36 build), `UNPASM_ENVLEGACY=1`, all five steps | `work\gateA_leg` | steps 1-4: **10,076 of 10,076 files identical to the baseline** (`logs\cmp_leg_vs_base.txt`); only extra file `_unpasm_log.txt` |
| shipping, fix8 | `work\t_exe\unpasm.exe` (final sources), steps 1-4 | `work\gateA_fix8` | see fix8 above; everything but 43 `.wld` and 284 `.ape` identical to the legacy run |

### Result against `reference\Local_1201` (legacy run, all five steps; `logs\cmp_leg_vs_ref.txt`)

6,940 reference files. **6,810 identical**, among them all 58 `.wld` and 58 `.aid`, 1,290 of 1,291 `.ape` and all 527 mesh
`.aid`, every texture but one, every CAM / CSV / FPR / RDX / WVB / SFB / GT / FNT / SMA file, and all 588 `.mtx` with
their 199 `.aid` and `_anims.txt` (the animation step took 86 minutes beside other runs; 385 of 588 retail's own keys).

| Difference | Files | Cause | Reproduced by the shipping exe? |
|---|---|---|---|
| `APE\gosr_door2.ape` | 1 (same size, 3,668 bytes differ) | Repair 1's door stand-in: the reference holds the hand-scaled copy (0.79 / 0.8899 / 0.95, 11/29 08:28); unpasm writes `gosr_door1` unchanged. Deferred by the user (`Docs\TASKS.md` 1) | **No.** Needs a scale per stand-in in `standins.csv`; not invented |
| `TGA\Levels\Ruins\tecr_glas1x.tga` | 1 (4 bytes: the top-left texel, ours 153/202/163 alpha 255, reference 0/0/0 alpha 0) | Ruins 1's glass corner texel cleared by hand (11/29 08:35). Deferred by the user (`TASKS.md` 2) | **No.** The file's folder (`TGA\Levels\Ruins`) is reproduced; the texel would need an `lmtexel.csv` row with alpha, which the table does not have |
| `_texel0.txt` | 1 | a report: the reference's is from 11/19 21:55, before the 11/20 rule for nearly clear corners (5 more "cleared" lines now) | n/a: ours is the current one |
| `Worlds\<world>\*_recover.txt`, `_lights.txt`, `_vertrad.txt` | 43 in 28 worlds | reports: the reference's are from the 11/19-11/20 fresh run; installs since replaced only each world's `.wld` / `.aid` (which are identical) | n/a: ours match the data files in use |
| only ours: `LightMaps\*.tga` + `.aid` | 4,008 (2,004 lightmaps) | retail's own lightmaps, which the textures step decodes (as `fresh_unpasm.sh` does). The main Local has none: `LightMaps` is emptied before builds | by design; say if they should not be written |
| only ours: `_unpasm_log.txt` | 1 | the new run log | new |
| only reference: `LightMaps\we01multi01\*` | 82 | pasm's own output (its last bake) | pasm's, not unpasm's |
| only reference: `VIS\we01multi01.vis`, `.bat` | 2 | pasm's own output | pasm's, not unpasm's |

`te01wfall01.tga` (moved 12/01 to `TGA\Levels\MULTIPLAYER`, `pasmlayout.csv` row 4333): **reproduced**, identical file in
that folder. The earlier `TGA\root` moves (black, demorefl, red, te_1invisi1, tog_oalpha1/2, Comm 3's masks) are layout
rows too and are reproduced.

Not covered by this reference: fix8. With fix8 on (the shipping default) 43 `.wld` and 284 `.ape` differ from `Local_1201`
in their env materials (see the fix8 section); a post-fix8 reference is to come from the main session.

Data drift to resync before the final gate: by 12/02 02:25 five data files in `Code\unpasm\Recovered` are newer than the
copy shipped here (we01, we06, we09, we11, we14: installs after 22:17; the reference, frozen 21:50, matches the copy).
`pasmlayout.csv` is unchanged. Copy `Recovered\*.txt` into `src\Recovered Data\Worlds` and rebuild before the final gate.

The final `dist\unpasm.exe` (12/02 02:23; after the 22:36 build only `Textures.cs`, `Worlds.cs`, `Program.cs` changed, for the
art warnings and wording, plus comments) was run again over steps 1-4 in legacy mode (`work\gateA_final`) and compared
with the first run: 10,076 of 10,076 files identical (`logs\cmp_final_vs_leg.txt`). The animation step was not repeated: its sources are unchanged.

## Gate B (full pasm build): not started

Needs a pasm instance (none was touched). What it needs from whoever frees one: an EMPTY local folder for that instance
(unpasm deletes nothing), `dist\unpasm.exe <retail> <that Local>` run on that PC while its pasm is idle (about 100
minutes with animations; `--steps textures,meshes,worlds,assets` and a copy of `work\gateA_leg\MTX` saves 85 of them,
since the animations are byte for byte the reference's), an empty master folder for a whole build (about 2 hours), then
`worldinfo` / `lmsettings` / `lmcompare` against retail with the development unpasm. Decide first: fix8 on (default) or
legacy, whether `LightMaps\` should hold retail's decoded lightmaps at the start (the shipping exe writes them, as
`fresh_unpasm.sh` did), and whether to resync the five newer data files.

## Waiting for Gate B (12/02, the main session's decisions)

Gate A accepted. Decisions: (1) fix8, the shipping default; (2) retail's decoded lightmaps ARE written into `LightMaps\`,
as `fresh_unpasm.sh` does; (3) resync the data right before the run, not earlier (installs are still going on).

When the main session sends the post-fix8 reference and a freed worker instance, in this order:
1. copy `Code\unpasm\Recovered\*.txt` (not `_README.txt`) into `src\Recovered Data\Worlds`, and `pasmlayout.csv`, `lmpass.csv`,
   `lmtexel.csv`, `standins.csv` into `src\Recovered Data\Tables`; check `Decompile.cs` / `XbMesh.cs` in `Code\unpasm` still
   equal `work\orig_src_fix8\`;
2. remove the `UNPASM_ENVLEGACY` read (`Decompile.cs` `_bEnvLegacy`) and its row in `CUTS.md`; `src\build.ps1`;
3. Gate A on fix8: `dist\unpasm.exe` steps 1-4 against the new reference (animations: `work\gateA_leg\MTX` is already byte
   for byte the old reference's; compare it with the new one);
4. Gate B: the full output into the worker's emptied Local, by the instructions sent.
Nothing is running in the meantime.

## 12/02 04:27-04:50: resync, legacy switch out, Gate A closed on fix8

- Resynced from `Code\unpasm` (04:27): 12 data files newer (we01, we02, we04, we05, we06, we07, we08, we09, we10, we11, we14,
  we15); the four tables and the script includes unchanged. `Decompile.cs`, `XbMesh.cs`, `Program.cs` in `Code\unpasm` are
  still as taken at 12/01 22:30.
- `UNPASM_ENVLEGACY` is no longer read (`Decompile.cs`); no environment variable is. `dist` rebuilt (IL scan: no unreached method).
- `dist\unpasm.exe reference\retailxbox.mst D:\unpasm-source\Instances\w4\PasmFolders\Local --yes --steps
  textures,meshes,worlds,assets` (04:28-04:44, 16 minutes; worker 4's Local was empty), then the verified animations
  (`work\gateA_leg\MTX`, 788 files, byte for byte `Local_1202\MTX`) copied into its `MTX\`.
- **Gate A against `reference\Local_1202` (post-fix8, 6,910 files): 6,810 identical**, among them all 58 `.wld` + `.aid`, 1,290
  of 1,291 `.ape` + all 527 `.aid`, every texture but one, every other asset, all animations (`logs\cmp_w4_vs_ref1202.txt`).
  The differences are the same set as against `Local_1201`: `gosr_door2.ape` and `tecr_glas1x.tga` (the two deferred hand
  edits, not reproduced), `_texel0.txt` and 43 `Worlds\` reports (the reference's are from 11/19-20), ours only: 4,008
  `LightMaps\` files (retail's decoded lightmaps) and `_unpasm_log.txt`; the reference only: pasm's own 52
  `LightMaps\we14multi14\*` and 2 `VIS\we14multi14.*`.

## Gate B: build on worker 4

Build 1 asked 04:50 (`wbuild.ps1 -Instance 4 -NoCompare -TimeoutMinutes 240`; log `work\logs\gateB_build1.txt`).
(The script has no `-NoCompare` switch: the first call failed on it at once; comparing is already off inside `wbuild.ps1`.)

**pasmw4.exe CRASHED in build 1** (asked 04:45:03; crash 04:48:59, Application Error: `pasmw4.exe`, exception 0xc0000005 in
`MSVCR70.dll` at offset 0x13bc, not the 0x49a98 of the earlier crashes). Not restarted (not mine to). State left:
`xboxmst\mettlearms_xb.mst` 332,883,968 bytes, last written 04:48, header says 0 entries (pasm writes its table at the end:
the file is not a usable master; `pasm_pending.py` lists all 10,614 local files as not in it); no `LightMaps\<world>\`
folder and nothing in `VIS\`, so no world bake had written anything; the last lines of `log\pasm.txt` are script warnings
at 04:47:41 (scripts compiled; no error line). My listener script was stopped.
What this Local has that `Local_1202` (which compiles) has not: the 2,004 retail lightmaps + `.aid` in `LightMaps\`, the
unscaled `gosr_door2.ape`, the uncleared `tecr_glas1x.tga` texel, the report `.txt` files. Cause not established.

05:50 message: `Recovered\we09multi09.txt` replaced (worker 3's p1). Resynced, `dist` rebuilt, and (pasm not running) the
worlds step run again into worker 4's Local (04:52-05:00): all 58 `.wld` / `.aid` equal `Local_1202`'s except
`we09multi09.wld` (the new data).

**Build 2 (07:22, main session's instruction): `LightMaps\` emptied.** pasmw4.exe restarted and the partial master deleted
by the main session. The 4,008 retail lightmap files moved from worker 4's `Local\LightMaps` to `work\w4_LightMaps_moved\`
(not deleted); an empty `VIS\` made. `wbuild.ps1 -Instance 4 -TimeoutMinutes 240`, log `work\logs\gateB_build2.txt`.
It passed the earlier crash point (04:48:59 = 3:56 in) and the first `LightMaps\<world>\` folder appeared by 07:31.

So the shipping exe no longer writes retail's lightmaps into the output (07:35 build): step 1 makes `LightMaps\` and
`VIS\` empty; `--retail-lightmaps` decodes them into `<output folder>_retail_lightmaps`, beside the output (pasm scans the
whole local folder, so no folder inside it is safe). Checked: with the option the 4,008 files are byte for byte the ones
written before; without it the `TGA\` tree and `_texel0.txt` are unchanged (2,207 files). README and usage say why.

## Gate B result (12/02 09:19): the build went through

Build 2 (`LightMaps\` empty): asked 07:22:25, pasm done after 7,036 s (117 minutes), master written 09:19:41, 58 worlds
baked, pasmw4.exe still running, no dialog left. Master 564,817,920 bytes, 7,633 entries + 2,997 `.aid`; copy:
`work\gateB\gateB_w4.mst`. `pasm_pending.py` afterwards: every source file "same"; "not in master" are only pasm's own bake
files in `LightMaps\<world>\` (8,484 `.tga` + `.aid`; the per-world counts equal the references': we01 41, we14 26). No
second build was run: nothing of unpasm's was pending, and a second Rescan would compile pasm's own bake files as
textures (the main pipeline empties the bake folders before every build for that reason).
**So retail's lightmaps in `LightMaps\` were what crashed build 1**; the shipping exe no longer writes them there.

Compare with the development unpasm (`UNPASM_LOCAL` pointed at my own folder), new master against retail and against the
live master's copy `Output\inv\q2\snap_q2.mst` (07:38); outputs and `summary.txt` in `work\gateB\`:
- `instkinds`: `all: ->- 6424, L>L 427, V>V 5393`, as expected; every line equal to the live master's.
- `lmsettings`: all 58 lines equal to the live master's. `worldinfo`: all 58 equal to the live master's.
- `lmcompare` by triangle: **54 of 58 worlds score exactly as the live master** (mean 2.005 against 1.947). The four:

| World | New | Live | Cause |
|---|---|---|---|
| Ruins 1 (`wecrruins01`) | 4.43 | 2.37 | `tecr_glas1x.tga`'s corner texel, cleared by hand in the main Local (TASKS.md 2); not reproduced by unpasm |
| Repair 1 (`wesrrepair1`) | 3.53 | 3.03 | `gosr_door2.ape`, scaled by hand in the main Local (TASKS.md 1); not reproduced |
| we04 | 2.20 | 1.70 | data file installed 07:22 (j03), after this output's resync; 2.20 is the score of the data it was built from (`q2\results.txt` lr) |
| we01 | 9.53 | 9.20 | data file installed 07:33 (je02), after the resync; 9.53 is the previous install's score (kw) |

After the compare the two newer data files (we01, we04) were copied into `src\Recovered Data\Worlds` and `dist` rebuilt
(09:22), so `dist` holds `Code\unpasm\Recovered` as of 09:22. That last `dist` was not run through pasm.
Worker 4's folders are left as they are (its Local = this output + pasm's bakes; the retail lightmaps moved out are in
`work\w4_LightMaps_moved\`).

## Open

- The two hand edits (TASKS.md): Ruins 1 +2.07 and Repair 1 +0.50 from a shipping run until unpasm writes them.
- The interactive prompts (drag and drop, typed paths, Enter to close) were not run in a real console window.
- `--art`: the worlds half (`.max` scenes) was not run; the art-texel test of the development tool compares with the raw
  master texel (see "Art option").
- `--retail-lightmaps` output was checked for content only, never given to pasm (it must not be).

## 12/02 16:44 (main session): the tecr_glas1x hand edit is gone
The live data no longer uses the `tecr_glas1x` texture copy: `lmpass.csv`'s `gocrbldgls1` row and `pasmlayout.csv`'s `tecr_glas1x.tga` row are removed, and `gocrbldgls1.ape` names `tecr_glas01` again. Ruins 1 (`wecrruins01.txt`: `#! noblock obj004/005/007 gocrbldgls1`) and City 5 (`wemccity_05.txt`: `#! noblock obj092 gocrbldgls1`) use the noblock flag instead. Bakes are identical. Refresh `dist\Recovered Data` and the shipping tables from `Code\unpasm`. The remaining hand edit is `gosr_door2.ape`.

## 12/03 08:13 (main session): unpasm light-model merge deployed
`Code\unpasm\unpasm.exe` now has the light-model rules (LightBake/LightBlock/LightData/LightFit/LightModel.cs; details in `Docs\LIGHTMAPS_HANDOFF.md` 12/03 08:13 and `Instances\w2\work\lmfix\notes.md`). `worlds --recover` output is byte-identical; `lmdata` changes only Trace and Zombie (their installed Recovered files already match). Also new in Recovered data since 12/02: we01's five more te01 masks are expected in `TGA\Levels\MULTIPLAYER\` (pasmlayout.csv rows 4323-4333), and many multiplayer lamp files changed. Refresh `dist\Recovered Data`, the tables and the shipping sources from `Code\unpasm` before the next shipping build.

## 12/03 ~18:15 (main session): unpasm u3 deployed
`Code\unpasm\unpasm.exe` = u3: two new opt-in data-file lines, `#! u1tag` (unlit materials get the volume's lightmap tag in slot 9, so pasm does not merge them across volumes) and `#! orderwind` (`#! order` matched by triangle winding). Without either line the output is byte-identical to the previous exe on all 58 worlds. Changed sources: LightData.cs, LightFit.cs, Program.cs. Recovered files changed today: we01, we06, we07, we11, we15, Zombie, Research 4, Corrosion, Coliseum 4 (`horiz_red` line removed), Repair 1 / Reactor 1 / Station 1 (`#! u1tag`). Refresh the shipping sources and `Recovered Data` before the next shipping build.

## 12/10 (14:50-17:45): brought up to the development unpasm of 12/09 18:26
Backup first: `work\before_1210\` (`src\`, `dist\`, and the three docs).

**Carried over** (each changed development file merged three-way against the 12/01 copy, `work\base_1201\`, with `git merge-file`;
merge scratch in `work\merge1210\`; then `work\ilscan\`: no unreached method, and the same field list as before but for `_CTri.Wind`, now read):
- `Decompile.cs`: `#! fold` / `#! nofold` (`ForceFold`, `NoFoldAll`, `NoFoldLM`, `NoFold`); `StripOrder.FirstUseWanted = !KeepLightMaps`.
- `NvStrip.cs`: the 12/09 first-use rule (a mesh's strip order also brings the VB's vertices in in index order; fu8). Its
  `UNPASM_NOFIRSTUSE`, `UNPASM_FUDIAG`, `UNPASM_FUBUDGET` reads are out (the unset behaviour). It changes the meshes step.
- `LightData.cs`: `TagUnlitSlot` (`#! u1tag`), `WriteBacks` (`#! backs`), `OrderWind` / `_TakeWind` (`#! orderwind`), `_KindKey` internal.
- `Recovery.cs` (from `LightFit.cs`): the lines `#! fold`, `#! nofold [lm | volNN:MM]`, `#! orderwind`, `#! u1tag`, `#! backs`, `#! uncut...`;
  `DecompileWith` sets and clears the fold switches.
- `Worlds.cs` (from `Program.cs` worlds --recover): orderwind before the order lines; u1tag, backs, uncut after snapcells, as the
  development tool orders them. `UNPASM_U1TAG` is not read.
- `Uncut.cs` (new): whole, but for `UNCUT_VALID3` / `UNCUT_CONSEC`; `LmUncut.ApplyFrom` holds the setup the development `Program.cs` did
  inline. No shipped data file uses `#! uncut`.
Not taken: the 12/03 light-model changes (`LightBake`, `LightBlock`, `LightModel`, `LightFit`'s fitter), `apereorder`, the diagnostics.
Unchanged since 12/01 in the development tree: every other source the five steps use, including `Anim.cs`, `PasmAnim.cs`, `PasmMath.cs`,
`IntelSse.cs`, `Assets.cs`, `XbMesh.cs` (the 12/01 18:59 date is fix8, already taken).

**Data:** `src\Recovered Data\Worlds` = `Code\unpasm\Recovered\*.txt` as of 12/10 14:59 (58 files; their SHA-1s in `work\t1210\data_sha1.txt`,
unchanged when the runs ended). `pasmlayout.csv` and `lmpass.csv` refreshed (the `tecr_glas1x` rows gone, the te01 masks in
`TGA\Levels\MULTIPLAYER`); `lmtexel.csv`, `standins.csv` and the script includes were already equal.
`Recovered Data\README.txt`: rewritten from the main session's new `Code\unpasm\Recovered\_README.txt` (12/10 15:12): both examples, the
reference for every line type and the pipeline kept; the development parts (`UNPASM_STORE`, workers, `install_q2.sh`, the q2 backups,
the simulator, line numbers) taken out; implementation names point at the shipping files; the Tables and Script Includes sections kept.
It also says the world files are the clean published copy (next paragraph).

**Clean published copy (the user, 12/10, through the main session):** `Recovered Data\Worlds` is to hold the files made by
`Code\tools\clean_recovered.py <in> <out>` from `Code\unpasm\Recovered` (which keeps the work notes): header, light lines and every
`#! ` line, `#! from` a plain origin. The main session checks it gives the same `.wld` / `.aid` and copies the clean set
(`Output\inv\q2\recovered_clean_1210`) into `dist\Recovered Data\Worlds` itself. **`src\Recovered Data\Worlds` still holds the
development files (with notes) as copied at 14:59**: copy the clean set there too, or `src\build.ps1` puts the notes back into `dist`.
Refresh both from `clean_recovered.py` whenever `Code\unpasm\Recovered` changes.

**Build:** `src\build.ps1`, no warnings; `dist\unpasm.exe` 12/10 14:59. (`dist\Recovered Data\README.txt` replaced by hand at 17:31 with
the rewritten one; `dist\Recovered Data\Worlds` not touched after the build.)

**Verification (no pasm):** both from `Original_Sources\retailxbox.mst`, steps 1-4, run side by side 14:59-17:32:
- shipping: `dist\unpasm.exe <retail> work\v1210\ship --yes --steps textures,meshes,worlds,assets` (`work\v1210\run_ship.sh`);
- development: `Code\unpasm\unpasm.exe` as `fresh_unpasm.sh` runs it (the same four commands, its five variables unset, data from
  `Code\unpasm\Recovered` beside it; also `UNPASM_LOCAL=-`, which only its simulator reads, so it never looked for a Local), into
  `work\v1210\dev` (`work\v1210\run_dev.sh`).
- `work\cmpdirs.py`: **6,067 files identical, 0 different** (`work\v1210\cmp_ship_vs_dev.txt`, kept): all 58 `.wld` and 58 `.aid`,
  1,818 `APE` files, 2,205 `TGA`, 232 `Worlds\` reports, every CAM / CSV / FNT / FPR / GT / RDX / SFB / SMA / WVB file, `_texel0.txt`.
  Only in the shipping output: `_unpasm_log.txt`. Only in the development output: 4,008 `LightMaps\` files (retail's decoded
  lightmaps, which the shipping exe writes only with `--retail-lightmaps`, outside the output: the intended cut of 12/02).
- Step 5 (animations) not run: its sources are unchanged since the last shipping build, whose animations matched byte for byte.
- Times: meshes 51 minutes in both (7 before: the first-use search), worlds 100 minutes in both (10 before), with the two runs side by
  side and other work on the PC; README's table says so roughly.

**Open:** the clean data set into `src\` and `dist\` (main session); no pasm build of this `dist` (the byte-identical sources stand for
it); the two old opens above (`gosr_door2`, `--art` worlds half) remain; Ruins 1's glass is now data (`#! noblock`), not a hand edit.

## 12/10/2026 (evening): the worlds step back to about 5 minutes

The data files hold 10,858 `#! apetris` lines (620 on 12/01). worlds --recover replayed each one as its own
`apetris` run through two temp files: write the world, read it, check it rewrites, edit, write. That took the worlds
step from about 10 to about 100 minutes. `ApeTris.Apply` now makes the edit on the world in memory, and `Worlds.cs`
makes all a world's edits on one copy, written and read back once (checked once to rewrite byte for byte). The
per-triangle lines are left out of the log. Worlds step alone: 263 s. All 116 .wld/.aid byte-identical to the
development unpasm's (which got the same change, 272 s, 348 of 348 output files identical to its build before).
Backups: work\before_tris1210. The meshes step (about 51 min since the 12/09 first-use strip order) is unchanged.

## 12/10/2026 (night): the meshes step shared out among processes

Since the 12/09 first-use strip order the meshes step took about 48 minutes in one process (6 without it); 86% of that
is 725 display lists that use the whole extra first-use search. Meshes.cs now starts one process of unpasm.exe a core
(`--meshes-child`, hidden). Each takes the biggest mesh no other has claimed (claim files in %TEMP%), decompiles it as
it would alone, and writes its report and counts; the step's own process prints the reports in turn and adds up the
counts. On 12 cores: 504 s; all 1,818 .ape/.aid byte-identical to a one-process run, the same summary counts.
The report's per-mesh lines come grouped by process, not in master order. Backups: work\before_meshjobs1210.

## 12/11/2026: the animations step from over an hour to about 4 minutes

A profile put 99.6% of each animation's build in PasmAnim's orientation solver, and in it the diagonal search of
_OrientBranch (up to 30,000 steps each way; most searches run them all). Three changes, each giving the same numbers:
the rsqrtss / rcpss delegate without the security stack walk; the CPU's own results kept by input (PasmMath._Native);
and the search worked in place (row 0's length once, BuildQuatA into a buffer). Then the biggest animations go first, so
no long one runs alone at the end. On 12 threads: 4561 s -> 252 s; all 788 files byte-identical to the old run.
Backups: work\before_mtxfast1211.

## 12/11/2026: bump maps fitted through pasm's compile

Without the art, bump maps came out blurred and warped. The height was fitted to the master's texels as if they were
pasm's normals, but they are pasm's normals after DXT1 (each texel moved onto its block's line of four colours, 2-3
times as far across that line as along it), with the mips box-filtered from the full-size normals. Against the art's
height maps the fine grain came out about 0.77 of the art's and the large shapes 1.6-2.4 times. BumpHeight.FromMaster
now runs the first fit through a model of that pipeline: 8-bit heights, pasm's normals, its mips, and a DXT1 encoder
weighted as NVIDIA's is (Dxt1Enc.cs; the art's own normals through it land 1.6-4.1 levels from retail's texels). The
target normals then move by 0.3 of what the model still misses, for 20 rounds, and the closest round is kept. Target
slopes are capped at what 8-bit heights can make, and heights past the largest scale are clipped, not squeezed.
Over retail's 19: 5.2 -> 3.0 levels from the master by the model. pasm's own compile of them is 5.18 -> 3.10 from
retail's top levels, every one closer and the lower levels too. Correlation with the art's height maps goes from 0.892
to 0.911, and the finest grain is back to 0.9-1.0 of the art's (the largest shapes are still 1.5-1.7 times on the two measured). Also: four DXT3 colour textures that materials have in a bump slot
(tewj_met07, tewj_tile02, tewt_tile02, tewz_scrws) were turned into height maps, 70-98 levels off. They are now written
as the textures they are (BumpHeight.IsNormalMap: under a quarter of the texels unit-length normals; the 19 real ones
have 58-100%, these 0-2%). Two of them are transparency masks, so their top-left texel is cleared like the others.
The textures step takes 24 s, up from about 11. Every other file is byte-identical. Backups: work\before_bumpfb1211.


**12/11/2026: object meshes' light flags.** `Decompile.Light` turned an object mesh's lights back with the world rule
(no NOLIGHT_TERRAIN = LIGHT_SELF), but pasm converts an object's lights differently (MLMesh_Light.h: LIGHT_SELF becomes
LIGHT_ATTACHED, "light the mesh this light is on"). 22 meshes' lights lit their own mesh in game: Glitch's headlamp lit
the top of his dome, which retail's doesn't. Now object meshes take pasm's object rule; all 45 object lights compile to
retail's flags. Only those 22 .ape change (the flag byte); worlds are byte-identical. Backup: work\Decompile_before_objlight1211.cs.

**12/11/2026: texture flip rates and shape sizes.** Two values came back rounded the wrong way. (1) A texture flip of N
frames was written as 60 / N frames per second; pasm stores (u8)(1 / (fps / 60)) (MLMaterial.cpp 615-625), and 60 / N comes
back a hair under N and truncates to N - 1: 292 layers in 130 meshes and 146 level materials in 21 levels flipped too fast
(2 frames became 1, twice the speed). Now 60 / (N + 0.01). (2) pasm multiplies a sphere / cylinder / box's sizes by its
matrix rows' lengths and then divides the matrix by the right row's (KongToWorldInitFile.cpp 600-735); the compiled
matrix keeps the up and front rows' scale, so writing the compiled sizes had pasm scale them again: 301 of 3513 shapes
were off by more than 1% (particle emitters, debris boxes, music and kill volumes, up to 95%). Sizes are now divided by
the row lengths. Baked in pasm for all 58 levels: lightmaps identical; every shape within 0.05% of retail (pasm's own
square root), every level material and mesh flip rate equal to retail's. 142 .ape and 56 .wld change (no .aid).
Backups: work\unpasm_before_fliprate1211.exe, the sources in Output\inv\q2\fliprate_1211.

## 12/11/2026: one source, two programs (unpasm and lmtools)

The development unpasm (`D:\unpasm-source\Code\unpasm`, 12/11 11:47, exe md5 51f4c41c...) and this tool are one tree now
(`src\core\`, `src\unpasm\`, `src\lmtools\`; README "Two programs, one source"; CUTS.md; `src\DUPLICATES.md`). `src\build.ps1`
builds `unpasm.exe` (core + unpasm) and `lmtools.exe` (core + lmtools, `/define:LMTOOLS`) in one run, `-OutDir` for test builds.

- The 17 files the two had in different versions were merged by `work\split\automerge.py`: the development file is the base, each
  shipping difference an `#if LMTOOLS` (development) `#else` (shipping) block, a shipping cut an `#if LMTOOLS` block; then tidied by
  hand (whole methods per block in `OutLayout.cs`, `Assets.cs`). `work\split\cstok.py` preprocesses each source both ways and
  compares it as code with the development and the shipping files: equal but for what is listed next.
- One copy now of: the data-file reader (`Recovery.cs`; lmtools' `LightFit.cs` keeps `LmRecovery.Run` / `Store` as the other half of
  a partial class; `LmApply.ParseLights` / `Orient` / `_New` and `LightRefine.Line` / `Write` are `LightsFile`'s), `ApeTris.cs`
  (was `Program.ApeTris`), `DataFiles.cs` (the table loaders, the data paths: lmtools keeps the development paths beside the exe and
  its environment variables), `LmUncut.ApplyFrom` (lmtools' `worlds` calls it in place of the inline copy). The step front ends
  stay twice (`src\DUPLICATES.md`).
- lmtools' usage says lmtools. unpasm has `--layout pasm|blender` (`Tables\blenderlayout.csv`, the development `--layoutcsv` rules);
  `DataFiles.Missing()` does not need that table, and `--layout blender` without it stops and names it.
- Backups: `work\split\before\` (the docs, and `before\src\` the whole tree as it was). Proof scripts and outputs: `work\split\p1\`
  (unpasm), `p2\` (lmtools), `p3\` (blender). Final builds: `work\split\b3\`. `dist\` is untouched (not deployed).

Proofs (all against `retailxbox.mst`; outputs compared byte for byte, `work\cmpdirs.py`; logs with `work\split\tools\cmplog.py`):

1. **unpasm = the shipping unpasm** (`dist\unpasm.exe` of 12/11, copied to `work\split\ref_shipping.exe`): all five steps, `--yes --data`
   a copy of `src\Recovered Data` with Worlds\ and Tables\ from the data repository. 6,852 of 6,852 files identical; `_unpasm_log.txt`
   (11,063 lines) and the console the same but for times, durations and the output folder's name. (`work\split\p1\`)
2. **lmtools = the development unpasm** (`Code\unpasm\unpasm.exe` copied with its tables, `small_include\` and `Recovered\` to
   `work\split\p2\bin\`; lmtools beside it; `UNPASM_LOCAL=-` so neither looks for a pasm Local). `textures`, `meshes --flat`,
   `worlds --recover` (58), `assets` (every type, mtx too): 10,860 of 10,860 files identical; stdout identical but for the two
   stand-in lines of `meshes` (printed by the child processes as they finish: order only) and the output folder's name in `assets`.
   `list tga`, `worldinfo`, `lmsettings`, `instkinds` and `lmlevels` (retail vs a copy of `Output\inv\q2\snap_q2.mst`), `lmcompare`
   and `vrcolors` (we10multi10, we03multi03, wewchold_01), `vrdiff` (stdout and report), `triat`, `apelights` (two worlds), `lmmap`
   (6 images), `lmapply` and `lmrefine -ratio 0.7` on we10multi10: 38 of 39 files identical; the one left is `lmrefine`'s stdout,
   whose `times:` line (seconds) is the only difference; its lights file is identical. (`work\split\p2\`)
3. **`--layout blender`**: unpasm's textures step with it vs the development `textures --layoutcsv blenderlayout.csv`: 2,203 of 2,203
   files identical (the development tool also writes retail's 2,004 lightmaps with their .aid; unpasm does not). Of the table's
   4,723 rows, 1,999 name a texture of the master and it lands in that row's folder; 446 repeat such a name with another folder and
   the first row's wins (as the development tool); 2,278 name a texture the master does not have. The master's 5 textures the
   table does not name go to `TGA\`, as in the development tool. Without the table: "--layout blender: no ...\Tables\blenderlayout.csv",
   exit 1, nothing written. (`work\split\p3\`)

## 12/16/2026: lmpack, pasm's lightmap layout before the bake

`lmtools lmpack <built .wld> [-ss <lumel>] [-vol n,...] [-check <mst> <world>] [-out <csv>]` (`src\lmtools\LightPack.cs`)
works out where pasm will put every lightmapped triangle: the triangle order (segments by volume, lightmapped materials, a
two-sided material's backs after its fronts), the neighbour links, the charts, each chart's box, the skyline packing with its
page and lumel doubling, and each corner's texels. The lumel comes from the `.aid`'s `light_map_mbs` and the lit area metric
(backs included), as `LightMapSettings` has it. `-check` reads a master's lightmaps of the world and counts the triangles at the
same texels, per volume; `-out` writes a line a triangle with both.

Proof (cloud pasm under Wine, quality 2): the layout from the `.wld` alone puts every lightmapped triangle at the bake's texels
for we01 (8,470), we05 (6,691), we07 (12,025, once the lumel is pasm's float 0.1f x 9 = 0.90000004), we08 (7,856), we11 (5,645) and we15 (5,809). Against retail it gives the counts the light
fitter's simulator measured (we08 5,416 of 7,856; we15 5,769 of 5,809), so a candidate `#! order` can be judged in a second.
It builds with C# 5 (the Framework compiler `build.ps1` uses).

## 12/17/2026: animations rebuilt as 30 fps sources in the animation step

Duet's `lmtools mtx30` (Rev30*.cs) is now in `src\core` and is the animation step's first try, on Xbox masters and a CPU
doing Intel's arithmetic: each animation as a 30 fps source of true rotations, kept only when the port compiles it back to
the master's bytes; today's method (frames at retail's key times) for the rest, unchanged. GameCube masters are left as they were.

- **Saved search results**: `Recovered Data\Animations\*.txt` (`core\AnimHints.cs`; format in `Recovered Data\README.txt`), a
  line an animation, keyed by the SHA-256 of its compiled bytes: the `.aid` threshold and the frames each bone leaves out. With
  a line the source is built once, no search. `none`: searched, nothing found, not searched again. No line: a search of
  `AssetCommands.MTX_SEARCH_WORK` (10M) steps. `--anims search`: effort 2, no limit. `--anims keys`: no rebuild.
  `DataDownload` takes the `Animations` folder when the data repository has one. The file for retail (588 lines, 76 KB) was
  written by `lmtools mtx30 <mst> -hints <file>`; it is not in this tree (it goes with the recovered data).
- **Steps in place of stopwatches**: the search counted its rounds by a stopwatch, so a slower or busier PC found fewer.
  `Rev30.Work` counts pasm-math calls and scan steps; rounds end by that count.
- **The frame grid**: `1.0f / 4800.0f` written inside a double product is folded in double by the Framework's csc (frame 50
  became 1.66666663, the exporter's is 1.66666675); the step is now a float field.
- **Speed**: the search's state is each thread's own (`[ThreadStatic]`), animations side by side in one process; candidate
  rotations made as they are read and kept an animation long; filled segments reused; the key scans (`Rev30Solve._ScanAll`,
  `Rev30U._Scan`) find the run of steps by halving (pasm's component never falls as qc rises: Intel's rcpss / rsqrtss tables
  never turn back, checked over every positive float) and keep the best 40 in place of sorting every hit.
- `lmtools mtx30`: `-jobs`, `-maxwork`, `-hints`, `-usehints`, `-fromsources`. `lmtools mtxcheck <mst> <folder>`: a folder of
  sources against a master (same in the port, frames on the grid, rotations, mirrored bones).

Measured on retail, real pasm (the 2003 build) compiling unpasm's 588 sources: 556 byte-identical entries (385 before), 546
of them 30 fps rebuilds. Every file outside `MTX` identical to the build before; the 32 animations not exact are the same
files as before. unpasm.exe and lmtools.exe write the same 756 files. Older Xbox masters (no saved lines of their own; a line
applies where the compiled bytes are retail's): demo 209 exact of 226 (163 before), E3 review 102 of 272 (86 before).

The search for the 42 left (12/17, later): all 588 of retail's animations now have a saved line that compiles back to
retail's bytes. What changed: threshold 0.7 is tried (nine animations compile back at it and at no other value from 0.3
to 1.0); frames that pasm's own key test rules out are left out first; each key's test reads two keys only, so the tests
form a tree and the key rotations that some whole choice can use are found exactly, the key whose frames are wrong named
at once; a bone whose keys no rotation or mirror gives is tried as a rotation times one constant scale on its second
and third axes (the Miner's bedroll, nine animations), or with its three axes each a constant hair off 1
(`aocf_dstryr`); a scaled bone with an unreachable key is tried at the other row lengths pasm reads as its scale; a
translation key no frame fires is retried with the key before at an edge of its step (`ardzidle003`).
`aormbridge` (51 bones scaled 0.494): pasm's measure of a row length gives 0.4940796 for a band of 16,384 floats, the
quaternion it builds is longer or shorter by where the true length lies in the band, and its key test turns on those
lengths. The search assumed the middle; the bones' one true length (0.49401505574843513, found as the only place where
every key of every scaled bone is a plain rotation's and every bone then builds) gives all 53 bones at threshold 0.6.
The line saves it as `len=`. With nothing saved, the 10M-step search finds 520 of 588 (470 before); `aormbridge` needs
`-effort 4`. `lmtools mtxthr <mst> [names]` reads an animation's limits for the .aid threshold from its keys.
Checked 12/18 in a full unpasm > pasm compile on this PC (cameras and the progress bar included): pasm.exe compiles all
588 to retail's exact bytes, and all 20 cameras too.

# What unpasm leaves out: lmtools only, or behind LMTOOLS

Since 12/11/2026 one source tree (`src\`) builds two programs (`src\build.ps1`):

| Program | Sources | What it is |
|---|---|---|
| `unpasm.exe` | `src\core\` + `src\unpasm\`, `LMTOOLS` not defined | the shipping tool: the master back into pasm's local folder, the five steps as one job |
| `lmtools.exe` | `src\core\` (with `LMTOOLS` defined) + `src\lmtools\` | the development unpasm (`D:\unpasm-source\Code\unpasm` as of 12/11 11:47): every command it has, the extraction steps, the simulator and the fitter included |

So what the shipping tool "leaves out" is now in the same tree, in one of two places:

- **whole files only in `src\lmtools\`** (compiled into lmtools only): the development `Program.cs` (the command switch: 101 commands) and the
  simulator / fitter / test files listed below;
- **behind `#if LMTOOLS` in `src\core\`**: the methods, diagnostics and environment-variable switches of the shared files that unpasm does not
  compile. Where shipping replaced a switch by a constant or a data-file flag, the file has `#if LMTOOLS` (the development code) `#else` (the
  shipping code) `#endif`, so each program keeps its own behaviour exactly.

Only in `src\unpasm\` (compiled into unpasm only): `Program.cs` (`Main`, the prompts, the five steps, `--layout`), `Textures.cs`, `Meshes.cs`,
`Worlds.cs` (the steps' front ends, cut from the development `Program.cs` commands of the same names; `DUPLICATES.md`) and `DataDownload.cs`.

Shared by both, one copy in `src\core\` (12/11): `ApeTris.cs` (the development `Program.ApeTris`), `DataFiles.cs` (the table loaders `_LmPass`,
`_LmTexel`, `_StandIns` and the data paths: under `LMTOOLS` the development tool's, beside the exe and its environment variables), `Recovery.cs`
(the data-file reader: `LmRecovery`'s fields, `FromStore`, `FromFile`, `DecompileWith`, `SkyAid`, `SkySplit`, and `LightsFile`, the
lights-file parser and writer that were `LmApply.ParseLights` / `Orient` / `_New` and `LightRefine.Line` / `Write`; lmtools' `LightFit.cs`
keeps the fitter's half of the partial class `LmRecovery`: `Run`, `Store`), and `LmUncut.ApplyFrom` (`Uncut.cs`), which lmtools'
`worlds --recover` calls in place of its inline copy.

Since 12/30 also `PasmBuild.cs`: the `build` command of both programs (the user's pasm driven through the steps in README.md).

How it was checked: `work\split\cstok.py` preprocesses each source for both programs and compares it as code (comments and layout aside)
with the development and the shipping source of 12/11: everything is the same but the de-duplication above and the usage text (lmtools
says lmtools). Then both programs' outputs were compared byte for byte with the two exes they replace (NOTES.md, 12/11).

## History of the cut (12/01 - 12/10)

The shipping tool was a trimmed copy of the development unpasm (`D:\unpasm-source\Code\unpasm`,
copied 12/01/2026 22:17, then fix8's `Decompile.cs` and `XbMesh.cs` taken at 22:30). 45 source files / 27,547 lines became 32 files /
about 16,400 lines.

**Brought up to the development tool of 12/09 18:26 on 12/10** (see NOTES.md, 12/10): what the five steps reach of the changes to
`Decompile.cs`, `NvStrip.cs`, `LightData.cs`, `LightFit.cs` (the data-file reader), `Program.cs` (worlds --recover) and the new
`Uncut.cs`, by the same method (three-way merge of each changed file against the 12/01 copy, then `work\ilscan\` until no method is
unreached). Then 36 files / about 17,100 lines (38 with the 12/11 `Dxt1Enc.cs`, `DataDownload.cs`).

What unpasm keeps is exactly what `Code\tools\fresh_unpasm.sh` runs (textures; meshes --flat; worlds --recover;
assets cam csv fpr rdx wvb sfb gt fnt sma; assets mtx), as one job, plus the art options.

How the cuts were found: (1) the command switch and the simulator files removed by hand; (2) `work\prune.py`,
which removes methods whose name nothing else mentions; (3) `work\ilscan\` (IL reachability from `Main` over
the compiled exe), run until it reports no unreached method; (4) `work\undiag.py` / `undiag2.py` for the
diagnostic blocks behind environment variables. The edit scripts are `work\carve.py`, `edit2.py` - `edit4.py`.
On 12/11 the cut code went back in (`work\split\automerge.py`: the development file as the base, each shipping difference as an
`#if LMTOOLS` block), so the tables below now say what is only in lmtools.

## Whole files only in lmtools (`src\lmtools\`)

| File | What it was |
|---|---|
| `LightModel.cs`, `LightBake.cs` | the lightmap simulator: unpasm's own model of pasm's bake (`lmmodel`, `lmbake`, `lmloop`) |
| `LightFit.cs` | the fitter (`lmfit`, `lmapply`, `lmstore`, and the fit `worlds --recover` falls back to). Shared, in `core\Recovery.cs`: reading a data file (`LmRecovery.FromStore`), `DecompileWith`, the .aid sky lines, the lights-file parser |
| `LightRefine.cs` | `lmrefine`. Shared, in `core\Recovery.cs`: the lights-file writer (`Worlds\<world>\<world>_lights.txt`) |
| `LightLampScan.cs`, `LightSeeds.cs`, `LightSunEdge.cs`, `LightSections.cs`, `LightBlock.cs` | `lmlampscan`, `lmseeds`, `lmsunedge`, `lmsections`, `lmblock` |
| `LightMapView.cs` | `lmmap` (pictures of lightmaps) |
| `GeoMatch.cs` | `geomatch` (geometry shared between worlds) |
| `NormCmp.cs`, `ApeCompare.cs`, `WorldLoss.cs`, `PortalKinds.cs`, `TexSheet.cs` | `normcmp`, `apecompare` / `apecomparedir`, `wldloss`, `portalkinds`, `texsheet` |
| `LightBake.cs`, `LightBlock.cs`, `LightModel.cs` changes of 12/03 (the light-model merge) | the simulator and `lmdata`; `LightBlock.NoBlockFlags` is read only by `lmdata` |
| `Program.cs` | the development command switch (lmtools' `Main`). unpasm has its own (`src\unpasm\Program.cs`: `Main`, the prompts and the five steps); the three commands it needs are `src\unpasm\Textures.cs`, `Meshes.cs`, `Worlds.cs`. Its `apetris` edit is `core\ApeTris.cs` and its table loaders are `core\DataFiles.cs`, used by both |

## Commands only in lmtools (every one but the five steps)

`list`, `comparetga`, `raw`, `meshinfo`, `apeinfo`, `aperoundtrip`, `apegeo`, `worldinfo`, `lmsettings`, `lmbudget`,
`vrguess`, `wldloss`, `lmmodel`, `lmfit`, `lmblock`, `lmapply`, `lmrefine`, `lmlampscan`, `lmmap`, `texsheet`, `lmbake`,
`lmloop`, `lmstore`, `lmdata`, `vrcolors`, `normcmp`, `instkinds`, `meshcolors`, `lmlevels`, `apemtlflags`, `apewinding`,
`apeorder`, `apematchorder`, `lmbudgetsrc`, `apevborder`, `orderdiag`, `triat`, `turnlines`, `apevis`, `visportals`,
`posters`, `maskuse`, `portalkinds`, `lmsunedge`, `lmsections`, `geomatch`, `lmseeds`, `lmaudit`, `worldrgb`, `lmrgb`,
`apecolors`, `maxdump`, `apecompare`, `mstdiff`, `apecomparedir`, `texdiff`, `meshdiff`, `vbcompare`, `posemu`, `bonesfor`,
`posprobe`, `idxdups`, `sharedverts`, `normlen`, `bonemtx`, `vtx`, `trisat`, `tris`, `topng`, `vrcompare`, `apelights`,
`lmflags`, `vrdiff`, `lmplaceaudit`, `lmmasks`, `placements`, `masklist`, `aperetex`, `objlist`, `lmcompare`, `funccheck`,
`sections`, `stripinvert`, `stripcheck`, `tricompare`, `tridups`, `vbdiff`, `vbdups`, `mtldump`, `orphans`,
`animinfo`, `animdiff`, `animbuild`, `animplay`, `mathcheck`, `camplay`, `camcompile`, `smadis`, `smadec`, `smadiff`,
and fix8's diagnostics `mtlst`, `envdiff`, `mtlbox`, `normdump`, `worldenv`, `texstats` (never copied); `apereorder` (12/08, never copied).

`apetris` is an lmtools command; in unpasm its edit is kept whole (`ApeTris.Apply`, shared): 10,858 `#! apetris` lines in the data files (12/10)
use `-turn`, `-flip`, `-drop`, `-nolmblockbox`, `-vertrad`, `-split`, `-normalsup` (`-nolmblockcut` too, before).

## Options of the steps only in lmtools

| Option | lmtools (the development tool) | unpasm |
|---|---|---|
| `textures <name>...`, `meshes <name>...`, `worlds <world>...` | only those entries | always all |
| `textures --bumpnormals` | bump maps as their normal maps (before 11/18) | gone; height maps always |
| `textures --layout <tree>`, `worlds --max <folder>` | the art options | one option, `--art <folder>` (TGA tree = `<folder>\TGA` if there is one, else `<folder>`; every `.max` under it) |
| `meshes` without `--flat` | meshes grouped into `Worlds\<world>\`, `_Shared`, `meshes.txt` | gone: the layout places every `.ape` |
| `meshes`: deleting its own earlier `.ape` / `.aid` in the output | so a mesh was never in two folders | gone: unpasm deletes nothing in the output folder |
| `worlds` without `--recover`, `--refit` | no data file / fit anyway | data files always used; a world with no matching data file is written from the master alone, with a warning (the development tool fitted lights there with the simulator, for hours) |
| `textures`: retail's own lightmaps decoded into `LightMaps\` | as `fresh_unpasm.sh` did | not written (the 2003 pasm crashed on a whole build with them there, 12/02); `--retail-lightmaps` writes them to `<output>_retail_lightmaps`, outside the output |
| `--layoutcsv <file>`, `--nolayout` | another layout / the built-in folders | `Recovered Data\Tables\pasmlayout.csv`; since 12/11 `--layout blender` reads `Tables\blenderlayout.csv` instead, with `--layoutcsv`'s rules for the files it does not name (README) |
| `-skycap`, `-clearance`, `-skydetail`, `-floorbound`, `-tint`, `-satfloor`, `-vertsamples`, `-smallsamples`, `-forbid`, `-allow` | fitter options read for every command | gone with the fitter. The .aid's sky detail line is 1, as it was without `-skydetail`; data files carry their own `#! aid` lines over it |

## Environment variables

unpasm reads none (`PROCESSOR_IDENTIFIER` aside, printed by `--cpucheck`). lmtools reads every one of them as the development tool did
(the reads are behind `LMTOOLS`, or in `src\lmtools\`).

| Variable | lmtools (the development tool) | unpasm |
|---|---|---|
| `UNPASM_STORE` | folder of the data files | `Recovered Data\Worlds` (or `--data <folder>`) |
| `UNPASM_LMPASS`, `UNPASM_LMTEXEL`, `UNPASM_STANDINS`, `UNPASM_SMALL_INCLUDE` | other table / include paths | `Recovered Data\Tables\`, `Recovered Data\Script Includes\` |
| `UNPASM_MTX_EXACT`, `UNPASM_MTX_FUNCTIONAL` | force a kind of animation source | `--anims exact` / `--anims functional` |
| `UNPASM_CAM_INTEL` | cameras built with Intel's tables | gone; cameras for this PC's CPU, as when it was unset |
| `UNPASM_AMD` | start with this PC's own arithmetic | gone (the steps set it themselves, as before) |
| `UNPASM_ONLY` | only some assets | gone |
| `UNPASM_BUMPFEEDBACK` (12/11), `UNPASM_MTXTIMES` (12/11) | the bump fit's rounds through pasm's pipeline / each animation's build time into a file | 20 rounds / nothing |
| `UNPASM_KINDORDER`, `UNPASM_BREAKTIES`, `UNPASM_VRTESTS`, `UNPASM_TURNFOLD`, `UNPASM_TURNFOLD_OWN`, `UNPASM_ORDER_PLAIN`, `UNPASM_ORDER_FIX6`, `UNPASM_NOFOLD`, `UNPASM_NOORDER`, `UNPASM_NOFLIP`, `UNPASM_FLIPBUDGET`, `UNPASM_NOWINDINGFIX`, `UNPASM_NOVBSEED`, `UNPASM_BUMPSMOOTH`, `UNPASM_BUMPROUNDS`, `UNPASM_LOCAL`, `UNPASM_TRIKEY_OLD`, `UNPASM_VISFULL`, `UNPASM_BITS`, `UNPASM_NONORMAL`, `UNPASM_OLDSEARCH` | experiments | gone; the behaviour is the one with the variable unset (`#! vrtests` and `#! turnfold` in a data file still switch those two rules on) |
| `UNPASM_*DIAG` (COLL, FOLD, EXACT, ORDER, FLIP, ORPHAN, COLOR, CELL, WINDING, SIG, ORIENT, FIX, TRI, POS, FUNC), `UNPASM_CAMTRACE`, `UNPASM_CAMSTEER`, `UNPASM_LMDATA_DEBUG` | diagnostic printing | gone, with the code they printed from |
| `UNPASM_NOFIRSTUSE`, `UNPASM_FUBUDGET` (12/09) | meshes' triangle order without the first-use rule / another search budget for it | gone; the first-use rule with its default budget, as when unset |
| `UNPASM_U1TAG=0` (12/03) | ignore a data file's `#! u1tag` | gone; `#! u1tag` always applies |
| `UNPASM_FUDIAG` (12/09) | diagnostic printing | gone |
| `UNCUT_VALID3`, `UNCUT_CONSEC` (12/08, `Uncut.cs`) | stricter tests in `#! uncut v2` | gone; as unset |
| `UNPASM_ENVLEGACY` | fix8's switch back to the old base + env material rule | gone (it was kept until Gate A closed on the fix8 reference, 12/02) |

## Behind `#if LMTOOLS` in the shared files (`src\core\`)

(Names; overloads counted once.)

- `Anim.cs`: `AnimDecompile.Decompile` and its helpers `FrameTimes`, `_Find`, `_Interp`, `_KeySecs`, `_KeyVal`; `MtxFile.Read`
- `ApeVis.cs`: everything but the vis volume / cell reader `Volumes` (`SnapCells` needs it): `Portals`, `MaskUse`, `Posters`, `Run`, `_V`, class `Portal`
- `Assets.cs`: `_SmaDis`, `_SmaDec`, `_SmaDiff`, `_AmxDiffers`, `_AnimBuild`, `_MathCheck`, `_AnimPlay`, `_AnimDiff`, `_AnimInfo`, the playback detail printing (`_SmallIncludeFolder` is now `DataFiles.ScriptIncludes`, for both)
- `BumpHeight.cs`: `_Env`
- `Cam.cs`: `CamCommands` (`Play`, `CompileFolder`), `PasmCam.Compile`, `CompileFile`, `Compare`, `MatrixFor`, `NameOf`, `ReadSource`, `_Mag`, the trace and steer logs
- `Decompile.cs`: `VrGuessOf`, `StepFloat`, `ExactModelPos`
- `DecompileWorld.cs`: `_IsAutoPortalByPlace`
- `LightData.cs` (2193 -> 500 lines; 12/10: + `TagUnlitSlot`, `WriteBacks`, `OrderWind` / `_TakeWind`, 2,277 development lines -> 549): the `lmdata` command (`Run`) and every command beside it (`VrDiff`, `MeshColors`, `LmLevels`, `InstKinds`, `MtlFlags`, `Winding`, `Order`, `MatchOrder`, `BudgetSrc`, `VBOrder`, `OrderDiag`, `TriAt`, `TurnLines`, `TurnLinesCmd`), `BreakChartTies`, the order writer (`_OrderLines`, `_Fan`, `_FanOrder`, `_FanValue`, `_PasmNormal`, `_GroupAxis`, `_LayoutAxis`, `_LitKinds`), class `_Art`, `Line`, `_Match`, `_SameValues`, `_AidKeys`, `_FixKey`, `_Rgb`, `_RgbNear`, `_VertRadVerts`, `_PKey3`, `_F`. Kept: `ApplyAid`, `ApplyLightFixes`, `ApplyColors`, `ApplyOrder`, `SourceAreaMetric`, `SnapCells`, `TriKey(s)`
- `NvStrip.cs` (12/10): the first-use counters `FUSolved` / `FULeft` are kept (the order report that printed them is cut)
- `LightFit.cs` -> `Recovery.cs` (12/10; one copy for both since 12/11): the data-file lines `#! fold`, `#! nofold`, `#! orderwind`, `#! u1tag`, `#! backs`, `#! uncut...` are
  read as the development tool reads them; the fitter changes of 12/03 (`_Score`, `LmLight.Dedup`, `AmbientFloor`) are not taken
- `Uncut.cs` (12/10, `#! uncut`, the worker 1 prototype of 12/08): kept whole but for the two switches above; `LmUncut.ApplyFrom` (12/10)
  holds what the development tool's `Program.cs` did with the data file's `#! uncut...` lines; lmtools calls it too since 12/11. No shipped data file uses `#! uncut` today
- `MaxFile.cs`: `MaxChunks.Dump`, `_Printable`
- `NvStrip.cs`: `Generate`
- `OutLayout.cs`: `Init` (`--layoutcsv`, `--nolayout`), `Places`, `FoldersFor` (unpasm has `Load` instead)
- `PasmAnim.cs`: `OrientMatrix`; `PasmMath.cs`: `NativeRsqrt`, `NativeRcp`
- `SmallAmx.cs`: `IsAmx`, `DisassemblyText`; `SmallDecompile.cs`: `_IsNum( SNode )`, `SStmt.HasInit`
- `XbTex.cs`: `FormatName`

## Left in on purpose

- Fields the format readers fill and nothing reads (`XbMesh`, `XbWorld`, `XbAnim`, `AmxImage`, `Mst`, `ApeVis.Cell`...):
  they say what the file formats hold.
- The reports beside the output (`Worlds\<world>\<world>_recover.txt`, `_lights.txt`, `_vertrad.txt`, `_instlight.txt`,
  `_texel0.txt`, `MTX\_anims.txt`, `SMA\_scripts.txt`): the main pasm's local folder has them, and they tell a user what was done.

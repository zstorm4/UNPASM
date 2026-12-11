# What the shipping unpasm leaves out

The shipping tool (`src\`) is a trimmed copy of the development unpasm (`D:\unpasm-source\Code\unpasm`,
copied 12/01/2026 22:17, then fix8's `Decompile.cs` and `XbMesh.cs` taken at 22:30). The development tool is
untouched. 45 source files / 27,547 lines became 32 files / about 16,400 lines.

**Brought up to the development tool of 12/09 18:26 on 12/10** (see NOTES.md, 12/10): what the five steps reach of the changes to
`Decompile.cs`, `NvStrip.cs`, `LightData.cs`, `LightFit.cs` (the data-file reader), `Program.cs` (worlds --recover) and the new
`Uncut.cs`, by the same method (three-way merge of each changed file against the 12/01 copy, then `work\ilscan\` until no method is
unreached). Now 36 files / about 17,100 lines.

What stays is exactly what `Code\tools\fresh_unpasm.sh` runs (textures; meshes --flat; worlds --recover;
assets cam csv fpr rdx wvb sfb gt fnt sma; assets mtx), as one job, plus the art options.

How the cuts were found: (1) the command switch and the simulator files removed by hand; (2) `work\prune.py`,
which removes methods whose name nothing else mentions; (3) `work\ilscan\` (IL reachability from `Main` over
the compiled exe), run until it reports no unreached method; (4) `work\undiag.py` / `undiag2.py` for the
diagnostic blocks behind environment variables. The edit scripts are `work\carve.py`, `edit2.py` - `edit4.py`.

## Whole files removed

| File | What it was |
|---|---|
| `LightModel.cs`, `LightBake.cs` | the lightmap simulator: unpasm's own model of pasm's bake (`lmmodel`, `lmbake`, `lmloop`) |
| `LightFit.cs` | the fitter (`lmfit`, `lmapply`, `lmstore`, and the fit `worlds --recover` fell back to). Kept from it, in `Recovery.cs`: reading a data file (`LmRecovery.FromStore`), `DecompileWith`, the .aid sky lines, the lights-file parser |
| `LightRefine.cs` | `lmrefine`. Kept in `Recovery.cs`: the lights-file writer (`Worlds\<world>\<world>_lights.txt`) |
| `LightLampScan.cs`, `LightSeeds.cs`, `LightSunEdge.cs`, `LightSections.cs`, `LightBlock.cs` | `lmlampscan`, `lmseeds`, `lmsunedge`, `lmsections`, `lmblock` |
| `LightMapView.cs` | `lmmap` (pictures of lightmaps) |
| `GeoMatch.cs` | `geomatch` (geometry shared between worlds) |
| `NormCmp.cs`, `ApeCompare.cs`, `WorldLoss.cs`, `PortalKinds.cs`, `TexSheet.cs` | `normcmp`, `apecompare` / `apecomparedir`, `wldloss`, `portalkinds`, `texsheet` |
| `LightBake.cs`, `LightBlock.cs`, `LightModel.cs` changes of 12/03 (the light-model merge) | the simulator and `lmdata`; `LightBlock.NoBlockFlags` is read only by `lmdata` |
| `Program.cs` | replaced: the new one is `Main`, the prompts and the five steps. The three commands it held are now `Textures.cs`, `Meshes.cs`, `Worlds.cs`; its `apetris` is `ApeTris.cs` (data files replay it); its table loaders are `DataFiles.cs` |

## Commands removed (every one but the five steps)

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

`apetris` is no longer a command but is kept whole (`ApeTris.Run`): 10,858 `#! apetris` lines in the data files (12/10)
use `-turn`, `-flip`, `-drop`, `-nolmblockbox`, `-vertrad`, `-split`, `-normalsup` (`-nolmblockcut` too, before).

## Options removed from the kept steps

| Option | Was | Now |
|---|---|---|
| `textures <name>...`, `meshes <name>...`, `worlds <world>...` | only those entries | always all |
| `textures --bumpnormals` | bump maps as their normal maps (before 11/18) | gone; height maps always |
| `textures --layout <tree>`, `worlds --max <folder>` | the art options | one option, `--art <folder>` (TGA tree = `<folder>\TGA` if there is one, else `<folder>`; every `.max` under it) |
| `meshes` without `--flat` | meshes grouped into `Worlds\<world>\`, `_Shared`, `meshes.txt` | gone: the layout places every `.ape` |
| `meshes`: deleting its own earlier `.ape` / `.aid` in the output | so a mesh was never in two folders | gone: unpasm deletes nothing in the output folder |
| `worlds` without `--recover`, `--refit` | no data file / fit anyway | data files always used; a world with no matching data file is written from the master alone, with a warning (the development tool fitted lights there with the simulator, for hours) |
| `textures`: retail's own lightmaps decoded into `LightMaps\` | as `fresh_unpasm.sh` did | not written (the 2003 pasm crashed on a whole build with them there, 12/02); `--retail-lightmaps` writes them to `<output>_retail_lightmaps`, outside the output |
| `--layoutcsv <file>`, `--nolayout` | another layout / the built-in folders | gone: `Recovered Data\Tables\pasmlayout.csv` always |
| `-skycap`, `-clearance`, `-skydetail`, `-floorbound`, `-tint`, `-satfloor`, `-vertsamples`, `-smallsamples`, `-forbid`, `-allow` | fitter options read for every command | gone with the fitter. The .aid's sky detail line is 1, as it was without `-skydetail`; data files carry their own `#! aid` lines over it |

## Environment variables

None is read any more.

| Variable | Was | Now |
|---|---|---|
| `UNPASM_STORE` | folder of the data files | `Recovered Data\Worlds` (or `--data <folder>`) |
| `UNPASM_LMPASS`, `UNPASM_LMTEXEL`, `UNPASM_STANDINS`, `UNPASM_SMALL_INCLUDE` | other table / include paths | `Recovered Data\Tables\`, `Recovered Data\Script Includes\` |
| `UNPASM_MTX_EXACT`, `UNPASM_MTX_FUNCTIONAL` | force a kind of animation source | `--anims exact` / `--anims functional` |
| `UNPASM_CAM_INTEL` | cameras built with Intel's tables | gone; cameras for this PC's CPU, as when it was unset |
| `UNPASM_AMD` | start with this PC's own arithmetic | gone (the steps set it themselves, as before) |
| `UNPASM_ONLY` | only some assets | gone |
| `UNPASM_KINDORDER`, `UNPASM_BREAKTIES`, `UNPASM_VRTESTS`, `UNPASM_TURNFOLD`, `UNPASM_TURNFOLD_OWN`, `UNPASM_ORDER_PLAIN`, `UNPASM_ORDER_FIX6`, `UNPASM_NOFOLD`, `UNPASM_NOORDER`, `UNPASM_NOFLIP`, `UNPASM_FLIPBUDGET`, `UNPASM_NOWINDINGFIX`, `UNPASM_NOVBSEED`, `UNPASM_BUMPSMOOTH`, `UNPASM_BUMPROUNDS`, `UNPASM_LOCAL`, `UNPASM_TRIKEY_OLD`, `UNPASM_VISFULL`, `UNPASM_BITS`, `UNPASM_NONORMAL`, `UNPASM_OLDSEARCH` | experiments | gone; the behaviour is the one with the variable unset (`#! vrtests` and `#! turnfold` in a data file still switch those two rules on) |
| `UNPASM_*DIAG` (COLL, FOLD, EXACT, ORDER, FLIP, ORPHAN, COLOR, CELL, WINDING, SIG, ORIENT, FIX, TRI, POS, FUNC), `UNPASM_CAMTRACE`, `UNPASM_CAMSTEER`, `UNPASM_LMDATA_DEBUG` | diagnostic printing | gone, with the code they printed from |
| `UNPASM_NOFIRSTUSE`, `UNPASM_FUBUDGET` (12/09) | meshes' triangle order without the first-use rule / another search budget for it | gone; the first-use rule with its default budget, as when unset |
| `UNPASM_U1TAG=0` (12/03) | ignore a data file's `#! u1tag` | gone; `#! u1tag` always applies |
| `UNPASM_FUDIAG` (12/09) | diagnostic printing | gone |
| `UNCUT_VALID3`, `UNCUT_CONSEC` (12/08, `Uncut.cs`) | stricter tests in `#! uncut v2` | gone; as unset |
| `UNPASM_ENVLEGACY` | fix8's switch back to the old base + env material rule | gone (it was kept until Gate A closed on the fix8 reference, 12/02) |

## Functions removed from kept files

(Names; overloads counted once.)

- `Anim.cs`: `AnimDecompile.Decompile` and its helpers `FrameTimes`, `_Find`, `_Interp`, `_KeySecs`, `_KeyVal`; `MtxFile.Read`
- `ApeVis.cs`: everything but the vis volume / cell reader `Volumes` (`SnapCells` needs it): `Portals`, `MaskUse`, `Posters`, `Run`, `_V`, class `Portal`
- `Assets.cs`: `_SmaDis`, `_SmaDec`, `_SmaDiff`, `_AmxDiffers`, `_AnimBuild`, `_MathCheck`, `_AnimPlay`, `_AnimDiff`, `_AnimInfo`, `_SmallIncludeFolder`, the playback detail printing
- `BumpHeight.cs`: `_Env`
- `Cam.cs`: `CamCommands` (`Play`, `CompileFolder`), `PasmCam.Compile`, `CompileFile`, `Compare`, `MatrixFor`, `NameOf`, `ReadSource`, `_Mag`, the trace and steer logs
- `Decompile.cs`: `VrGuessOf`, `StepFloat`, `ExactModelPos`
- `DecompileWorld.cs`: `_IsAutoPortalByPlace`
- `LightData.cs` (2193 -> 500 lines; 12/10: + `TagUnlitSlot`, `WriteBacks`, `OrderWind` / `_TakeWind`, 2,277 development lines -> 549): the `lmdata` command (`Run`) and every command beside it (`VrDiff`, `MeshColors`, `LmLevels`, `InstKinds`, `MtlFlags`, `Winding`, `Order`, `MatchOrder`, `BudgetSrc`, `VBOrder`, `OrderDiag`, `TriAt`, `TurnLines`, `TurnLinesCmd`), `BreakChartTies`, the order writer (`_OrderLines`, `_Fan`, `_FanOrder`, `_FanValue`, `_PasmNormal`, `_GroupAxis`, `_LayoutAxis`, `_LitKinds`), class `_Art`, `Line`, `_Match`, `_SameValues`, `_AidKeys`, `_FixKey`, `_Rgb`, `_RgbNear`, `_VertRadVerts`, `_PKey3`, `_F`. Kept: `ApplyAid`, `ApplyLightFixes`, `ApplyColors`, `ApplyOrder`, `SourceAreaMetric`, `SnapCells`, `TriKey(s)`
- `NvStrip.cs` (12/10): the first-use counters `FUSolved` / `FULeft` are kept (the order report that printed them is cut)
- `LightFit.cs` -> `Recovery.cs` (12/10): the data-file lines `#! fold`, `#! nofold`, `#! orderwind`, `#! u1tag`, `#! backs`, `#! uncut...` are
  read as the development tool reads them; the fitter changes of 12/03 (`_Score`, `LmLight.Dedup`, `AmbientFloor`) are not taken
- `Uncut.cs` (12/10, `#! uncut`, the worker 1 prototype of 12/08): kept whole but for the two switches above; `LmUncut.ApplyFrom` is new and
  holds what the development tool's `Program.cs` did with the data file's `#! uncut...` lines. No shipped data file uses `#! uncut` today
- `MaxFile.cs`: `MaxChunks.Dump`, `_Printable`
- `NvStrip.cs`: `Generate`
- `OutLayout.cs`: `Init` (now `Load`), `Places`, `FoldersFor`
- `PasmAnim.cs`: `OrientMatrix`; `PasmMath.cs`: `NativeRsqrt`, `NativeRcp`
- `SmallAmx.cs`: `IsAmx`, `DisassemblyText`; `SmallDecompile.cs`: `_IsNum( SNode )`, `SStmt.HasInit`
- `XbTex.cs`: `FormatName`

## Left in on purpose

- Fields the format readers fill and nothing reads (`XbMesh`, `XbWorld`, `XbAnim`, `AmxImage`, `Mst`, `ApeVis.Cell`...):
  they say what the file formats hold.
- The reports beside the output (`Worlds\<world>\<world>_recover.txt`, `_lights.txt`, `_vertrad.txt`, `_instlight.txt`,
  `_texel0.txt`, `MTX\_anims.txt`, `SMA\_scripts.txt`): the main pasm's local folder has them, and they tell a user what was done.

# Logic both programs still have a copy of

unpasm (`core\` + `unpasm\`) and lmtools (`core\` + `lmtools\`, `LMTOOLS`) share one copy of everything in `core\`. Made one
copy on 12/11: the data-file reader (`core\Recovery.cs`: `LmRecovery` and `LightsFile`, which were in the development `LightFit.cs`
and `LightRefine.cs`), the apetris edit (`core\ApeTris.cs`, which was `Program.ApeTris`), the table loaders and data paths
(`core\DataFiles.cs`, which were `Program._LmPass`, `_LmTexel`, `_StandIns`, `LmRecovery.StoreDir` and
`AssetCommands._SmallIncludeFolder`) and the `#! uncut` setup (`LmUncut.ApplyFrom`, inline in the development `_Worlds`).

What is still there twice, and why:

| unpasm | lmtools | Why both |
|---|---|---|
| `unpasm\Textures.cs` (`Textures.Run`) | `lmtools\Program.cs` `_Textures`, `_LayoutOf` | The outputs differ on purpose. lmtools writes retail's decoded lightmaps into `LightMaps\` (unpasm writes them only with `--retail-lightmaps`, outside the output: they crashed pasm, 12/02), takes texture names, `--bumpnormals` and `--layout <art tree>`; unpasm has `--art` with its lightmapper warnings (`LmSearches`, `Program.ArtWarn`) and the step's progress and summary. About 70% of the code is common. |
| `unpasm\Meshes.cs` (`Meshes.Run`, `Child`) | `lmtools\Program.cs` `_Meshes` and its `--jobs` / `--child` code | lmtools groups meshes by world without `--flat` (`Worlds\<world>\`, `_Shared`, `meshes.txt`), takes mesh names and deletes its own earlier output; unpasm always writes flat, deletes nothing, and starts its processes with `--meshes-child` (data folder passed on). About 70% common. |
| `unpasm\Worlds.cs` (`Worlds.Run`) | `lmtools\Program.cs` `_Worlds` | lmtools fits lights with the simulator where no data file matches (`LmRecovery.Run`, hours), and has `--refit`, world names, `--max` and the no-`--recover` path; unpasm writes such a world from the master alone with a warning and reports the art warnings. About 90% common (the data-file steps themselves are shared: `LmRecovery`, `LmData`, `ApeTris`, `LmUncut`). |

Each could become one function with options for the other's differences; both programs' outputs would then have to be shown
unchanged again (as on 12/11: `NOTES.md`). Not done in the split, which changed no output.

Inside lmtools (as the development tool had them, not a split issue): the ambient *onlylm light is built in three places
(`LmRecovery._Ambient`, `LmRecovery.Run`, `LmApply.Run`).

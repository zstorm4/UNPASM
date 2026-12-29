# tools/lab: the agents' lab and simulator code

Author: Claude (the agents named below), gathered 12/25/2026 from `Output\meshwork`.

Working code that was in no commit: experiments, fitters, checks and earlier states of source files. It is kept so that nothing is lost,
**not as finished tools**. `src\build.ps1` does not build any of it, and nothing unpasm or lmtools writes depends on it.

- Paths inside the files are those of the PC it was written on (`D:\unpasm-source\...`), often of one world or one worker.
- Many scripts were used once: `editNN.py` / `eNN.py` / `fixN.py` change a source file as it stood that day, `*_part.cs` are parts pasted into one.
- They read a master file, compiled worlds or pasm's own files, which are **not** here and must be supplied by whoever runs them.
- Files taken from whole source copies are only the ones unlike every commit; each README names the commit the copy was based on.
- In the C# headers the author's old names ("3DS port", "unpasm") were written as Claude, as in b0f8973. Nothing else was changed.

| Folder | What |
|---|---|
| `l1`, `l6`, `lc` | simulators of pasm's lightmap bake, with lamp and sky fitters |
| `siminputs` | the small tools that make those simulators' inputs |
| `w7` | the fitter that finds triangle orders: lists, charts and averages together |
| `w1`, `w3`, `w4`, `w5`, `a3w` | the world byte-match agents' scripts and earlier sources |
| `a1`, `a2c`, `a3`, `a4`, `a8`, `a8m_srcp`, `a8w_final`, `t14` | the mesh agents' |
| `root` | the mesh work's shared scripts and earlier sources |
| `seamorder2` | the scripts around `lmtools seamorder2`: an order of a world's triangles that settles shared texels (its README has the limits) |
| `dbgrun`, `scratch` | small Windows and arithmetic tests |

**Left out:** pasm's own source (the simulators need `Hemisphere.h` from it) and NVIDIA's `nvDXTlib.lib`; masters, compiled files, art and tables
made from them; programs; and scripts with places, normals, matrices or index lists of a world or mesh typed into them.

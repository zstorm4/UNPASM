# lc: the campaign lightmap simulator and the see-through alpha scan (agent LC)

Author: Claude. Gathered 12/25/2026; see `..\README.md`.

Recomputes a campaign world's lightmap pages as the 2003 pasm bakes them; unlike pasm's own pages on about 0.01-0.03% of texels in the two worlds compared
directly (LC's figure). `mw.sh <world>` prepares and runs a world, then scans every see-through texture for the alpha that brings its pages to
retail's. pasm stays the judge.

- `cs\sim11k.cs`: the simulator; `kdop.cs`: pasm's box tree, rewritten; `rt.cs`: the simulator's floats into finished pages, compared with pasm's or
  retail's. Build: `bash mk.sh sim11k.exe`; `csc -platform:x86 -unsafe -optimize -out:rt.exe cs\rt.cs cs\dxt.cs` (`dxt.cs`: `..\l1\cs`).
- Needed to run: `mk prepw sim1 sim1m mw mw2 mscan screens full` (.sh), `walkcut objlist geocmp retpages livebad lmdiff tgav amb mgen near mrange mtable
  applyalpha left` (.py), the tools in `..\siminputs`, and pasm's `Hemisphere.h` and `nvDXTlib.lib` (not here).
- The rest: bakes and scoring, checks of a source against another, single experiments. `permt.py`'s shuf and inst modes do not work; `matcmp.py`,
  `mtlcmp.py` and `rawtex.py` are early versions. The `art*.py` scripts read the art to compare and take nothing from it.

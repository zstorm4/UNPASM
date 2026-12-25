# l6: lightmap simulator with a fitter through pasm's DXT3 encoder (agent L6)

Author: Claude. Gathered 12/25/2026; see `..\README.md`.

Exact simulator of pasm's lightmap and vertex-lighting bake for one world, with lamp fitters on top: a joint least-squares fit, a search scored through
pasm's own DXT3 encoder, and a scan for missing lamps. On we06 it matches pasm's own bake on all but 60 of 20,480 compressed blocks (L6's figure).
Prepare the inputs with `prep.sh` and `pc.py`, build with `cs/mk.sh`, then run `gn.sh` or `ux.sh` on a lamp file.

- `cs\sim10b.cs`: the base (Work5's, with exact object corners from L1's `simj.cs`, a contribution cut-off, the zero-area guard); `l6.inc` lamps, clamp,
  grow, blur, floor and the modes; `gn.inc` the joint least squares; `ux.inc` the search through the encoder; `twr.cs` an object's lightmap corners.
- `mk.sh` joins them into one file and builds two programs: x64, and x86 for the encoder. It also needs `dxt.cs` (`..\l1\cs\dxt.cs`), `IntelSse.cs`
  (`src\core`), `nvDXTlib.lib` and `Hemisphere.h` (pasm's, not here).
- `ux.inc` and `l6.inc` are the versions of we06's hand-in 3 (12/25); L6's work on we06 went on after it. Paths are we06's.
- `*tn.sh`: the same runs with the signs left out of the bake; `*tL.sh`, `evL.sh`: with the corrected triangle order. `own.py`: texels whose owner changes with
  the triangle order; `skyray.py`: what blocks each sky direction (reads `Hemisphere.h`).

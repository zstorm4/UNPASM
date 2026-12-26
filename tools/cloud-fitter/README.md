# Cloud light fitter: tuning scripts

Scripts the cloud light fitter used to tune multiplayer lightmap data files against retail, with pasm itself (under Wine on Linux) doing the bakes. They drive `lmtools` from this repo. Paths are the ones on the cloud machine (`/home/user/...`); change them for another setup. pasm itself, its source and any retail files are not included.

## Scoring
- `tune/lmv_score.py <bake>.lmv` - the by-triangle score: retail's lightmap and ours sampled bilinearly at 4 points of every lightmapped triangle; mean of the R, G, B RMS (0-255). The `.lmv` comes from `lmtools lmcompare <retail mst> <our mst> <world> -export <dir>`.

## Simulating pasm on our own layout
- `lmtools lmbake <our bake's mst> <world> <lights> -source <built .wld> -ldump <out>` with `PASMRASTER=1` samples at pasm's own texels (every texel a triangle touches, centre on its plane, first triangle owns it). Each light's contribution per texel goes in the `-ldump` file.
- `tune/gen2.py <lights> <out>` adds perturbed copies of each light (`q<j>_<param>`) so one `lmbake -ldump` gives finite differences for strength, position, radius, cone and direction.
- `tune/pipe.py` - pasm's lightmap post-process after the bake: grow into empty texels 9 times, 3x3 blur over filled texels (truncating), floor 20.
- `tune/iter.sh <round> <variant> <tag>` - runs those two steps for one bake.

## Scoring a change through pasm's own compressor
pasm compresses lightmaps to DXT3, and small input changes win or lose whole blocks. So candidate lightmaps are compressed by pasm itself:
- `tune/oracle.py` writes up to 4 sets of 4 lightmap TGAs into 16 slot textures (`Local/LightMaps/zzoracle/zz{a-d}{0016..0046}.tga`, each with an `.aid`: `generate_mips = 0`, `xb_tex_format = dxt3`), selects them in pasm (`pasm-wine/zzsel.sh`) and compiles only them, then reads the DXT3 back with `lmtools dxtraw <mst> <name.tga> <out>`. Output is byte-identical to a full bake's.
- `tune/tuner8.py <ldump> <lights> <bake dir> <out> [step]` - per-light strength search: lights are packed into groups whose footprints don't share DXT blocks, each group is tried at +-step through the compressor, and each light keeps the sign that lowers the error on its own footprint.
- `tune/tuner9.py` - the same for one colour channel (`CH=0/1/2`). Colours stay normalised (largest component 1, the rest folded into intensity).
- `tune/apply.py` applies a `.rep` of changes to a lights file.
- `tune/pick.py` applies the best N fitted-lamp changes of a search to the latest data file, skipping retail's lamps and lamps that reach texels at pasm's brightness cap.

Lessons: take only the top 25-40 changes by gain (all of them scored worse each time). Keep retail's own lamps out of the search: their in-game light on placed objects (not in the lightmaps) can go wrong. Build each candidate from the latest data file and commit only the lines it changes. A channel search does not model pasm's brightness cap (a colour longer than 2 is scaled to length 2), so raising red near capped texels lowers blue there; skip lights whose footprint reaches capped texels.

## Exact solver (exact/)
`exact/` models pasm's whole bake to the byte and solves lamps against retail's pages. It made we08's four pages equal. See `exact/README.md`.

## Driving pasm under Wine (pasm-wine/)
xdotool scripts for a 1280x1000 Wine desktop on display :5; the click positions are for that layout.
- `runround4.sh <round> <variants...>` (env `W`, `WD`): for each built variant, `prep3.sh` clears the world's old lightmaps, VIS and master, copies the `.wld`/`.aid` in, rescans (`waitscan.sh`) and selects the world (`select3.sh`, checked by `selcheck.py`); then compiles and `finish2.sh` saves the master, pasm's uncompressed TGAs, the `.lmv` and the score.

## Local lamp refit with the simulator (tune/lampfit-we02/)
we02's west tunnel doorway: a cluster of tiny fitted lamps sat on the arch's fixture faces and gave hot spots of both signs. The fit (pasm bake + simulated change on our own layout, PASMRASTER=1, `-samples 1000000`) softened 14 lamps: 3.901 -> 3.785 by triangle, all texels 3.182 -> 3.162, vertex-lit 2.2465 -> 2.0276, placed objects unchanged (data c50b0fe). Graded on all four measures; vertex samples checked in the fit so vertex-lit surfaces don't get worse.

## Whole-level refit with the fixed simulator (tune/levelfit/)
One simulator run (PASMRASTER=1, -bounce, -samples 1000000, UNPASM_LOCAL=pasm's Local) holds every lamp plus moved/scaled copies for derivatives; a linear model through pasm's grow and blur (saturated texels get zero derivative, the shot scaled by the shooter's radiance) is solved by bounded least squares on by-triangle, texel and vertex-lit rows, re-linearised each round with half-step moves. Lamps that reach placed objects are frozen; the shooter is held so the shot stays on its texel. we02: 145 lamps, 3.746 -> 3.180 by triangle (forecast 3.234), all texels 3.107 -> 2.723, vertex-lit 2.027 -> 1.505, objects 1.423 -> 1.360 (data 9bf39ad).

Second round (tune/levelfit2/): central differences for lamps near a surface plane, exact per-lamp selection from simulated variants, L1 weights for vertex-lit. we02 3.180 -> 2.880 (forecast 2.900), all texels 2.522, vertex-lit 1.360, objects unchanged (data 4e08fca).

Third round (tune/levelfit3/, kopt.py): per lamp, exactly simulated variants (moves of +-0.5/1/2 steps on one axis, radius x0.8-1.25) each with its best per-channel strength. we02 on its completed layout: 2.717 -> 2.657 (forecast 2.668), all texels 2.367, vertex-lit 1.287, objects unchanged (data 916478d).

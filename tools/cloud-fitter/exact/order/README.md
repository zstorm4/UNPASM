# Triangle order: the last bytes of a world's lightmaps

Our recovered sources have retail's triangles, but not always in the designers' order. pasm's lightmapper reads the order in four ways:

1. **Who owns a texel.** Where two triangles of a chart touch one texel, the first in the source's order lights it.
2. **Who is a neighbour.** A triangle never shades its neighbours. Where three or more triangles meet in an edge, order decides which pair that is, so a whole beam gets in or stays out.
3. **The page layout.** Charts are numbered by their first triangle and packed in that order. Breaking it scrambles whole pages, unless the boxes land in the same places anyway.
4. **The ray tree.** It is cut at the mean of the middles of all the triangles pasm has in its list, so a ray that runs exactly along an edge can pass or not. What is in the list counts too, see below.

The compiled mesh must not change, so an order also has to leave every compiled list as retail's.

we04 (Dec 29): 785 bytes off, 29 in a pasm bake with order alone and no light touched. we05: its last 34.

## Use
Solver folder `sim/` as in `../README.md`. Build each file with `g++ -O2 -ffp-contract=off -pthread -o <x> <x>.cpp` beside `bake.h` and `model.h` from `..`. The solver should first agree with your control bake.

- `ownfast <scene> <lights> <aid> <ret>`: pairs that would do better the other way round (rule 1), ten seconds.
- `ords ...`: rules 1 and 2 together, by moving source triangles (from the we07 fitter; `ords-setup.sh`, `srcmap.py`). It does not look at the compiled lists.
- `lmtools ordsolve` with `GREEDY=1` (in `../scene/OrderTools.cs`): the nearest order of a source material that meets all the pairs AND keeps every compiled list and the chart order. It places one triangle at a time, and every rule is only ever freed by placing one, so when it says "stuck" there is no such order, and it prints which rules block it. `NOLAY=1` drops the chart order: worth a try when only that blocks it, then check that the pages still match (box places can stay the same).
- `round.sh <from> <to>`: all of it in one go. `putord.py` writes the order into the data file's `#! walk tris` lines.

## When a few blocks are left
- `need`: which texel of a wrong block is off, and what colour it should have.
- `rays`: which light or sky ray, seen or not, gives that colour. `stop`: what stands in each ray's way. `miss`: rays that pass an edge by a hair.
- `alts1`: what a texel would be under every triangle that covers it. `turn`: the same for other start corners. `treeq`: which rays depend on how the ray tree is cut.
- A faint sky level just over a whole number behind a see-through texture usually means its opacity is one or more steps off (we04: tebc_eye02).

## A ray that slips by an edge, and `#! clear volNN` lines
A world material that casts no shadow can be so in two ways: `*nolmblock` (0x40) keeps it in pasm's triangle list and only lets rays through, `*nolmuse` (0x20) keeps it out of the list, which moves the ray tree's cuts. Our data files say 0x40 (`#! clear volNN:MMM`), and the pages mostly can't tell them apart. If one last block hangs on a ray that passes an edge by a hair, try 0x20: `hypm` tells whether the ray slips by without a source material, `slip` and `leafq` show which box turns it away. The flags are the second number, in hex, of the material's `#! walk kind <segment>.<material>` line (44 to 24), no code change needed. `lmscene` leaves such a material out of the scene by itself.
- `colscan`: a page's bytes with one colour of a lamp changed by a hair, for a texel on the last bit under a whole number.

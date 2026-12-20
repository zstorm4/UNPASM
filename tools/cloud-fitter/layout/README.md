# Lightmap layout search (we06, Dec 20)

pasm places each triangle in the lightmaps from the triangle order (`#! order` lines) and the two-sided backs (`#! backs` lines) of the data file. Triangles off retail's texels lose the shared-compressor block matches, so for we06 about 27% of the error sat on volume 2 and 3 triangles off place. These scripts search those lines, checked against retail's texels with `lmtools lmpack <wld> -check <retail mst> <world>` (exact against pasm's bakes since e881b81).

- `a8/`: first pass. `rep.py` is a Python copy of lmpack's neighbour and chart rules; `est.py` estimates a score from per-triangle placement (it overstates gains: it said 2.856 for a candidate that baked 2.889); `bsearch.py`/`bs24.py` search back groupings; `greedy3.py` moves one triangle or block at a time, checking each with lmpack.
- `a9/`: `fsim.py` is a whole packer in Python over per-material front orders and back lists (matches lmpack on volumes 2-4 in about 0.3 s); `rseq.py`/`rorder.py` recover retail's chart order by replaying the skyline packer; `search3.py`/`search4.py`/`greedy.py` search orders and backs together (fronts and backs have to move together to rebuild retail's charts); `writer.py` writes the lines; `est2.py` is a stricter estimate (a triangle that leaves its place never counts as better).

Result: volume 2 materials 23-27 and volume 3 materials 43-45 reordered, 3791 -> 3879 of 4398 at retail's texels, lightmap score 2.872 -> 2.834 (data commit 370d2a2). Paths inside are the cloud machine's. Bake every candidate: the estimates rank, they don't predict.

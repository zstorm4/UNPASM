# lmtools seamorder2: an order of the world's own triangles that settles shared texels

Where two triangles of a chart cover the same texel, pasm gives it to the earlier one, so the order of a world's triangles (its
data file's `#! walk tris` lines) shows in the lightmaps. `seamorder2` searches for an order that turns the wrong pairs round and
keeps everything the compiled world shows of the order: display lists, vertex order, collision packets, chart links, charts and
the materials' average positions. By L14c, 12/29/26 (`src\lmtools\SeamOrder2.cs`, on `WalkJoinC.Contexts`).

    lmtools seamorder2 <mst> <data folder> <world> <wishes> <must pairs> <out order> <seconds> <seed>      (UNPASM_LOCAL=-)

1. The pairs: the light simulator's `seam` mode on the world's lamps (`SEAM=1 KEEP=1 <sim> seam <lamps> 1`): `seam a b` = to turn round,
   `keep a b` = right as it is.
2. `wm.py <that list> <data folder> <tag>` writes the wishes and the must pairs, in the source's triangle numbers.
3. `seamorder2` as above. It prints the wishes retail's own data forbids ("forbidden", with the reason): those are false pairs.
4. `put.py <order> <data folder> <out data file>` puts the order into the data file.

The scripts are as they ran on we14, but for `ordr.py`'s list of free pairs (`ordr.py` and the others name its files and folders): change the names for another world.

## What pasm has confirmed

| World | Bakes | Result |
|---|---|---|
| we14 | 3 | matches retail under the masks, volume keys as retail's |
| we02 (626 triangles moved) | 2 | matches retail under the masks |

None of its orders has been rejected by pasm so far.

## Limits: every order still needs a pasm bake

- **A bake is required for each order.** The model of the material averages is not a guarantee, so an order that passes here can still
  compile to a world unlike retail's. `sb.sh` (L5's) is the short check: a bake with the lights left out, about 2 minutes, that
  compares the structure alone. The lit bake comes after it.
- Kinds 11, 12 and 36 are untested.
- The averages of volumes are not asked, only the materials'. Two kinds that share a material are asked one at a time.
- Between two saved orders the search may pass through one that breaks an average; only orders with every average right are saved.

# World and lightmap byte checks

The checks the PC session uses to judge a rebuilt master against retail (`retailxbox.mst`). Python 3, standard library only.
Verified 12/25/26 on the live master after install round 11: the same verdicts and byte counts as the recorded scores for all
58 worlds (57 matched; we02 still open).

| File | What it does |
|---|---|
| `wmasked.py` | Each compiled world (`.wld` entry) against retail, piece by piece, with pasm's uninitialised-memory bytes and the colours pasm's bake computes masked. A world is matched when every piece is EXACT, MEM or LIT. The mask is defined, with its sources in pasm's code, in the comment at the top. |
| `wsplit.py` | Helper for `wmasked.py`: cuts every world into its volume meshes for `lmtools secdump`. |
| `vkind.tsv` | Who made each world vertex's colour, from retail (`lmtools vertkinds`): `V` = pasm's vertex radiosity (red, green and blue masked), `L` lightmapped, `P` painted, `A` additive, `N` used by no triangle (all scored). |
| `lmbytes.py` | Each world's lightmap pages (`NNN<world minus its first 3 characters>.tga` entries) against retail's, raw bytes, **no mask**: pages byte-equal and bytes off. |

## Use

`wmasked.py` reads raw `.wld` entries from `..\..\allbytes\<tag>` (two folders above the script) and needs retail's in
`..\..\allbytes\ret`:

1. Put the four files in a folder two levels below a working folder, e.g. `work\checks\wm\`.
2. Retail's entries: copy `retailxbox.mst` to `ret.mst` and run `py -I wmasked.py ret.mst` once (it extracts into `allbytes\ret`).
3. Set `WMASKED_LMTOOLS` to an lmtools.exe built from this repository (`secdump`), then `py -I wmasked.py <copy of your master>.mst [world...] [-v]`.
   Never point it at a master pasm may be writing. Output: `w_<tag>.tsv`, `w_<tag>_pieces.tsv`, `w_<tag>_fields.tsv`.
4. Lightmaps: `py -I lmbytes.py <retail mst> <your master copy>`.

For lighting work: a candidate must keep its world matched in `wmasked.py` (only lights, lightmaps and the masked colours may move);
the lightmap pages are the byte target, judged by `lmbytes.py` with no mask.

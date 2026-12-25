# we05multi05: a designers' set for the fill lights (cloud fitter 1, agent C, Dec 25)

Work folder: /home/user/work/we05m/agentC (nothing written anywhere else). No pasm run, no Wine, no bakes, no commits,
no pushes, no installs. CPU checked at the start: GenuineIntel, Intel Xeon 2.30 GHz.

## Setup
- agentB's solver copied to `sim/` (with scene.bin, base/, ret/, rawtga/, pasm/ and its python tools), paths changed from
  agentB to agentC, all binaries rebuilt (`g++ -O2 -ffp-contract=off -pthread`). agentB's files were not changed. The only
  thing used from agentB's folder is its lab lmtools binary (`lmscene`, read-only, run to export a built .wld's lights).
- Baseline reproduced: the current file's lights (agentB cand3 = commit 083d696) forecast **78,232** whole-page (pasm's r3-b:
  78,213), 78,223 AllBlocks (`cnt`).
- New helpers: `scripts/lights.py` (every world's light lines), `scripts/mod.py` (variants + batch scoring),
  `scripts/show.py`, `scripts/objdiff.py` (per placed object vertex error, two lists), `vfull.sh` (uncapped vertex-lit and
  placed-object sums). `mkall.sh` builds a candidate exactly as the task says and runs every check.

## 1. Search for a designers' set
- **Geometry:** `lmtools geomatch` of we05 against every campaign world: only Research 4 shares real geometry (43.6%, identity
  transform) and Research 3 shares one repeated 138-triangle prop. The other 56% of we05 is its own, so its fill lights cannot be
  copied from any world by position.
- **Where the fills are:** they float in open space (no surface within 40 units horizontally between y -180 and -45); floors at
  y -215/-200/-190, ceiling around y -60..-20. No fixture or placed mesh near them (agentB found the same). So they are
  designer-placed fill omnis, not fixture lamps.
- **Colour search** over all 59 data files for warm-white omnis: the closest designers' colours are
  `TowerInterior*o` in wecdsneak01 **(1, 0.976470649, 0.7803922) = 255/249/199**, r50 i1 (stacked pairs 28.3 apart in y),
  Comm 1's `FirstHall`/`Omni01` 243/241/195, GuardHutInterio 247/244/198.
- **Result: the fill set's colour is exactly 255/249/199.** With the nine big fills (lmfit011, 012, 019, 024, 031, 075, 076, 077,
  096) pinned to one colour and refit (place + strength), the whole world forecast went 78,223 -> 77,725, while the same refit
  with their own colours gave only 78,027 (control). A colour grid around it is sharp in green: g 248 / 249 / 250 = 78,043 /
  77,725 / 77,781. Re-checked at the end on the final list (14 lights in the set): g 248/249/250 at b 199 = 73,877 / **73,236** /
  73,536, and b 197/198/199/200/201 at g 249 = 73,295 / 73,256 / **73,236** / 73,305 / 73,396. The minimum is exactly
  TowerInterior's colour, in both channels.
- **Set membership (final):** lmfit011, 012, 024, 031, 032, 033, 075, 076, 077, 092, 096, 102, 105, lmpipe3 (pinned one at a time,
  kept where the whole world improved after a refit; lmpipe1, lmpipe2 and lmfit103 were worse pinned). lmfit019 also scores better on bytes
  with the set colour (and r50 i6), but it then lights the two east pipes (gowrpipe_02 #12/#13, at
  (106.7,-180,-222) and (129,-180,-154)) wrongly: placed-object sum 8,410 -> 8,544. With the object weight raised (VW 1.5) it goes
  to colour 255/250/175, r53.3, i5.51 and the objects get better than the current file. So lmfit019 is left out of the set in
  every candidate, refit as its own light.
- **Height:** the set sits at y -133..-137 (lmfit031 -120, lmfit032 -146, lmfit033 -77 are the exceptions). One shared y (-135)
  for nine of them, refit x/z/strength: 76,702 against 76,598 free; not taken.
- **Strength/radius:** only radius x strength matters inside the range box (5.7 x radius for omnis), so round values can only be
  seen where the box edge cuts lit surfaces. The small set lights do show their radius: lmfit102 r20.6 -> r39.7 (-354 bytes),
  lmfit105 r13.6 -> r40-42, lmfit092 r52 -> r60, lmfit024 stays ~r37 x 2.1. Pinning round pairs then refitting places: r40 i1
  (lmfit105, -82), r60 i1 (lmfit092, -46), r50 i6 (lmfit019, -14), r65 (lmfit031, -30) helped; r40 i1 / i0.8 for lmfit102 and
  lmfit033, r40 i2 for lmfit024, r90 i0.6 for lmpipe3 and r25/r30 for lmfit032 were worse. No sharp minimum: the radii and
  strengths are not identified. The big ones as capped-radius lights (radius > 316.2 bakes as 500) with round strengths
  0.5/0.5/0.5/0.3/0.3/0.4: 78,320 after a place refit (worse than 76,598).
- **Pairs:** splitting a big fill into two (climb2, two lights, own places and strengths) gains 1-2% on its blocks and the two stay
  together: they are single lights.
- So: a designers' colour turned up (TowerInterior's 255/249/199), but no designers' layout or strengths. The places and powers
  are still fits.

## 2. Jump pads
- 0.94 x the compiled JumpPad Light colour at r80 stays best: r75 i1.0 (+33), i 0.9375 (+26), and the colour written out at
  i 1 (52/234/64, and +-1 in each channel) are all worse by 60-110 bytes. Untouched in every candidate.

## 3. Refitting in the new context
With the set colour fixed, the small spots and patch lights moved a lot (some 5-9 units) and the whole world dropped much more
than agentB's last passes did: c5 76,598 -> one pass over the 21 small lights 74,555 -> set pass 74,288 -> small pass 74,055 (c8).
Greedy removal (any light) found nothing to remove at c5 and at c8. Then lmfit019 was refit for the objects (VW 1.5; c8w1.5,
74,375) and two more full passes gave 73,494 (c11) and 73,237 (c12). Gains per pass at the end: -881, -257. Colours that the
solver had pushed above 1 (8 small lights) were written as colour/max and strength x max: identical scores.

## 4. Placed objects and vertex-lit
The object proxy (objn.csv, 0.95 reflectance) is what decided lmfit019 (above). `scripts/objdiff.py` shows the change per
object; in the candidates the east pipes are back to or better than the current file. Proxies (uncapped sum of |diff| over all
corners; corners off; capped sum) are in STATUS.md. These are my proxies, not the PC grader's four measures.

## 5. Not tried / next
- The set's strengths and places are free fits. A next step could fit the set as one designers' group (shared strength, radii
  free) jointly with evo, or look for the we05 set in an E3/beta build of the level if one exists.
- The spots (type 0, radius 1-6) are patches; none looks like a designers' light.
- Sky (horizon blue 62) and ambient were not touched.

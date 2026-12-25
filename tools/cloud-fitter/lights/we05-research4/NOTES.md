# we05multi05 vs Research 4 (wewrresrch4): lights analysis (agent A, Dec 25)

Work folder: /home/user/work/we05m/agentA (nothing written anywhere else). No pasm, no Wine, no bakes, no commits.

## 1. Transform

`lmtools geomatch retailxbox.mst we05multi05 wewrresrch4` (geomatch.txt):

    3614 triangles shared (43.6% of we05multi05's), area 834397 (41.5%); no turn, moved (0, 0, -0); 2183 votes
    in we05multi05: x -323..210, y -880..206, z -391..135
    lightmaps on 2647 triangles lit in both: RMS 20.3 / 26.7 / 23.5; means 34.8/44.4/42.4 here, 33.9/40.2/39.6 there

**The transform is the identity: scale 1, no rotation, no translation.** The shared part sits at the same
coordinates in both worlds. (The next candidates geomatch prints, 41 and 53 triangles, are repeated small props, not
the level.) So Research 4 lamps go into we05 unchanged, with no radius scaling.

Retail lightmaps in the shared region are NOT the same in the two worlds (RMS ~23): different lumel size
(we05 1.1/2.2 units, Research 4 2.9) and we05 is brighter in G/B (+4.2/+2.8 on average). So not every Research 4 lamp
carried over unchanged; the ones that did are identified below by exact position.

## 2. What the compiled worlds say

- `lmtools worldenv` (env_we05.txt, env_r4.txt):
  - **Both worlds' compiled ambient is (0.11765, 0.14902, 0.19216) x1.** In Research 4 that ambient is the one
    `#! light 3 0.117647067 0.149019614 0.192156881 or=0x20` turns into the lightmap ambient. we05's decompiled
    world has the same light (`ambient`, type 3, flags 0x0, apeinfo) but without 0x20, so the file's fitted
    `lmambient` (0.1100 0.152941176 0.188235294) gives the floor. pasm's floor = colour x 0.5 x I x 255, truncated:
    the fitted lmambient gives **14/19/24**, Research 4's exact colour gives **15/19/24**. Retail we05's placed-object
    vertex colours bottom out at ff0f1318 = **15/19/24** (we05multi05_instlight.txt), the same as Research 4's.
    The control bake (c0-a) has many more R=13 texels than retail after DXT3 (0035: 37,980 vs 2,044; 0045: 27,867
    vs 2,312; 0025: 20,139 vs 1,219) and fewer R=16 -- the signature of an R floor of 14 instead of 15
    (scripts/tgacmp.py on the decoded pages).
  - we05 keeps **no** lightmap lights in the compiled world (geomatch -lights on we05's source: 107 of 107 baked
    lights are the file's lightmap-only lines). Research 4 keeps 12 baked spots (flags 0x316): WorklightSpot x2
    at (177,-283,18)/(128,-283,39), spots1*lm01-09 + spots1red. we05 has none of them compiled, so they were
    removed or changed in we05 (two of them, spots1*lm08 at (-56,-257,-295) and lm09 at (-56,-258,50), lie over
    we05 geometry; the fitter has nothing there).
  - we05's dynamic lights (flags 0x400, not baked) show what the designers carried over: shaftLite*onlyd at
    (138.31,-185.87,-15.68) and (-55.74,-186.57,-354.52) and shaftLite.Dyn14/.Dyn are Research 4's own; a NEW
    shaftLite*onlyd at (-252.11,-185.87,-17.48) (not in Research 4); and 10 "JumpPad Light" omnis (r 80, colour
    55/255 249/255 68/255, I 1), we05's own. Research 4's ScaffoldLite.Dyn, hall1.Dyn* and WorklightSpot are not in we05.
  - pasm takes any radius over 316.2 as 500 (LmLight.FromApe). Research 4's shaftLites (439.8, 800.4, 502.6, 1055,
    351.8), WorklightSpots (5000) and ScaffoldLites (1319) all bake as radius 500. That is why the fitter's copies
    use radius 300 with intensity x1.67 (300 x 1.67 = 500): the same light, not an exact copy.

## 3. Mapping (match1.txt has every line; power = colour x I x effective radius, we05/R4)

### Exact Research 4 lamps (position within 0.35, power within the fitter's noise) -- 28 lines
| we05 line | Research 4 lamp | dist | power we05/R4 (r/g/b) |
|---|---|---|---|
| lmfit043 | shaftLite*onz*o (55.96,-58.99,-314.52) r439.8 I1 | 0.00 | 1.028 1.016 1.050 |
| lmfit044 | shaftLite*onz*o (149.80,-58.99,-198.12) | 0.00 | 0.944 0.952 0.947 |
| lmfit045 | shaftLitez*only (-221.99,-58.99,-269.15) | 0.00 | 0.924 0.927 0.873 |
| lmfit046 | shaftLitez*only (145.46,-58.99,-52.40) | 0.00 | 1.018 1.011 1.008 |
| lmfit047 | shaftLitez*only (48.80,-58.99,59.72) | 0.35 (x moved) | 1.072 1.088 1.044 |
| lmfit048 | shaftLitez*only (-95.24,-58.99,84.82) | 0.00 | 1.033 1.038 1.033 |
| lmfit049 | shaftLitez*only (-224.65,-58.99,10.77) | 0.00 | 1.031 1.041 1.032 |
| lmfit050 | shaftLitez*only (-276.29,-58.99,-129.94) | 0.00 | 0.962 0.967 0.900 |
| lmfit051 | shaftLitez*only (-92.43,-58.99,-340.48) | 0.00 | 0.908 0.918 0.911 |
| lmfit052 | shaftLite*ONLYL (-72.97,-173.54,-356.09) r800.4 I1.3 | 0.00 | 0.893 0.892 0.877 |
| lmfit053 | shaftLite*ONLYL (-33.92,-173.54,-356.09) | 0.00 | 0.887 0.884 0.877 |
| lmfit054 | shaftLite*onlyl (147.70,-173.54,-29.78) | 0.00 | 1.008 1.007 1.001 |
| lmfit055 | shaftLite*onlyl (129.30,-173.54,2.19) | 0.00 | 0.994 0.994 1.000 |
| lmfit056 | shaftLite*onlyl (-243.53,-173.54,-1.55) | 0.00 | 1.014 1.016 1.001 |
| lmfit057 | shaftLite*onlyl (-262.07,-173.54,-33.48) | 0.00 | 0.995 0.999 1.001 |
| lmfit058 | shaftLite*onlyl (-178.26,-246.75,-59.02) r502.6 | 0.00 | 1.003 1.007 1.004 |
| lmfit059 | shaftLite*onlyl (126.10,-185.87,4.54) r351.8 (blue) | 0.14 | 0.997 0.995 1.000 |
| lmfit060 | shaftLite*onlyl (149.45,-185.87,-36.08) (blue) | 0.18 | **0.775 0.839 0.753** |
| lmfit061 | shaftLite*onlyl (-57.65,-246.75,15.78) | 0.00 | 0.998 0.996 0.999 |
| lmfit062 | shaftLite*onlyl (67.43,-246.75,-54.71) | 0.00 | 1.007 1.006 0.999 |
| lmfit063 | shaftLite*onlyl (-55.14,-246.75,-271.74) | 0.00 | 0.998 0.997 1.001 |
| lmfit064 | shaftLite*onlyl (-179.96,-246.75,-201.51) | 0.00 | 0.996 0.995 0.999 |
| lmfit065 | shaftLite*onlyl (-60.69,-248.98,-126.54) r1055 I0.8 | 0.00 | 1.001 1.000 0.999 |
| lmfit067 | WorklightSpot*o (63.63,-190.05,-195.85) r5000 I2 | 0.00 | 1.005 1.003 1.003 (dir identical) |
| lmfit068 | WorklightSpot*o (-192.35,-188.92,-154.87) | 0.00 | 1.003 1.002 1.003 (dir identical) |
| lmfit069 | WorklightSpot*o (-58.30,-188.76,10.41) | 0.00 | 0.997 0.999 1.001 (dir identical) |
| lmfit073 | shaftLite*onlyl (-78.98,-186.57,-354.14) (blue) | 0.00 | 1.006 1.001 1.005 |
| lmfit074 | shaftLite*onlyl (-32.12,-186.57,-353.89) (blue) | 0.25 | 0.992 0.985 0.984 |

These are every Research 4 lamp with a we05 line within 0.5 units. 14 of the 28 are within 1% of Research 4's power on every
channel and 17 within 2%; the others are 3-13% off (lmfit060 16-25%), the fitter's drift. Colours match to the fitter's rounding.

### A Research 4 pair mirrored into we05's west side (2 lines)
lmfit094 (-239.9,-185.9,2.7) and lmfit095 (-263.2,-185.9,-37.9): colour 0.47/0.83/1 x1.52-1.55 at r300 = 95-100% of
Research 4's blue shaftLite pair (lmfit059/060's lamps). Research 4 has no lamp there, but we05's compiled world has a
new shaftLite*onlyd at (-252.110046, -185.872818, -17.475103), the twin of the east one at (138.307434, -185.872818,
-15.684816) (exact f32 from the decompiled .wld). The designers copied the east group mirrored in x about
x = -56.901306 and moved it -1.790287 in z. The mirrored lamps land at **(-239.899412, -185.872818, 2.75036051)** and
**(-263.24768, -185.872818, -37.875247)**: within 0.05 of the fitter's two lamps (x -239.9 / -263.2, z 2.7 / -37.9).
A plain translation or a 180-degree turn does not fit both lamps; the x-mirror fits both.

### Research 4 lamps the fitter started from and then moved or dimmed (same radius, so seeded from Research 4)
| we05 line | Research 4 lamp | moved | power |
|---|---|---|---|
| lmfit071 r189.98 | hall1*onlylm196 (-70.4,-202.5,-379.1) | 19.5 | 0.02/0.29/0.64 |
| lmfit072 r189.98 | hall1*onlylm197 (-70.0,-202.5,-422.4) | 16.7 | 0.31/0.17/0.00 |
| lmfit078 r175.908 | shaftLite*onlyl (-45.2,-204.1,-298.7) | 27.2 | 0.06/0.10/0.09 |
| lmfit070 r105.545 | WorklightOmni*o (128.5,-283.2,37.9) | 1.6 | colour changed to 0.83/0/1 |
| lmfit066 r75.389 | hall1*onlylm172-174/205 family | 20.7 | colour changed to green |
| lmfit075-077 r300 | ScaffoldLite x3 (r1319, I2, white) | 11.8 / 16.5 / 19.4 | 0.28 / 0.16 / 0.20 |
The bakes pushed these away from Research 4's values, so in we05 these lamps were most likely changed or removed by
the designers (and we05's compiled world lacks ScaffoldLite.Dyn and the hall1.Dyn lights, which agrees).

### we05-only lights (no Research 4 counterpart)
- lmfit001-010: the 10 jump pads. Same x/z as we05's dynamic "JumpPad Light" omnis, y 0.40 higher (all ten, the
  fitter moved them as a group), radius 80 (= the dynamic one's), colour x I about 0.94 of the dynamic light's.
  Either the jump-pad lights themselves lit the lightmap and the compile dropped the flag (as it did Research 4's
  ambient), or there are lightmap twins we can't see. cand3 tests the first.
- lmfit011-042, 076-105 (minus the ones above), lmkeep009/028, lmpipe1-3: fitted fill/spots; no Research 4 lamp within
  3 units. Many are tiny spots (radius 1-9).
- Research 4 lamps inside we05's area with nothing in we05: spots1*lm08/lm09 (kept spots), hall1*onlylm189/190
  (-46.5,-206/-112.6,-438.6), hall1*onlylm111-113 orange (-55.7..-32.2,-265,-330..-342), hall1*onlylm194/195,
  hall1*onlylm207 (-56,-260,50), WorklightSpot x2 / WorklightOmni (176,-283,17). Not added (no evidence they
  survived; the fitter's bakes moved away from the ones it tried).

### Sun, sky, ambient
- Research 4: no sun, no sky (no `#! aid` sky lines; its recovered .aid has none), ambient as above.
- we05's file: no sun; a fitted sky (horizon blue 62, all else 0, intens 1); fitted lmambient.
- Ambient: take Research 4's exactly (both compiled worlds hold it). Sky: kept in all three candidates (the
  simulator test without it is in STATUS.md); there is no Research 4 sky to copy.

## 4. Candidates and what the simulator says
- cand1: exact ambient + the 17 lamps already within 2% of Research 4, swapped for its exact lines (low risk).
- cand2: exact ambient + all 28 matched lamps exact + the mirrored west blue pair. Eight fitter patch lamps removed
  (lmfit079-082, 084, 086, 088, 089).
- cand3: cand2 minus lmfit085 and lmfit100 too.

Key finding from the simulator: putting the exact Research 4 values in while keeping the fit's other lamps
overshoots. The fitter compensated for its drifted copies (lmfit060 at 78%, 052/053 at 89%, 045 at 91%) with small
lamps right beside them. With those patch lamps removed, the exact lamps forecast as well as or better than the
control, both around each changed lamp and overall (STATUS.md table). That supports the designers' lamps being
exactly Research 4's. One more area (around lmfit051) probably has its own patch lamps; not tested.

The jump-pad lightmap light is NOT the compiled "JumpPad Light" as it stands (forecast much too bright with I 1 at the
dyn position). The fitter's version (y +0.4, ~0.92 x colour) stays.

Sky: removing it changes almost nothing (it is mostly occluded indoors). Research 4 has none. It stays for now; a
no-sky variant is a cheap later test.

STATUS.md has the build checks, forecasts and bake order.

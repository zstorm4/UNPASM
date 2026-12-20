# Colour fit with pasm's brightness cap (we06, Dec 20)

pasm scales any lightmap colour longer than 2 down to length 2 (ApplyGamma), so texels at the cap show only the colour mix and plain strength or channel searches can't fix them. `capsim.py` is the simulator step with that cap modelled; `fixfit.py` searches each channel of the few fitted lamps that light such texels (we06: lmfit004, 005, 017, 044, 246 at two streetlight heads). Result: we06 2.7186 -> 2.7183 (data commit d0c82b7). Paths inside are the cloud machine's; other scripts here are the error-budget analysis behind it.

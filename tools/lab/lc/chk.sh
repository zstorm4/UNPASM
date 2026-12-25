# chk.sh <world> : our deployed source against the designers' for all the bake reads: geometry, order, materials, objects, lights
w=$1; O=/d/unpasm-source/Original_Sources; mkdir -p $w/ctl; cp $O/PASM/PasmFolders/Local/$w.wld $O/PASM/PasmFolders/Local/$w.aid $w/ctl/; A=$w/ctl/$w.wld; B=$O/worlds/$w.wld
py geocmp.py $A $B | cut -c1-300; py ordcmp.py $A $B | head -14 | cut -c1-250; py mtlcmp.py $A $B | cut -c1-200; py lorder.py $A $B | cut -c1-400

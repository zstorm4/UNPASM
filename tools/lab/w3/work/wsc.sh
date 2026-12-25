# wsc.sh <tag> <world>: takes a bake's master and scores the world by bytes
cd /d/unpasm-source/Output/meshwork/w3m; mv /d/unpasm-source/Instances/w2/builds/snap_w3m$1.mst snaps/w3m_$1.mst; cd ../wld; py -I wmasked.py ../w3m/snaps/w3m_$1.mst $2 2>&1 | head -1 | cut -c1-420; awk -F'\t' '{print $2,$3,$4,$6}' w_w3m_$1_part_pieces.tsv | grep -v " MEM\| LIT\| EXACT" | cut -c1-300

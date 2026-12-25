# k0.sh "<items out of the sibling's rows>" <out> [runs heat]: we09's terr_met01 from J8 with the sibling's rows and the quads
cd /d/unpasm-source/Output/meshwork/w3m; R=D:/unpasm-source/Original_Sources/retailxbox.mst; py -I - "$1" <<'P'
import sys; X=set(sys.argv[1].split()); open('x/ch12','w').write('\n'.join(' '.join(z for z in l.split() if z not in X) for l in open('x/ch11')))
P
{ cat x/ch12; echo; cat x/gl09b; echo; } > x/both09b; ./y33/lmtools.exe walkjoin $R J8 data x/wj we09multi09 0 -all -links -charts -chain x/both09b -glue x/gl09b.pairs -take -runs ${3:-6000} -heat ${4:-1} -exact 1 -order x/g09 | grep "ask for\|laid out in full:" | cut -c1-200; py -I py/putord.py J8 we09multi09 0 x/g09 $2; bash work/offs.sh $2;  ./y32/lmtools.exe lmpack wl/$2/we09multi09.wld -check $R we09multi09 -out x/c9.csv | grep "all" | cut -c1-120; py -I py/firstbad.py x/c9.csv 5 1 | cut -c1-120

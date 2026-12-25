# undk.sh <data file> <world> [kind...]: solve the undrawn kinds' orders
cd /d/unpasm-source/Output/meshwork/w4n; w=$2; cp $1 x/ud/$w.txt; X=bw1/lmtools.exe; R=../../../Original_Sources/retailxbox.mst; shift 2; UNPASM_STORE='D:\unpasm-source\Output\meshwork\w4n\x\ud' $X worlds $R x/ur $w --recover >/dev/null 2>&1
UNDUMP=1 $X walklists $R x/ur x/ur $w | grep "^UN" > x/un_$w.txt; K="$*"; [ -n "$K" ] || K=$(py -I -c "
import sys; sys.path.insert(0,'../w5/py'); import wldsrc
print(' '.join(str(i) for i,m in enumerate(wldsrc.load('x/ur/$w.wld')[0].mats) if m.fl&1))" | tr -d '\r'); for k in $K; do echo "kind $k"; py -I py/undsolve.py x/un_$w.txt x/ur/$w.wld $k | cut -c1-${W:-500}; done

import sys,struct
sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work'); import wm
T,n,mi,ci=sys.argv[1],sys.argv[2],int(sys.argv[3]),int(sys.argv[4]); W='D:/unpasm-source/Output/meshwork/wld/'
r=wm.load(W+'vol_ret/%s.ape'%n)
for i,t in enumerate(wm.tris(r,r.mats[mi].cl[ci])): print(i,[tuple(round(v,3) for v in wm.pos(r,r.mats[mi].cl[ci].vb,q)) for q in t])

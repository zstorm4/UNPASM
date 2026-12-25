# mk.py <we..> <inst> <before> <amb> <vars name> <tag:lamp=old|out|xF|r,g,b,str[,lamp=...]>...: for each variant, the model's object score, the candidate data file out\d_<tag>.txt, and the union-named
# file out\u_<tag>.txt listed in out\<vars name>.txt for simp (ts.sh <we..> U ../out/d_U.txt ../out/<vars name>.txt, then tscore.py <we..> <tag>...)...
import sys,csv,os; sys.path.insert(0,'D:/unpasm-source/Output/lmverify/simw'); import lib
W=lib.World(*sys.argv[1:4]); vn=sys.argv[5]
import os
m=lib.Model(W,[int(x) for x in sys.argv[4].split(',')]) if os.path.exists(W.O+'ld_U.txt') else None
def parse(s):
    sp={}
    for a in s.split(','.join([])) if False else s.split(';'):
        if not a: continue
        k,v=a.split('=')
        if v=='old': sp[k]='old'
        elif v=='out': sp[k]=None
        elif v.startswith('x'): sp[k]=float(v[1:])
        else:
            c=[float(x) for x in v.split('/')]; w=list(W.Bn[k][0]); w[8:12]=c; sp[k]=w
    return sp
if m: v0,per0,t0,sh0=m.score({}); pb={(r['mesh'],r['px'],r['pz']):float(r['sim_vs_retail']) for r in csv.DictReader(open(W.O+'po_b18.csv'))}
vf=open(W.O+vn+'.txt','w')
for a in sys.argv[6:]:
    tag,s=a.split(':',1); sp=parse(s); W.variant(tag,sp); u=W.uvariant(tag,sp); vf.write('%s %s\n'%(tag,u.replace('/','\\')))
    if not m: continue
    v1,per1,t1,sh1=m.score(sp)
    print('%-8s objects vrms %.3f (installed %.3f) dSS %+.0f; worse than before by 0.3+: %d (installed %d); worse than installed by 0.1+: %s%s'%(tag,v1,v0,t1-t0,sum(1 for k in per1 if per1[k]-pb[k]>=0.3),sum(1 for k in per0 if per0[k]-pb[k]>=0.3),' '.join('%s(%s)%+.2f'%(k[0][-6:],k[1],per1[k]-per0[k]) for k in per1 if per1[k]-per0[k]>=0.1) or '-','' if sh1==m.sh else ' SHOOTER %d'%sh1))

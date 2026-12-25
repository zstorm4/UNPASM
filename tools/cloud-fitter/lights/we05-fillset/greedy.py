import sys; sys.path.insert(0,'/home/user/work/we05m/agentC'); from lt import *
src,out=sys.argv[1],sys.argv[2]; thr=int(sys.argv[3]) if len(sys.argv)>3 else -20
C=load(src); cur=cnt([src])[src]; print('start',cur,flush=True)
while True:
    files={}
    for j,c in enumerate(C):
        if c['name'].startswith('lm') and c['name']!='lmambient':
            f=A+'/L/g%03d'%j; save(f,C[:j]+C[j+1:]); files[f]=j
    o=cnt(list(files))
    best=sorted((v[1],files[f]) for f,v in o.items())
    for f in files: os.remove(f)
    if best[0][0]-cur[1]>=thr: break
    # remove best, then try also removing next ones one at a time (accept if improves)
    rm=[best[0][1]]; nb=best[0][0]
    for b,j in best[1:6]:
        if b-cur[1]>=thr: break
        T=[c for k,c in enumerate(C) if k not in rm+[j]]; save(A+'/L/gt',T); v=cnt([A+'/L/gt'])[A+'/L/gt']
        if v[1]<nb: rm.append(j); nb=v[1]
    print('removed',[C[j]['name'] for j in rm],'->',nb,flush=True)
    C=[c for k,c in enumerate(C) if k not in rm]; cur=(0,nb)
save(out,C); print('final',cnt([out])[out])

# brute5.py vol state out m16rows m21rows rotrows : exhaustive local search (perms of two row sets x rotations), quick objective
import os,sys,pickle,itertools,time; sys.path.insert(0,'/home/user/work/we07/swarm/agentC/tools')
A=sys.argv[1:]; os.environ['ALLOWLOSS']='1'
src=open('/home/user/work/we07/swarm/agentC/tools/gs5.py').read().split("o,pos,rot,E,_,info=evaluate(st,set(),True); NOLOSS")[0]
sys.argv=['gs5',A[0],A[1],A[2],'1','1']; exec(compile(src,'gs5','exec'))
R1=[int(x) for x in A[3].split(',')]; R2=[int(x) for x in A[4].split(',')]; RR=[int(x) for x in A[5].split(',')] if len(A)>5 else []
o0,_,_,_,_,_=evaluate(st,set(),True); print('start',o0,flush=True)
best=(o0,None); t0=time.time(); n=0
for p1 in itertools.permutations(range(len(R1))):
    s1,c1=apply(st,('perm',blk[R1[0]],set(R1),p1))
    for p2 in itertools.permutations(range(len(R2))):
        s2,c2=apply(s1,('perm',blk[R2[0]],set(R2),p2))
        for rs in itertools.product((0,1,2),repeat=len(RR)):
            s3=s2; ch=c1|c2
            for x,r in zip(RR,rs):
                if r: s3,cx=apply(s3,('rot',x,r)); ch|=cx
            o2,pos,rot,E,comps,inf=evaluate(s3,ch,quick=True); n+=1
            if o2[0]>best[0][0]:
                o2,pos,rot,E,comps,inf=evaluate(s3,ch)
                best=(o2,s3); print('better',o2,p1,p2,rs,flush=True); pickle.dump(s3,open(A[2],'wb'))
print('done',n,best[0],round(time.time()-t0))

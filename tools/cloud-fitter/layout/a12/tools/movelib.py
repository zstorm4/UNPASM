import copy
def moves(st,vm,t):
    s0=st[vm]; F=s0['F']; B=s0['B']
    for j in range(len(F)):
        if F[j]==t: continue
        s=copy.deepcopy(s0); s['F'].remove(t); s['F'].insert(j,t); yield ('F',vm,t,j),s
    if B:
        for c in range(5):
            if s0.get('form',{}).get(t,0)==c: continue
            s=copy.deepcopy(s0); s.setdefault('form',{})[t]=c
            if c==0: del s['form'][t]
            yield ('form',vm,t,c),s
        bi=[i for i,x in enumerate(B) if x[0]==t][0]
        for j in range(len(B)):
            if j==bi: continue
            s=copy.deepcopy(s0); x=s['B'].pop(bi); s['B'].insert(j,x); yield ('B',vm,t,j),s
        for r in range(3):
            if B[bi][1]==r: continue
            s=copy.deepcopy(s0); s['B'][bi]=(t,r); yield ('rot',vm,t,r),s

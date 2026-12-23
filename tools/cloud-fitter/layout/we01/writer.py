# write a state's changed materials into a copy of the base data file (only "#! order" and "#! backs" lines change)
import os
CMAP={(2,'23'):'2.22',(2,'24'):'2.23',(2,'25'):'2.24',(2,'26'):'2.25',(2,'27'):'2.26',(3,'43'):'3.43',(3,'44'):'3.44',(3,'45'):'3.45',(3,'42'):'3.42',(2,'28'):'2.27',(3,'46'):'3.46'}
def _exp(tok):
    a=tok.split('+'); v,m,c,i=a[0].split('.'); n=int(a[1]) if len(a)>1 else 1
    return ['%s.%s.%s.%d'%(v,m,c,int(i)+k) for k in range(n)]
def _compress(toks):
    out=[]
    for t in toks:
        v,m,c,i=t.split('.')
        if out:
            pv,pn=out[-1]; a=pv.split('.')
            if a[:3]==[v,m,c] and int(a[3])+pn==int(i): out[-1]=(pv,pn+1); continue
        out.append((t,1))
    return ['%s+%d'%(t,n) if n>1 else t for t,n in out]
def write(base,state,path):
    L=list(base.src)
    for (v,m),st in state.items():
        b0=base.state[(v,m)]
        if st is b0 or (st['F']==b0['F'] and st['B']==b0['B']): continue
        pre=CMAP[(v,m)]+'.'
        if st['F']!=b0['F']:
            lines=[k for k,l in enumerate(L) if l.startswith('#! order') and (' '+pre) in l]
            allt=[]
            for k in lines:
                for t in L[k].split()[2:]:
                    if t.startswith(pre): allt+=_exp(t)
            nf=len(b0['F']); assert len(allt) in (nf,2*nf),(v,m,len(allt),nf)
            g=len(allt)//nf
            units={b0['F'][u]:allt[g*u:g*u+g] for u in range(nf)}
            newt=[x for t in st['F'] for x in units[t]]
            pos=0
            for k in lines:
                parts=L[k].split(); out=parts[:2]; buf=[]
                def flush():
                    out.extend(_compress(buf)); buf.clear()
                for t in parts[2:]:
                    if t.startswith(pre):
                        n=len(_exp(t)); buf.extend(newt[pos:pos+n]); pos+=n
                    else:
                        flush(); out.append(t)
                flush(); L[k]=' '.join(out)
        nb='vol%02d %s'%(v,m)
        L=[l for l in L if not l.startswith('#! backs '+nb+' ')]
        dflt=[(t,0) for t in st['F']]
        if st['B'] and (st['exp'] or st['B']!=dflt):
            idx={t:p for p,t in enumerate(st['F'])}
            j=L.index('#! turnfold')
            L.insert(j+1,'#! backs %s %s'%(nb,','.join('%d.%d'%(idx[t],r) if r else '%d'%idx[t] for t,r in st['B'])))
    os.makedirs(os.path.dirname(path),exist_ok=True); open(path,'w').write('\n'.join(L))

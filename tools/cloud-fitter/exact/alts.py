# alts.py <run's tag> <base lights> <step> <margin> <cuts> lamp...: for every texel whose shadow edge holds the answer back, let another lamp light (or leave) it instead
import subprocess,sys,os
from concurrent.futures import ThreadPoolExecutor
tag,base,st,mg,cu=sys.argv[1:6]; lamps=sys.argv[6:]; T='/tmp/lpp_'+tag; os.environ['TOLF']=T+'/tol'; os.environ['BIND']='1'
def f(a):
    c,k=a; p=f'/tmp/al_{tag}{k}'; open(p,'w').write(''.join(c)); o=subprocess.run(['python3','lp.py',T+'/d','xyz',base,p+'x',st,mg,T+'/bx',T+'/t',p],capture_output=True,text=True).stdout
    return (float(o.split('left ')[1].split()[0]) if 'left ' in o else 9),[l[5:]+'\n' for l in o.split('\n') if l.startswith('BIND')]
c=sorted(set(open(cu).readlines())); b,B=f((c,0)); print('all',b); J=[]
for z in B:
    w=z.split()
    if w[5]!='texel': continue
    p,x,y=w[6].split(','); free=[q for q in c if q.split()[6]!=w[6]]; r=subprocess.run(['./edge','../scene.bin',base,'../base/'+os.environ.get('W','we08multi08')+'.aid','../ret','.5',p,x,y]+lamps,capture_output=True,text=True).stdout.split('\n')
    J.append((free,w[6]+' free of all'))
    for l in r:
        if l: J.append((free+[l+'\n'],w[6]+' '+w[0]+' -> '+l))
with ThreadPoolExecutor(3) as ex: R=list(ex.map(f,[(a[0],i%3+10*i) for i,a in enumerate(J)]))
for v,a in sorted(zip([r[0] for r in R],[a[1] for a in J]))[:25]: print('%.4f'%v,a)

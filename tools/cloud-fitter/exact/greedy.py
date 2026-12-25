# greedy.py <run's tag> <base lights> <step> <margin> <cuts> <n>: the few shadow edges that cost the most together, taken away one by one
import subprocess,sys,os
from concurrent.futures import ThreadPoolExecutor
tag,base,st,mg,cu=sys.argv[1:6]; T='/tmp/lpp_'+tag; os.environ['TOLF']=T+'/tol'; os.environ['BIND']='1'
def f(a):
    c,k=a; p=f'/tmp/g_{tag}{k}'; open(p,'w').write(''.join(c)); o=subprocess.run(['python3','lp.py',T+'/d','xyz',base,p+'x',st,mg,T+'/bx',T+'/t',p],capture_output=True,text=True).stdout
    return (float(o.split('left ')[1].split()[0]) if 'left ' in o else 9),[l[5:]+'\n' for l in o.split('\n') if l.startswith('BIND')]
c=sorted(set(open(cu).readlines())); b,B=f((c,0)); print('all',b,len(B),'binding')
for _ in range(int(sys.argv[6])):
    B=[z for z in c if z in B]
    with ThreadPoolExecutor(3) as ex: R=list(ex.map(f,[([w for w in c if w!=z],k) for k,z in enumerate(B)]))
    if not R: break
    k=min(range(len(R)),key=lambda i:R[i][0]); print(R[k][0],B[k].strip(),flush=True); z=B[k]; c=[w for w in c if w!=z]; B=R[k][1]
    if R[k][0]<.004: break

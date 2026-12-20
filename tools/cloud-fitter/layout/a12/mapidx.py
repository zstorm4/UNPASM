# map pre-order apetris triangle index -> post-order front index, by bit-encoded turn builds
import sys,csv,subprocess,os
seg,mat,n=sys.argv[1],sys.argv[2],int(sys.argv[3]); vol=str(int(seg[3:])); pmat=sys.argv[4] if len(sys.argv)>4 else mat
base=open('committed/store/we06multi06.txt').read()
C={(r['vol'],r['material'],r['triangle']):r for r in csv.DictReader(open('committed/pkp.csv'))}
bits=max(1,(n-1).bit_length()); res={}
for b in range(bits):
    d='map_%s_%s_%d'%(seg,mat,b); os.makedirs(d+'/store',exist_ok=True)
    ts=[i for i in range(n) if i>>b&1]
    open(d+'/store/we06multi06.txt','w').write(base.replace('#! turnfold\n','#! turnfold\n#! apetris -turn %s %s %s\n'%(seg,pmat,','.join(map(str,ts))),1))
    subprocess.run(['./bld.sh',d],stdout=subprocess.DEVNULL)
    B={(r['vol'],r['material'],r['triangle']):r for r in csv.DictReader(open(d+'/pkp.csv'))}
    for t in range(n):
        k=(vol,mat,str(t)); res.setdefault(t,0)
        if B[k]['nz']!=C[k]['nz'] or B[k]['nx']!=C[k]['nx'] or B[k]['ny']!=C[k]['ny']: res[t]|=1<<b
inv={v:k for k,v in res.items()}
print('post->pre',[res[t] for t in range(n)], 'unique',len(inv)==n)

import re,sys
def expand(pref,path='/home/user/src/data/Worlds/we02multi02.txt'):
    toks=re.findall(r' (%s\.\d+\.\d+(?:\+\d+)?)'%re.escape(pref),open(path).read()); out=[]
    for t in toks:
        base,_,n=t.partition('+'); v,m,c,i=base.split('.'); n=int(n or 1)
        out+=['%s.%s.%s.%d'%(v,m,c,int(i)+k) for k in range(n)]
    return toks,out
if __name__=='__main__':
    toks,out=expand(sys.argv[1]); print(len(out),'triangles')
    for a in sys.argv[2:]: print(a,'->',out[int(a)])

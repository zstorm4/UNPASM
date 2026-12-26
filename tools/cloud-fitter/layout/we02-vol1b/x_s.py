exec(open('tools/fr2.py').read().split("n=0")[0])
for k in range(345,368):
    g=S[k]; gl=frozenset((vt[i]['mat'],vt[i]['id'][0],vt[i]['id'][1]) for i in g['g'])
    mem=[li[x] for x in gl if x in li]; w,h=box(T,sorted(mem)); m=swv(Top,w).max(1); x=int(np.argmin(m)); y=int(m[x])
    print(k,g['U'],g['V'],w,h,'sky',x,y,'taken' if gl&tl else '', ' '.join(sorted('%d%s'%(b_,'b' if c else '') for a,b_,c in gl)))
for k in range(350,360): print(k,' '.join('%s:%d'%(T[i]['mat'],T[i]['id'][0]) for i in ch[k]))

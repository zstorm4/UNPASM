# writer with front forms -> "#! apetris -turn/-flip" lines (pre-order indices), placed right after "#! turnfold"
import sys,os,json; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import writer
PREF=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','premap.json')
def premap(): return json.load(open(PREF)) if os.path.exists(PREF) else {}
def write(base,state,path):
    writer.write(base,state,path)
    L=open(path).read().split('\n'); pm=premap(); add=[]
    for (v,m),st in sorted(state.items()):
        fm=st.get('form') or {}
        if not fm: continue
        e=pm['%d.%s'%(v,m)]; seg,pmat,mp=e['seg'],e['pmat'],e['map']
        def ln(op,cs):
            ts=sorted(mp[t] for t,c in fm.items() if c in cs)
            if ts: add.append('#! apetris %s %s %s %s'%(op,seg,pmat,','.join(map(str,ts))))
        ln('-turn',(1,3,5)); ln('-flip',(2,3,4,5)); ln('-turn',(4,5))
    j=L.index('#! turnfold'); L[j+1:j+1]=add
    open(path,'w').write('\n'.join(L))

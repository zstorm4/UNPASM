# umap: ordered-build (vol, mat, tri) of fronts -> apetris numbering (unordered build's material, triangle), by geometry
import csv,pickle,os
D=os.path.dirname(os.path.abspath(__file__))
def build_map(ordered='committed/pkp.csv',unordered='t_noord/pkp.csv'):
    key=lambda r: tuple(sorted(tuple(round(float(r[c+k]),3) for c in 'xyz') for k in '012'))
    U={}
    for r in csv.DictReader(open(unordered)):
        if r['back']=='0': U.setdefault((r['vol'],key(r)),[]).append((r['material'],int(r['triangle'])))
    M={}
    for r in csv.DictReader(open(ordered)):
        if r['back']!='0': continue
        u=U.get((r['vol'],key(r)))
        if u: M[(int(r['vol']),r['material'],int(r['triangle']))]=u
    return M
if __name__=='__main__':
    M=build_map(); pickle.dump(M,open(os.path.join(D,'umap.pkl'),'wb'))
    for k in [(19,'13',t) for t in range(6)]+[(11,'13',t) for t in range(6)]+[(1,'16',t) for t in range(12)]: print(k,M.get(k))

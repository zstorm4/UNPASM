# band of gobc_skyone's gradient: the places' rings; writes dome order + band groups for a C# summer
exec(open('z_vb2.py').read().split("idx=sorted")[0])
R0,_=rings(C[0],max(collections.Counter(p for w in C[0] for p in w).items(),key=lambda q:q[1])[0])
inv={v:k for k,v in at.items()}
B=C[1];nm=[tuple(at[p][2:] for p in q) for q in B]
def kind(q): return ''.join(sorted(s[0] for s in q))
G=collections.defaultdict(list)
for q in nm: G[kind(q)].append(q)
for k,v in G.items(): print(k,len(v),' '.join('/'.join(q) for q in v))

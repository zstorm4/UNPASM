import sys,pickle; sys.path.insert(0,'/home/user/work/we02/swarm/ownQ/s'); from own import Own
O=Own('r56-d',['/home/user/work/we02/swarm/ownQ/ld/od56m.txt','/home/user/work/we02/swarm/ownQ/ld/od56.txt'])
pickle.dump(O,open('/home/user/work/we02/swarm/ownQ/ld/own56.pkl','wb'))
print('matched',len(O.pos[0]),len(O.pos[1]),'of',len(O.T))
for t in [int(x) for x in sys.argv[1:]]:
    ch=[(xy,O.owner(xy,0),O.owner(xy,1)) for xy in O.tcov[t] if len(O.cov[xy])>1]
    chg=[c for c in ch if c[1]!=c[2]]
    print(t,'map',O.T[t][1],'texels',len(O.tcov[t]),'shared',len(ch),'owner changed',len(chg),'pairs',sorted(set((c[1],c[2]) for c in chg))[:6],
          'rank',O.rank[1].get(t),'others',sorted(set(u for xy in O.tcov[t] for u in O.cov[xy] if u!=t))[:8])

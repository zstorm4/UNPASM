# put.py <order file of seamorder> <data dir it was made from> <out data>: the order put into the data file's walk lines (source numbers -> base ids)
import sys; of,dd,out=sys.argv[1:4]; sys.argv=['x']; sys.path.insert(0,'ord'); from ordr import *
O=order(dd+'/we14multi14.txt'); N=[int(x) for l in open(of) for x in l.split()]; assert sorted(N)==list(range(len(O))); Z=[O[i] for i in N]; write(Z,out,dd+'/we14multi14.txt'); print('moved',sum(a!=b for a,b in zip(Z,O)),'collision pairs broken',len(broken(Z)),'before',len(broken(O)))

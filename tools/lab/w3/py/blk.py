# blk.py <folder> <kind>: which instance the lists put before which
import json,sys,subprocess,collections,os; os.chdir('D:/unpasm-source/Output/meshwork/w3m'); d,k=sys.argv[1:3]
subprocess.run([os.getcwd()+'/y27/lmtools.exe','walkjoin','D:/unpasm-source/Original_Sources/retailxbox.mst',d,'data','x/wj','we09multi09',k,'-all','-links','-charts','-dump','x/dmp.txt','-order','x/_t'],capture_output=True)
B=json.load(open('x/blk_%s.json'%k)); C=collections.Counter(); inn=collections.Counter()
for l in open('x/dmp.txt'):
	a,b=map(int,l.split()); C[(B[a],B[b])]+=1
	if B[a]==B[b] and a>b: inn[B[a]]+=1
print('blocks as they stand',list(dict.fromkeys(B))); print('within, against',dict(inn))
P={x for x in C if x[0]!=x[1]}
for a,b in sorted(P): print(a,'<',b,C[(a,b)],'and back %d'%C[(b,a)] if (b,a) in P else '')

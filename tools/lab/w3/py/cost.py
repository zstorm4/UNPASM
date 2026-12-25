# cost.py <world> <folder> <kinds|*> [walkjoin options]: each kind's cost list by list (walkjoin, every item free, nothing moved)
import sys,subprocess,re,os,concurrent.futures as cf
W='D:/unpasm-source/Output/meshwork/w3m/'; os.chdir(W); R='D:/unpasm-source/Original_Sources/retailxbox.mst'
def cost(w,d,k,opt=()):
	a=subprocess.run([W+'y34/lmtools.exe','walkjoin',R,d,'data','x/wj',w,str(k),'-all','-order','x/wj/%s.%s.%d'%(d.replace('/','_'),w,k)]+list(opt),capture_output=True,text=True).stdout
	return a
def nums(a):
	m=re.search(r'cost (\d+): ?(.*)',a); return (int(m[1]),m[2]) if m else (None,a[-300:])
if __name__=='__main__':
	w,d,ks=sys.argv[1:4]; ks=range(39) if ks=='*' else [int(k) for k in ks.split(',')]
	with cf.ThreadPoolExecutor(2) as ex:
		for k,a in zip(ks,ex.map(lambda k:cost(w,d,k,sys.argv[4:]),ks)): c=nums(a); print(k,c[0],c[1])

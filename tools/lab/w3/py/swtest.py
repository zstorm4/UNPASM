# swtest.py <whole folder> <world> <kind a:b>...: each pair changed over alone: does it break a list, chart or link (walkjoin's cost)
import sys,subprocess,os; os.chdir('D:/unpasm-source/Output/meshwork/w3m'); sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
d,w=sys.argv[1:3]; M=wldsrc.load(d+'/'+w+'.wld')[0].mats
for q in sys.argv[3:]:
	k,p=q.split(','); a,b=map(int,p.split(':')); o=list(range(M[int(k)].num//3)); o[a],o[b]=o[b],o[a]; open('x/swt','w').write('\n'.join('%d\t0'%z for z in o))
	subprocess.run([sys.executable,'-I','py/putord.py',d,w,k,'x/swt','x/swt_d'],check=True,capture_output=True)
	r=subprocess.run([os.getcwd()+'/y41/lmtools.exe','walkjoin','D:/unpasm-source/Original_Sources/retailxbox.mst','x/swt_d','data','x/wj',w,k,'-all','-links','-charts','-order','x/swt_o'],capture_output=True,text=True).stdout
	print(q,[l[l.index('cost'):][:70] for l in r.splitlines() if '; cost' in l])

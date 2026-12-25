p='D:/unpasm-source/Output/meshwork/w4n/py/greedy4.py'; s=open(p).read()
s=s.replace("	return int(m[2]),pre,int(m[1]),int(n[2]),int(n[1])","""	a=subprocess.run([W+'b1/lmtools.exe','lmjoint',R,'wl/'+T,w,'-offs'],capture_output=True,text=True).stdout; g=re.search(r"averages retail's in (\\d+) of (\\d+)",a)
	global offs; offs={l.split()[2] for l in a.splitlines() if l.startswith('  off ')}
	return int(m[2])+int(g[1]),pre,int(m[1])+int(g[2]),int(n[2]),int(m[2]),int(g[1])""")
s=s.replace("culp|{l","culp|offs|{l").replace("cur[:2],'->',s[:2]","cur[:2],'->',s[:2],s[4:]").replace("T='g_'+w[-2:]","T='g_'+w[-2:]+os.environ.get('TAGX','')").replace("shutil.copy(base+'/'+w+'.aid',T)","shutil.copy(base+'/'+w+'.aid',T); shutil.copy(base+'/'+w+'.aid','wl/'+T)")
s=s.replace("print('base',score(),flush=True)","print('base',score(),flush=True) if len(sys.argv)<7 else 0").replace("'work/st3_%s.json'%w","'work/st4_%s.json'%w")
open(p,'w').write(s)

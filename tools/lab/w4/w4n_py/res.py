import re
p='D:/unpasm-source/Output/meshwork/w4n/src/src/lmtools/JointOrder.cs'; s=open(p,encoding='utf-8-sig',newline='').read()
P=re.findall(r'<<<<<<< HEAD\r?\n(.*?)=======\r?\n(.*?)>>>>>>> origin/mesh-ww4\r?\n',s,re.S); assert len(P)==2
n=[0]
def f(m):
	n[0]+=1
	return m[2] if n[0]==1 else m[1].replace('s_nSegTries = 200000','s_nSegTries = 1500000')
s=re.sub(r'<<<<<<< HEAD\r?\n(.*?)=======\r?\n(.*?)>>>>>>> origin/mesh-ww4\r?\n',f,s,flags=re.S); open(p,'w',encoding='utf-8-sig',newline='').write(s)

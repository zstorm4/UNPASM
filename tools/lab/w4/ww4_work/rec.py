import sys,struct
sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work'); import wm
T,n,vb=sys.argv[1],sys.argv[2],int(sys.argv[3]); W='D:/unpasm-source/Output/meshwork/wld/'
for p,ids in((W+'vol_ret/%s.ape'%n,sys.argv[4]),(W+'vol_%s/%s.ape'%(T,n),sys.argv[5])):
	m=wm.load(p); v=m.vbs[vb]
	for i in map(int,ids.split(',')):
		b=m.a[v['o']+i*v['st']:v['o']+(i+1)*v['st']]; print(i,v['st'],b.hex(' ',4), 'lm',[round(1024*x,3) for x in struct.unpack_from('<%df'%(2*v['lmc']),m.a,v['lmo']+i*8*v['lmc'])] if v['lmc'] else '')

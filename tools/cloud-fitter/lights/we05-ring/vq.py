import subprocess,re
A='/home/user/work/we05m/agentD'
def vq(f,csv='objn.csv'):
    r=subprocess.run(['./vres','../scene.bin',f,'../base/we05multi05.aid','../ret',csv,'5000'],cwd=A+'/sim',capture_output=True,text=True).stdout
    n=0;s=0
    for l in r.splitlines():
        m=re.search(r'ours +(\d+) +(\d+) +(\d+) retail +(\d+) +(\d+) +(\d+)',l)
        if m: v=list(map(int,m.groups())); n+=1; s+=min(30,sum(abs(v[i]-v[i+3]) for i in range(3)))
    return n,s

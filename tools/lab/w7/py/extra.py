import subprocess,sys
t=subprocess.run([sys.executable,'py/caps.py',sys.argv[1]],capture_output=True,text=True).stdout.split('\n'); A=t[1].split()[1:]; B=t[2].split()[1:]
print(','.join(a+'-'+b for a in A for b in B))

# stops the lmtools processes started from ww4 only, by PID
for p in $(ps -W | grep "meshwork/ww4/b" | awk '{print $4}'); do taskkill //PID $p //F; done

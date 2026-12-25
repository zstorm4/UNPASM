# killb.sh <build>: stops this folder's own runs of one build, and the loop that starts them, by PID
for n in $(seq 80); do p=$(ps -W | grep "meshwork/ww4/$1/" | awk '{print $4}'); [ -z "$p" ] && { sleep 2; p=$(ps -W | grep "meshwork/ww4/$1/" | awk '{print $4}'); [ -z "$p" ] && break; }; for q in $p; do taskkill //PID $q //F >/dev/null 2>&1; done; done

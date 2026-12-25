# abuild.sh <tag>: worker 2's Local as it stands compiled into its master (none there = everything); stops when pasm dies; the result saved as m_<tag>.mst
set -u; cd /d/unpasm-source/Output/meshwork/a3; W=/d/unpasm-source/Instances/w3; P=$W/PasmFolders; T=$1; X=pasmw3; M=$P/xboxmst/mettlearms_xb.mst
powershell -NoProfile -Command "(Get-Process pasmw3 -ErrorAction SilentlyContinue).Id" | grep -q "[0-9]" && { echo "pasmw3 is running: stop"; exit 1; }
S=$(stat -c %s $P/log/pasm.txt)
PID=$(powershell -NoProfile -Command "(Start-Process -FilePath 'D:/unpasm-source/Instances/w3/pasmw3.exe' -WorkingDirectory 'D:\unpasm-source\Instances\w3' -PassThru).Id" | tr -d '\r'); echo "$X pid $PID $(date +%T)"; sleep 8
powershell -NoProfile -ExecutionPolicy Bypass -STA -File 'D:\unpasm-source\Code\tools\inst\wbuild.ps1' -Instance 3 -TimeoutMinutes 60 > step_$T.log 2>&1 &
B=$!
while kill -0 $B 2>/dev/null; do sleep 5; grep -q "Runtime Error" step_$T.log && { echo "PASM ABORTED $(date +%T)"; kill $B; powershell -NoProfile -Command "Stop-Process -Id $PID -Force" ; break; }; powershell -NoProfile -Command "(Get-Process pasmw3 -ErrorAction SilentlyContinue).Id" | grep -q "$PID" || { sleep 3; kill -0 $B 2>/dev/null && { echo "PASM DIED $(date +%T)"; kill $B; }; break; }; done; wait $B 2>/dev/null
tail -c +$((S+1)) $P/log/pasm.txt > pasm_$T.txt
if grep -q "pasm done" step_$T.log; then
	powershell -NoProfile -Command "\$p = Get-Process -Id $PID; [void]\$p.CloseMainWindow(); if( -not \$p.WaitForExit( 15000 ) ) { Stop-Process -Id $PID }"
	sleep 2; cp -p $M m_$T.mst; grep "pasm done\|worlds baked\|errors" step_$T.log
else echo "NOT DONE"; tail -3 step_$T.log; fi
powershell -NoProfile -Command "(Get-Process pasmw3 -ErrorAction SilentlyContinue).Id" | grep -q "[0-9]" && echo "WARNING: pasmw3 still running (pid $PID)"
echo STEP_DONE $(date +%T)

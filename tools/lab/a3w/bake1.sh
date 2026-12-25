# bake1.sh <tag> <copy=source@world>... : worker 3 started, one wbake, worker 3 closed again (by its PID)
T=$1; shift; cd /d/unpasm-source/Output/meshwork/a3w
tasklist | grep -i "^pasmw3" && { echo "pasmw3 is running: stop"; exit 1; }
PID=$(powershell -NoProfile -Command "(Start-Process -FilePath 'D:/unpasm-source/Instances/w3/pasmw3.exe' -WorkingDirectory 'D:\unpasm-source\Instances\w3' -PassThru).Id" | tr -d '\r'); echo "pasmw3 pid $PID $(date +%T)"; sleep 10
bash /d/unpasm-source/Code/tools/inst/wbake.sh 3 $T we_1victory "$@"
powershell -NoProfile -Command "\$p = Get-Process -Id $PID -ErrorAction SilentlyContinue; if(\$p){ [void]\$p.CloseMainWindow(); if( -not \$p.WaitForExit( 15000 ) ) { 'did not close' } }"
tasklist | grep -i "^pasmw3"; echo "BAKE_DONE $(date +%T)"

# regen.sh: every file of the climb swap made again by b161 (defaults), late passes on o23's files (gom_dspns00, gormdrcirc, grdccolos00, grdrturret1, gormlftpoly: on r29's, which the hold changed)
cd /d/unpasm-source/Output/meshwork/a3
bash crun29.sh n29 b161 "" gormlftpoly gom_dspns00 grdccolos00 grdrturret1 gormdrcirc
bash crun.sh n23 b161 "" gecr_bpipe gosr_blippy gocr_xtank gormbri08b gorrlvlone grmjjumpt00 grmmmortr00 grmzcorrb00 grdggltch00 grdggltch01 gobc_lift gocr_xtankd gomp04hil1b goss_tier gowj_trap gowr4hall01 gowrtablet1 grdfbuddy00 grdmminer01 grdmminernl grdsslosh00 grdsslosh01 grmrturret1 grmssentry2 gwdmwpnp7a1 wewk_arch
bash crun29.sh n29b b161 "" grdmminer00
echo REGEN_DONE

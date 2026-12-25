// ml <scene> <lights> <aid> <ret>: every block the model gets wrong, with its bytes off
#include "model.h"
int main( int a, char **v ) { Model M; M.Load( v[1], v[2], v[3], v[4] ); Scene &S = M.S; vector<Rgb> I; M.Light_( I ); vector<uint8_t> P; M.Pages( I, P ); auto B = M.AllBlocks(); vector<uint8_t> o; M.Encode( P, B, o );
	for( size_t k = 0; k < B.size(); k++ ) { int d = 0; for( int q = 0; q < 8; q++ ) d += o[k * 8 + q] != M.ret[(size_t)B[k] * 16 + 8 + q]; if( !d ) continue; int y = B[k] / 256, p = 0; while( S.poff[p + 1] / 4096 <= y || !S.pw[p] ) p++; printf( "p%d %d,%d bytes %d\n", p, B[k] % 256, y - S.poff[p] / 4096, d ); } }

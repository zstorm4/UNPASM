// cnt <scene> <aid> <ret> <lights>...: equal blocks and bytes off for whole light lists
#include "model.h"
int main( int a, char **v ) { for( int k = 4; k < a; k++ ) { Model M; M.Load( v[1], v[k], v[2], v[3] ); vector<Rgb> I; M.Light_( I ); vector<uint8_t> P; M.Pages( I, P ); auto B = M.AllBlocks(); auto s = M.Test( P, B ); auto &x = M.S.X[M.brightest]; printf( "%s: %d of %d blocks equal, %ld bytes off; bounce from %.1f %.1f %.1f\n", v[k], s.equal, s.blocks, s.bytes, x.pos.x, x.pos.y, x.pos.z ); fflush( stdout ); } }

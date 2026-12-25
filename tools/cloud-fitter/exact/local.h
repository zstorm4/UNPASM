// local.h - one light tried many ways at once on the blocks it reaches, scored by pasm's own compressor against retail's bytes
#pragma once
#include "model.h"
#include <unordered_map>
struct Local {
	Model &M; int l; vector<int> blk; vector<int> tx, slot; vector<Rgb> base; int nT, nB; vector<int> own16;		// texels needed (blocks' own and one round them), each block texel's nine neighbours as places in tx
	Local( Model &m, int nLight, const vector<Rgb> &I, f32 fMin, const vector<char> *pSkip = nullptr, int nMax = 1000000 ) : M( m ), l( nLight ) {
		Scene &S = M.S; int TB = S.poff[S.nPages] / 16; vector<f32> s( TB, 0 ); auto &E = M.E[l]; f32 mc = std::max( M.L[l].vcol.x, std::max( M.L[l].vcol.y, M.L[l].vcol.z ) ) * 255;
		vector<int> touched; for( size_t j = 0; j < E.i.size(); j++ ) { auto &x = S.X[E.i[j]]; int b = (S.poff[x.page] / 1024 + x.y) / 4 * 256 + x.x / 4; if( s[b] == 0 ) touched.push_back( b ); s[b] += E.e[j] * mc / 16; }
		std::sort( touched.begin(), touched.end(), [&]( int a, int b ) { return s[a] > s[b]; } );
		std::unordered_map<int, int> at;
		for( int b : touched ) {
			if( s[b] < fMin || (int)blk.size() >= nMax ) break; if( pSkip && (*pSkip)[b] ) continue; int bx = b % 256 * 4, by = b / 256 * 4; bool ok = bx > 0 && bx < 1020 && by % 1024 > 0 && by % 1024 < 1020; for( int y = -1; y < 5 && ok; y++ ) for( int x = -1; x < 5 && ok; x++ ) ok = S.own[(size_t)(by + y) * 1024 + bx + x] >= 0; if( !ok ) continue;
			blk.push_back( b ); for( int k = 0; k < 16; k++ ) for( int d = 0; d < 9; d++ ) { int o = S.own[(size_t)(by + k / 4 + d / 3 - 1) * 1024 + bx + k % 4 + d % 3 - 1]; int &q = at[o]; if( !q ) { tx.push_back( o ); q = tx.size(); } slot.push_back( q - 1 ); }
		}
		nT = tx.size(); nB = blk.size(); base.resize( nT ); vector<f32> e( M.nT, 0 ); if( M.L[l].on ) for( size_t j = 0; j < E.i.size(); j++ ) e[E.i[j]] = E.e[j]; for( int k = 0; k < nT; k++ ) { base[k] = I[tx[k]]; f32 q = e[tx[k]]; base[k].r -= q * M.L[l].vcol.x; base[k].g -= q * M.L[l].vcol.y; base[k].b -= q * M.L[l].vcol.z; }
	}
	struct Out { int eq; long bytes; };
	void Paint( const Light *L, int n, uint8_t *out ) const {		// nB blocks of 16 BGRA texels
		vector<uint8_t> p( (size_t)nT * 4 ); for( int k = 0; k < nT; k++ ) { Rgb c = base[k]; for( int j = 0; j < n; j++ ) { f32 e = Direct( M.S, L[j], M.S.X[tx[k]] ); if( e > 0 ) Model::Add( c, e, L[j].vcol ); } Bytes( c, &p[(size_t)k * 4] ); }
		const f32 m = 1.0f / 9.0f; for( int k = 0; k < nB * 16; k++ ) { int s[3] = { 0, 0, 0 }; for( int d = 0; d < 9; d++ ) { const uint8_t *q = &p[(size_t)slot[(size_t)k * 9 + d] * 4]; s[0] += q[0]; s[1] += q[1]; s[2] += q[2]; } for( int c = 0; c < 3; c++ ) out[k * 4 + c] = std::max<int>( (uint8_t)(f32)((f64)s[c] * m), M.amb[2 - c] ); out[k * 4 + 3] = 255; }
	}
	vector<Out> Try( const vector<vector<Light>> &C, vector<char> *pEq = nullptr ) const {
		size_t nC = C.size(); vector<uint8_t> px( nC * nB * 64 ), o; ParFor( nC, 1, [&]( int c ) { Paint( C[c].data(), C[c].size(), &px[(size_t)c * nB * 64] ); } ); EncodeBlocks( px, nC * nB, o ); vector<Out> r( nC ); if( pEq ) pEq->assign( nC * nB, 0 );
		for( size_t c = 0; c < nC; c++ ) { r[c] = { 0, 0 }; for( int k = 0; k < nB; k++ ) { int d = 0; for( int b = 0; b < 8; b++ ) d += o[(c * nB + k) * 8 + b] != M.ret[(size_t)blk[k] * 16 + 8 + b]; r[c].bytes += d; r[c].eq += !d; if( pEq ) (*pEq)[c * nB + k] = !d; } } return r;
	}
	static void EncodeBlocks( const vector<uint8_t> &px, size_t n, vector<uint8_t> &out ) {
		int nJob = 4; size_t per = (n + nJob - 1) / nJob; if( per < 64 ) { nJob = 1; per = n; } int hh = 16; while( (size_t)hh * 64 < per ) hh *= 2; static int serial = 0; int pid = getpid(); serial++; string cmd = "./dxt32 /home/user/pasm/bin/pasm.exe 1024 " + std::to_string( hh ); vector<string> fo;
		for( int j = 0; j < nJob; j++ ) { string a = "/dev/shm/l" + std::to_string( pid ) + "_" + std::to_string( j ) + ".i", o = a + "o"; fo.push_back( a ); fo.push_back( o ); cmd += " " + a + " " + o; }
		ParFor( nJob, 1, [&]( int j ) { vector<uint8_t> q( (size_t)1024 * hh * 4, 0 ); for( size_t k = 0; k < per && j * per + k < n; k++ ) for( int r = 0; r < 4; r++ ) memcpy( &q[((k / 256 * 4 + r) * 1024 + k % 256 * 4) * 4], &px[(j * per + k) * 64 + r * 16], 16 ); FILE *G = fopen( fo[j * 2].c_str(), "wb" ); fwrite( q.data(), 1, q.size(), G ); fclose( G ); } );
		if( system( cmd.c_str() ) ) { fprintf( stderr, "encoder failed\n" ); exit( 1 ); }
		out.resize( n * 8 ); for( int j = 0; j < nJob; j++ ) { vector<uint8_t> q( (size_t)1024 * hh ); FILE *G = fopen( fo[j * 2 + 1].c_str(), "rb" ); (void)!fread( q.data(), 1, q.size(), G ); fclose( G ); for( size_t k = 0; k < per && j * per + k < n; k++ ) memcpy( &out[(j * per + k) * 8], &q[k * 16 + 8], 8 ); } for( auto &s : fo ) unlink( s.c_str() );
	}
};

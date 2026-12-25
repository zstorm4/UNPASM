// wide.h - a few lights tried many ways on every block they reach, edges of pieces included: the page is finished in small windows, each with room for the spread round its core
#pragma once
#include "local.h"
struct Wide {
	Model &M; struct Win { int row, x0, y0, page; vector<int> tx; vector<std::pair<int, int>> at; }; vector<Win> W; vector<int> tx; vector<Rgb> base; vector<int> blk; vector<std::pair<int, int>> src;		// texels used, their light without the tried lights; blocks and the window each comes from
	static const int C = 32, G = 16, N = C + 2 * G;
	Wide( Model &m, const vector<int> &out, vector<Rgb> I, const vector<char> &reach ) : M( m ) {
		Scene &S = M.S; for( int l : out ) if( M.L[l].on ) for( size_t j = 0; j < M.E[l].i.size(); j++ ) Model::Add( I[M.E[l].i[j]], -M.E[l].e[j], M.L[l].vcol );
		int R = S.poff[S.nPages] / 1024; vector<char> hot( (size_t)R / C * (1024 / C), 0 ); for( int i = 0; i < M.nT; i++ ) if( reach[i] ) { auto &x = S.X[i]; hot[(S.poff[x.page] / 1024 + x.y) / C * (1024 / C) + x.x / C] = 1; }
		vector<int> id( M.nT, -1 ); int every = getenv( "EVERY" ) ? atoi( getenv( "EVERY" ) ) : 1, seen = 0; for( size_t t = 0; t < hot.size(); t++ ) if( hot[t] && seen++ % every == 0 ) { int cy = t / (1024 / C) * C, cx = t % (1024 / C) * C; int p = 0; while( S.poff[p + 1] / 1024 <= cy ) p++; Win w; w.page = p; w.x0 = cx - G; w.y0 = cy - G; w.row = S.poff[p] / 1024;
			for( int y = 0; y < N; y++ ) for( int x = 0; x < N; x++ ) { int X = w.x0 + x, Y = w.y0 + y; if( X < 0 || X > 1023 || Y < w.row || Y >= w.row + S.ph[p] ) continue; int o = S.own[(size_t)Y * 1024 + X]; if( o < 0 ) continue; if( id[o] < 0 ) { id[o] = tx.size(); tx.push_back( o ); } w.at.push_back( { y * N + x, id[o] } ); }
			for( int y = 0; y < C; y += 4 ) for( int x = 0; x < C; x += 4 ) { bool ok = false; for( int k = 0; k < 16 && !ok; k++ ) { int o = S.own[(size_t)(cy + y + k / 4) * 1024 + cx + x + k % 4]; ok = o >= 0 && reach[o]; } if( ok ) { blk.push_back( (cy + y) / 4 * 256 + (cx + x) / 4 ); src.push_back( { (int)W.size(), (G + y) * N + G + x } ); } } W.push_back( w ); }
		for( int o : tx ) base.push_back( I[o] );
	}
	void Paint( const vector<Rgb> &c, uint8_t *out ) const { vector<vector<uint8_t>> q( W.size() ); for( size_t w = 0; w < W.size(); w++ ) { q[w].assign( N * N * 4, 0 ); for( auto &a : W[w].at ) Bytes( c[a.second], &q[w][a.first * 4] ); Finish( q[w], N, N, M.amb ); } for( size_t b = 0; b < blk.size(); b++ ) for( int r = 0; r < 4; r++ ) memcpy( out + b * 64 + r * 16, &q[src[b].first][(src[b].second + r * N) * 4], 16 ); }
	typedef Local::Out Out;
	vector<Out> Score( const vector<uint8_t> &px, size_t nC, vector<char> *pEq = nullptr ) const { size_t nB = blk.size(); vector<uint8_t> o; Local::EncodeBlocks( px, nC * nB, o ); vector<Out> r( nC ); if( pEq ) pEq->assign( nC * nB, 0 ); for( size_t c = 0; c < nC; c++ ) { r[c] = { 0, 0 }; for( size_t k = 0; k < nB; k++ ) { int d = 0; for( int b = 0; b < 8; b++ ) d += o[(c * nB + k) * 8 + b] != M.ret[(size_t)blk[k] * 16 + 8 + b]; r[c].bytes += d; r[c].eq += !d; if( pEq ) (*pEq)[c * nB + k] = !d; } } return r; }
	// (each light slot's texels near enough and facing it, with 2 units to spare: fixed = the slots hold the same lights, moved less than that)
	bool fixed = false; mutable vector<vector<int>> slotTx;
	vector<Out> Try( const vector<vector<Light>> &C, vector<char> *pEq = nullptr ) const { size_t nB = blk.size();
		if( fixed && slotTx.empty() ) { slotTx.resize( C[0].size() ); ParFor( C[0].size(), 1, [&]( int j ) { const Light &l = C[0][j]; f32 R = l.I * 2 * 1.3f + 2; for( size_t t = 0; t < tx.size(); t++ ) { auto &x = M.S.X[tx[t]]; if( l.type != 2 ) { if( fabsf( l.pos.x - x.pos.x ) > R || fabsf( l.pos.y - x.pos.y ) > R || fabsf( l.pos.z - x.pos.z ) > R ) continue; if( -((l.pos.x - x.pos.x) * x.nrm.x + (l.pos.y - x.pos.y) * x.nrm.y + (l.pos.z - x.pos.z) * x.nrm.z) < -3 ) continue; } slotTx[j].push_back( t ); } } ); }
 vector<uint8_t> px( C.size() * nB * 64 ); ParFor( C.size(), 1, [&]( int k ) { auto c = base; for( size_t j = 0; j < C[k].size(); j++ ) { auto &l = C[k][j]; if( !l.on ) continue; size_t nt = fixed ? slotTx[j].size() : tx.size(); for( size_t q = 0; q < nt; q++ ) { size_t t = fixed ? slotTx[j][q] : q; f32 e = Direct( M.S, l, M.S.X[tx[t]] ); if( e > 0 ) Model::Add( c[t], e, l.vcol ); } } Paint( c, &px[k * nB * 64] ); } ); return Score( px, C.size(), pEq ); }
};
static vector<char> Reach( const Model &M, const vector<Light> &L, f32 fMin ) { vector<char> r( M.nT, 0 ); for( auto &l : L ) { Sparse s = M.Energy( l ); f32 mc = std::max( l.vcol.x, std::max( l.vcol.y, l.vcol.z ) ) * 255; for( size_t j = 0; j < s.i.size(); j++ ) if( s.e[j] * mc > fMin ) r[s.i[j]] = 1; } return r; }
static int Find( const Model &M, const string &n ) { for( size_t j = 0; j < M.L.size(); j++ ) if( M.L[j].name == n ) return j; fprintf( stderr, "no light %s\n", n.c_str() ); exit( 1 ); }

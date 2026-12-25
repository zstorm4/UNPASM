// LmUvEmu.cs - lmtools lmuvemu: pasm's object lightmap UVs (PasmLmUV) from the source .ape against a compiled mesh...
//
// Modification History:
// 12/21/26 Claude      Created.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class LmUvEmu {
		static long _Steps( float x, float y ) {
			long ix = BitConverter.ToInt32( BitConverter.GetBytes( x ), 0 ), iy = BitConverter.ToInt32( BitConverter.GetBytes( y ), 0 );
			if( ix < 0 ) ix = int.MinValue - ix;
			if( iy < 0 ) iy = int.MinValue - iy;
			return ix - iy;
		}
		static int _Bits( float f ) { return BitConverter.ToInt32( BitConverter.GetBytes( f ), 0 ); }
		static string _Key( Vec3 p, float u, float v ) {
			return _Bits( p.X ) + "," + _Bits( p.Y ) + "," + _Bits( p.Z ) + "," + _Bits( u ) + "," + _Bits( v );
		}

		// lmuvfit <APE folder> <folder of raw compiled .ape (retail)> <out folder> [mesh...]: PasmLmUV.FitPositions on each mesh
		// with lightmap UVs; a mesh with a vertex moved is written to the out folder, then emulated against the compiled again...
		public static int Fit( string[] asArgs ) {
			Directory.CreateDirectory( asArgs[3] );
			int nMeshes = 0, nMoved = 0, nLeft = 0;
			foreach( string sFile in Directory.GetFiles( asArgs[2], "*.ape" ).OrderBy( f => f, StringComparer.OrdinalIgnoreCase ) ) {
				string sName = Path.GetFileNameWithoutExtension( sFile );
				if( asArgs.Length > 4 && !asArgs.Skip( 4 ).Contains( sName, StringComparer.OrdinalIgnoreCase ) ) continue;
				string sApe = Path.Combine( asArgs[1], sName + ".ape" );
				if( !File.Exists( sApe ) ) continue;
				XbMesh m;
				try { m = XbMesh.Read( File.ReadAllBytes( sFile ), uint.MaxValue ); } catch( Exception ) { continue; }
				if( !m.VBs.Exists( vb => vb.LMOffset != 0 && vb.LMTCCount > 0 ) ) continue;
				byte[] aIn = File.ReadAllBytes( sApe );
				ApeFile f = ApeFile.Read( aIn );
				Vec3[] aWas = f.Segments.Count > 0 ? f.Segments[0].Verts.Select( v => v.Pos ).ToArray() : new Vec3[0];
				int nL;
				int n = PasmLmUV.FitPositions( f, m, out nL );
				nMeshes++;
				nMoved += n; nLeft += nL;
				if( n == 0 && nL == 0 ) continue;
				Console.WriteLine( "  {0}: {1} vertices moved, {2} left", sName, n, nL );
				for( int i = 0; i < aWas.Length; i++ ) {
					Vec3 a = aWas[i], b = f.Segments[0].Verts[i].Pos;
					if( a.X != b.X || a.Y != b.Y || a.Z != b.Z ) Console.WriteLine( "    vert {0}: steps {1} {2} {3}", i, _Steps( b.X, a.X ), _Steps( b.Y, a.Y ), _Steps( b.Z, a.Z ) );
				}
				if( n > 0 ) File.WriteAllBytes( Path.Combine( asArgs[3], sName + ".ape" ), f.Write() );
			}
			Console.WriteLine( "lmuvfit: {0} meshes with lightmap UVs, {1} vertices moved, {2} left", nMeshes, nMoved, nLeft );
			return 0;
		}

		// lmuvemu <APE folder> <folder of raw compiled .ape> [mesh...]: every mesh with lightmap UVs; each kong corner pasm writes
		// (its bone-space position and first UV set found among the compiled vertices) against the compiled vertices' lightmap
		// UVs; UNPASM_LMUVDIAG=1 lists the corners that differ...
		// (right corners of one emulation against the compiled mesh; -1 when the split asked for does not exist)
		static int _Score( ApeFile f0, XbMesh m, bool bDiag ) {
			ApeFile f = f0;
			string sWhy;
			List<PasmLmUV.Corner> Corners = PasmLmUV.Emulate( f, out sWhy );
			if( Corners == null ) return -1;
			HashSet<string> Compiled = new HashSet<string>();
			for( int b = 0; b < m.VBs.Count; b++ ) {
				XbVB VB = m.VBs[b];
				if( VB.LMOffset == 0 || VB.LMTCCount == 0 ) continue;
				for( int i = 0; i < VB.VtxCount; i++ ) {
					XbMesh.Vertex v = m.GetVertex( b, i );
					Compiled.Add( _Key( v.Pos, v.U[0], v.V[0] ) + "|" + _Bits( v.LMU[0] ) + "," + _Bits( v.LMV[0] ) );
				}
			}
			int nRight = 0;
			foreach( PasmLmUV.Corner c in Corners ) {
				if( !c.Written ) continue;
				XbSeg Seg = m.Segs[c.Seg];
				Vec3 p = new Vec3( c.X, c.Y, c.Z );
				if( Seg.BoneMtxCount >= 1 && Seg.BoneMtxIndex[0] < m.Bones.Count ) p = Decompile.PasmToBone( m.Bones[Seg.BoneMtxIndex[0]].ModelToBone, p );
				ApeVert av = f.Segments[c.Seg].Verts[c.Vert];
				if( Compiled.Contains( _Key( p, av.U[0], av.V[0] ) + "|" + _Bits( c.U ) + "," + _Bits( c.V ) ) ) nRight++;
			}
			return nRight;
		}

		static bool _SameTri( float[][] a, float[][] b ) {
			for( int k = 0; k < 3; k++ ) for( int j = 0; j < 3; j++ ) if( a[k][j] != b[k][j] ) return false;
			return true;
		}

		public static int Run( string[] asArgs ) {
			bool bDiag = Environment.GetEnvironmentVariable( "UNPASM_LMUVDIAG" ) != null;
			int nMeshes = 0, nWhole = 0, nSkipped = 0;
			foreach( string sFile in Directory.GetFiles( asArgs[2], "*.ape" ).OrderBy( f => f, StringComparer.OrdinalIgnoreCase ) ) {
				string sName = Path.GetFileNameWithoutExtension( sFile );
				if( asArgs.Length > 3 && !asArgs.Skip( 3 ).Contains( sName, StringComparer.OrdinalIgnoreCase ) ) continue;
				string sApe = Path.Combine( asArgs[1], sName + ".ape" );
				if( !File.Exists( sApe ) ) continue;
				XbMesh m;
				try { m = XbMesh.Read( File.ReadAllBytes( sFile ), uint.MaxValue ); } catch( Exception ) { continue; }
				if( !m.VBs.Exists( vb => vb.LMOffset != 0 && vb.LMTCCount > 0 ) ) continue;
				ApeFile f = ApeFile.Read( File.ReadAllBytes( sApe ) );
				string sWhy;
				// (UNPASM_LMUVSPLIT=1: every kong material's tail from each triangle on walked after each later material, PasmLmUV.SplitTest;
				// the splits that put more corners right than none are listed...)
				if( Environment.GetEnvironmentVariable( "UNPASM_LMUVSPLIT" ) != null ) {
					PasmLmUV.SplitTest = null;
					int nBase = _Score( f, m, false );
					int nGroups = PasmLmUV.KongGroupCount( f );
					List<string> Out = new List<string>();
					for( int g = 0; g < nGroups; g++ ) for( int k = 1; k < 400; k++ ) for( int p = g; p < nGroups; p++ ) {
						PasmLmUV.SplitTest = new[] { g, k, p };
						int n = _Score( f, m, false );
						if( n < 0 || !PasmLmUV.SplitDone ) break;
						if( n > nBase ) Out.Add( string.Format( "    split: material {0} from {1} after {2}: {3} right (none: {4})", g, k, p, n, nBase ) );
					}
					PasmLmUV.SplitTest = null;
					foreach( string sL in Out ) Console.WriteLine( sL );
					Console.WriteLine( "  {0}: {1} splits better than none ({2} right)", sName, Out.Count, nBase );
					continue;
				}
				// (UNPASM_LMUVPERM=<g>:<i> <i>...;<g>:...: those kong materials' triangles walked in that order for the run below)
				string sPerm = Environment.GetEnvironmentVariable( "UNPASM_LMUVPERM" );
				if( sPerm != null ) {
					PasmLmUV.PermTest = new Dictionary<int, int[]>();
					foreach( string sP in sPerm.Split( ';' ) ) { string[] a = sP.Split( ':' ); PasmLmUV.PermTest[int.Parse( a[0] )] = a[1].Trim().Split( ' ' ).Select( int.Parse ).ToArray(); }
				}
				// (UNPASM_LMUVCLIMB=<g>,<g>...: the triangle orders of those kong materials climbed one move at a time (a triangle to
				// another place, the best move each round) while more corners come right; the orders found are printed...)
				string sClimb = Environment.GetEnvironmentVariable( "UNPASM_LMUVCLIMB" );
				if( sClimb != null ) {
					int[] anG = sClimb.Split( ',' ).Select( int.Parse ).ToArray();
					if( PasmLmUV.PermTest == null ) PasmLmUV.PermTest = new Dictionary<int, int[]>();
					foreach( int g in anG ) if( !PasmLmUV.PermTest.ContainsKey( g ) ) PasmLmUV.PermTest[g] = Enumerable.Range( 0, PasmLmUV.KongGroupSize( f, g ) ).ToArray();
					int nBest = _Score( f, m, false );
					Console.WriteLine( "  climb: start {0}", nBest );
					// (each triangle's collision packet in the compiled mesh, by its corners' positions from the first: a move must keep every
					// packet's triangles in their order, as GenerateNode's stable partition kept the art's; -1: no collision triangle)
					Dictionary<string, long> PacketOf = new Dictionary<string, long>();
					Dictionary<string, string> OrderOf = new Dictionary<string, string>();
					Func<Vec3, string> PK = v => Math.Round( v.X, 3 ) + "," + Math.Round( v.Y, 3 ) + "," + Math.Round( v.Z, 3 );
					foreach( XbCollTri t in m.CollTris ) {
						string sK = PK( m.GetVertex( t.VB, t.Idx[0] ).Pos ) + "|" + PK( m.GetVertex( t.VB, t.Idx[2] ).Pos ) + "|" + PK( m.GetVertex( t.VB, t.Idx[1] ).Pos );
						PacketOf[sK] = ((long)t.Tree << 40) | ((long)t.Node << 16) | (uint)t.Packet;
						string sO; OrderOf[sK] = OrderOf.TryGetValue( sK, out sO ) ? sO + "/" + t.Order : t.Order.ToString();
					}
					Dictionary<int, long[]> Pk = new Dictionary<int, long[]>();
					foreach( int g in anG ) {
						XbSeg Seg = m.Segs[PasmLmUV.LastGroupSeg[g]];
						Pk[g] = PasmLmUV.LastGroups[g].Select( c => {
							string sK = string.Join( "|", c.Select( x => { Vec3 p = new Vec3( x[0], x[1], x[2] ); if( Seg.BoneMtxCount >= 1 && Seg.BoneMtxIndex[0] < m.Bones.Count ) p = Decompile.PasmToBone( m.Bones[Seg.BoneMtxIndex[0]].ModelToBone, p ); return PK( p ); } ) );
							long n; return PacketOf.TryGetValue( sK, out n ) ? n : -1L;
						} ).ToArray();
						if( Environment.GetEnvironmentVariable( "UNPASM_LMUVTRIS" ) != null ) {
							for( int i = 0; i < PasmLmUV.LastGroups[g].Count; i++ ) {
								float[][] c = PasmLmUV.LastGroups[g][i];
								string sK = string.Join( "|", c.Select( x => { Vec3 p = new Vec3( x[0], x[1], x[2] ); if( Seg.BoneMtxCount >= 1 && Seg.BoneMtxIndex[0] < m.Bones.Count ) p = Decompile.PasmToBone( m.Bones[Seg.BoneMtxIndex[0]].ModelToBone, p ); return PK( p ); } ) );
								string sO; OrderOf.TryGetValue( sK, out sO );
								Console.WriteLine( "  climb: material {0} tri {1}: order {2} {3}", g, i, sO ?? "-", string.Join( " ", c.Select( x => x[0] + "," + x[1] + "," + x[2] ) ) );
							}
						}
						Console.WriteLine( "  climb: material {0} packets: {1}", g, string.Join( " ", Pk[g].Select( n => n < 0 ? "-" : (n >> 40) + "." + ((n >> 16) & 0xffffff) + "." + (n & 0xffff) ) ) );
					}
					bool bKeep = Environment.GetEnvironmentVariable( "UNPASM_LMUVFREE" ) == null;
					// (each packet's triangles as stored, by their corners: an order keeps the packets when each packet's triangles come in
					// it as the packet holds them; copies on the same corners stand for each other)
					Dictionary<long, List<string>> PacketSeq = new Dictionary<long, List<string>>();
					foreach( XbCollTri t in m.CollTris.OrderBy( t => t.Order ) ) {
						long n = ((long)t.Tree << 40) | ((long)t.Node << 16) | (uint)t.Packet;
						List<string> L; if( !PacketSeq.TryGetValue( n, out L ) ) PacketSeq[n] = L = new List<string>();
						L.Add( PK( m.GetVertex( t.VB, t.Idx[0] ).Pos ) + "|" + PK( m.GetVertex( t.VB, t.Idx[2] ).Pos ) + "|" + PK( m.GetVertex( t.VB, t.Idx[1] ).Pos ) );
					}
					Dictionary<int, string[]> TriKey = new Dictionary<int, string[]>();
					foreach( int g in anG ) {
						XbSeg Seg = m.Segs[PasmLmUV.LastGroupSeg[g]];
						TriKey[g] = PasmLmUV.LastGroups[g].Select( c => string.Join( "|", c.Select( x => { Vec3 p = new Vec3( x[0], x[1], x[2] ); if( Seg.BoneMtxCount >= 1 && Seg.BoneMtxIndex[0] < m.Bones.Count ) p = Decompile.PasmToBone( m.Bones[Seg.BoneMtxIndex[0]].ModelToBone, p ); return PK( p ); } ) ) ).ToArray();
					}
					Func<int, int[], bool> PacketsKept = ( g, Q ) => {
						if( !bKeep ) return true;
						Dictionary<long, int> At = new Dictionary<long, int>();
						foreach( int i in Q ) {
							long n = Pk[g][i]; if( n < 0 ) continue;
							int k; At.TryGetValue( n, out k );
							// (the packet holds the other materials' triangles too, in material order: skip those not of this material)
							List<string> L = PacketSeq[n];
							while( k < L.Count && !TriKey[g].Contains( L[k] ) ) k++;
							if( k >= L.Count || L[k] != TriKey[g][i] ) return false;
							At[n] = k + 1;
						}
						return true;
					};
					// (UNPASM_LMUVPLACE=<g>:<i> <i>...: those triangles of material g (by their index in its order now) put back at every set of
					// places that keeps them in their order, the rest kept in theirs: the best printed (copies whose place no first use shows)...)
					string sPlace = Environment.GetEnvironmentVariable( "UNPASM_LMUVPLACE" );
					if( sPlace != null ) {
						int g = int.Parse( sPlace.Split( ':' )[0] );
						int[] anMove = sPlace.Split( ':' )[1].Trim().Split( ' ' ).Select( int.Parse ).ToArray();
						int[] P0 = PasmLmUV.PermTest[g];
						int[] Mv = anMove.Select( i => P0[i] ).ToArray();
						List<int> Rest = P0.Where( ( x, i ) => !anMove.Contains( i ) ).ToList();
						int nTotal = Rest.Count + Mv.Length, nTried = 0, nPlaceBest = nBest;
						int[] Best = null;
						int[] Slots = new int[Mv.Length];
						Action<int, int> Rec = null;
						Rec = ( k, nFrom ) => {
							if( k == Mv.Length ) {
								int[] Q = new int[nTotal];
								int r = 0, mI = 0;
								for( int q = 0; q < nTotal; q++ ) Q[q] = (mI < Mv.Length && Slots[mI] == q) ? Mv[mI++] : Rest[r++];
								if( !PacketsKept( g, Q ) ) return;
								PasmLmUV.PermTest[g] = Q;
								int n = _Score( f, m, false );
								nTried++;
								if( n > nPlaceBest || (n == nPlaceBest && Environment.GetEnvironmentVariable( "UNPASM_LMUVALL" ) != null) ) { if( n > nPlaceBest ) Best = Q; nPlaceBest = n; Console.WriteLine( "  place: {0} right: {1}:{2}", n, g, string.Join( " ", Q ) ); }
								return;
							}
							for( int q = nFrom; q <= nTotal - (Mv.Length - k); q++ ) { Slots[k] = q; Rec( k + 1, q + 1 ); }
						};
						Rec( 0, 0 );
						PasmLmUV.PermTest[g] = Best ?? P0;
						if( Best != null ) nBest = nPlaceBest;
						Console.WriteLine( "  place: {0} orders tried, best {1}", nTried, nBest );
					}
					// (UNPASM_LMUVWALK=<n>: then n random moves of one or two triangles (seed 1), each kept when no corner is lost)
					string sWalk = Environment.GetEnvironmentVariable( "UNPASM_LMUVWALK" );
					if( sWalk != null ) {
						Random Rnd = new Random( 1 );
						int nWalk = int.Parse( sWalk );
						for( int w = 0; w < nWalk; w++ ) {
							Dictionary<int, int[]> Was = PasmLmUV.PermTest.ToDictionary( kv => kv.Key, kv => kv.Value );
							int nMoves = 1 + Rnd.Next( 2 );
							bool bOK = true;
							for( int k = 0; k < nMoves; k++ ) {
								int g = anG[Rnd.Next( anG.Length )];
								List<int> Q = PasmLmUV.PermTest[g].ToList();
								if( Q.Count < 2 ) { bOK = false; break; }
								int i = Rnd.Next( Q.Count ), j = Rnd.Next( Q.Count );
								int x = Q[i]; Q.RemoveAt( i ); Q.Insert( j, x );
								if( !PacketsKept( g, Q.ToArray() ) ) { bOK = false; break; }
								PasmLmUV.PermTest[g] = Q.ToArray();
							}
							int n = bOK ? _Score( f, m, false ) : -1;
							if( n >= nBest ) {
								if( n > nBest ) Console.WriteLine( "  walk {0}: {1} right: {2}", w, n, string.Join( ";", PasmLmUV.PermTest.Select( kv => kv.Key + ":" + string.Join( " ", kv.Value ) ) ) );
								nBest = n;
							} else {
								PasmLmUV.PermTest = Was;
							}
						}
					}
					for( int nRound = 0; nRound < 200; nRound++ ) {
						int[] Best = null; int nBestG = -1, nNew = nBest;
						foreach( int g in anG ) {
							int[] P = PasmLmUV.PermTest[g];
							for( int i = 0; i < P.Length; i++ ) for( int j = 0; j < P.Length; j++ ) {
								if( i == j ) continue;
								List<int> Q = P.ToList(); int x = Q[i]; Q.RemoveAt( i ); Q.Insert( j, x );
								if( !PacketsKept( g, Q.ToArray() ) ) continue;
								PasmLmUV.PermTest[g] = Q.ToArray();
								int n = _Score( f, m, false );
								if( n > nNew ) { nNew = n; Best = Q.ToArray(); nBestG = g; }
							}
							PasmLmUV.PermTest[g] = P;
						}
						if( Best == null ) break;
						PasmLmUV.PermTest[nBestG] = Best;
						nBest = nNew;
						Console.WriteLine( "  climb: round {0}: material {1} order {2}: {3} right", nRound, nBestG, string.Join( " ", Best ), nBest );
					}
					PasmLmUV.PermTest = null;
					continue;
				}
				// (UNPASM_LMUVMOVE=1: every triangle of every kong material moved to every other place in it, PasmLmUV.MoveTest; the
				// moves that put more corners right than none are listed...)
				if( Environment.GetEnvironmentVariable( "UNPASM_LMUVMOVE" ) != null ) {
					PasmLmUV.MoveTest = null;
					int nBase = _Score( f, m, false );
					int nGroups = PasmLmUV.KongGroupCount( f );
					List<string> Out = new List<string>();
					for( int g = 0; g < nGroups; g++ ) for( int i = 0; i < 400; i++ ) {
						bool bAny = false;
						for( int j = 0; j < 400; j++ ) {
							if( j == i ) continue;
							PasmLmUV.MoveTest = new[] { g, i, j };
							int n = _Score( f, m, false );
							if( !PasmLmUV.SplitDone ) break;
							bAny = true;
							if( n > nBase ) Out.Add( string.Format( "    move: material {0} triangle {1} to {2}: {3} right (none: {4})", g, i, j, n, nBase ) );
						}
						if( !bAny && i > 0 ) break;
					}
					PasmLmUV.MoveTest = null;
					foreach( string sL in Out ) Console.WriteLine( sL );
					Console.WriteLine( "  {0}: {1} moves better than none ({2} right)", sName, Out.Count, nBase );
					continue;
				}
				List<PasmLmUV.Corner> Corners = PasmLmUV.Emulate( f, out sWhy );
				if( Corners == null || f.Segments.Count != m.Segs.Count ) {
					nSkipped++;
					Console.WriteLine( "  {0}: not emulated ({1})", sName, sWhy ?? "segment counts differ" );
					continue;
				}
				// (the compiled vertices by position and first UV set: their lightmap UVs)
				Dictionary<string, int> Compiled = new Dictionary<string, int>();
				Dictionary<string, List<float[]>> ByPlace = new Dictionary<string, List<float[]>>();
				int nVtx = 0;
				for( int b = 0; b < m.VBs.Count; b++ ) {
					XbVB VB = m.VBs[b];
					if( VB.LMOffset == 0 || VB.LMTCCount == 0 ) continue;
					for( int i = 0; i < VB.VtxCount; i++ ) {
						XbMesh.Vertex v = m.GetVertex( b, i );
						nVtx++;
						string sKey = _Key( v.Pos, v.U[0], v.V[0] );
						string sFull = sKey + "|" + _Bits( v.LMU[0] ) + "," + _Bits( v.LMV[0] );
						int n;
						Compiled.TryGetValue( sFull, out n );
						Compiled[sFull] = n + 1;
						List<float[]> L;
						if( !ByPlace.TryGetValue( sKey, out L ) ) ByPlace[sKey] = L = new List<float[]>();
						L.Add( new[] { v.LMU[0], v.LMV[0] } );
					}
				}
				int nCorners = 0, nRight = 0, nUnplaced = 0;
				HashSet<string> Seen = new HashSet<string>();
				foreach( PasmLmUV.Corner c in Corners ) {
					if( !c.Written ) continue;
					nCorners++;
					XbSeg Seg = m.Segs[c.Seg];
					Vec3 p = new Vec3( c.X, c.Y, c.Z );
					if( Seg.BoneMtxCount >= 1 && Seg.BoneMtxIndex[0] < m.Bones.Count ) p = Decompile.PasmToBone( m.Bones[Seg.BoneMtxIndex[0]].ModelToBone, p );
					ApeVert av = f.Segments[c.Seg].Verts[c.Vert];
					string sKey = _Key( p, av.U[0], av.V[0] );
					string sFull = sKey + "|" + _Bits( c.U ) + "," + _Bits( c.V );
					if( Compiled.ContainsKey( sFull ) ) { nRight++; Seen.Add( sFull ); continue; }
					List<float[]> L;
					if( !ByPlace.TryGetValue( sKey, out L ) ) {
						nUnplaced++;
						if( bDiag ) Console.WriteLine( "    seg {0} vert {1}: no compiled vertex at its place", c.Seg, c.Vert );
						continue;
					}
					if( bDiag ) {
						float[] best = L.OrderBy( a => Math.Abs( _Steps( a[0], c.U ) ) + Math.Abs( _Steps( a[1], c.V ) ) ).First();
						Console.WriteLine( "    seg {0} vert {1} ({2:R} {3:R} {4:R}): emulated {5:R} {6:R}, compiled {7:R} {8:R} (steps {9} {10})", c.Seg, c.Vert, c.X, c.Y, c.Z, c.U, c.V, best[0], best[1], _Steps( c.U, best[0] ), _Steps( c.V, best[1] ) );
					}
				}
				// (UNPASM_LMUVCLUST: each cluster, by its block, in the order allocated (its corners' order), with its corners right)
				if( Environment.GetEnvironmentVariable( "UNPASM_LMUVCLUST" ) != null ) {
					List<string> Order = new List<string>();
					Dictionary<string, int[]> Count = new Dictionary<string, int[]>();
					for( int k = 0; k < Corners.Count; k++ ) {
						PasmLmUV.Corner c = Corners[k];
						string sB = c.PX + "," + c.PY;
						int[] a;
						if( !Count.TryGetValue( sB, out a ) ) { Count[sB] = a = new int[3]; Order.Add( sB ); a[2] = k / 3; }
						a[0]++;
						XbSeg Seg = m.Segs[c.Seg];
						Vec3 p = new Vec3( c.X, c.Y, c.Z );
						if( Seg.BoneMtxCount >= 1 && Seg.BoneMtxIndex[0] < m.Bones.Count ) p = Decompile.PasmToBone( m.Bones[Seg.BoneMtxIndex[0]].ModelToBone, p );
						ApeVert av = f.Segments[c.Seg].Verts[c.Vert];
						if( Compiled.ContainsKey( _Key( p, av.U[0], av.V[0] ) + "|" + _Bits( c.U ) + "," + _Bits( c.V ) ) ) a[1]++;
					}
					foreach( string sB in Order ) Console.WriteLine( "    block at {0}: first tri {1}, corners {2}, right {3}", sB, Count[sB][2], Count[sB][0], Count[sB][1] );
				}
				int nVtxRight = Compiled.Where( kv => Seen.Contains( kv.Key ) ).Sum( kv => kv.Value );
				nMeshes++;
				bool bWhole = nRight == nCorners && nVtxRight == nVtx;
				if( bWhole ) nWhole++;
				Console.WriteLine( "  {0}: corners {1}, right {2}, unplaced {3}; compiled vertices {4}, matched {5}{6}", sName, nCorners, nRight, nUnplaced, nVtx, nVtxRight, bWhole ? " WHOLE" : "" );
			}
			Console.WriteLine( "lmuvemu: {0} meshes with lightmap UVs, {1} whole, {2} not emulated", nMeshes, nWhole, nSkipped );
			return 0;
		}
	}
}

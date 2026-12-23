//////////////////////////////////////////////////////////////////////////////////////
// PasmLmUV.cs - the lightmap UVs pasm makes for an object mesh, bit for bit.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// pasm never reads an object's lightmap UVs from its .ape: CompileDlg.cpp (an entry with
// APE_ENTRY_FLAGS_LIGHTMAPUV) calls KongToMLMesh.cpp GenerateLMSTs on the kong mesh, before
// the mesh is compiled: CLightMapGen::InitWithKongData (LightMapGen.cpp 900-926; one
// volume, no matrix, so bStaticUV is off and MtxR never used), Build( NULL, TRUE ) ->
// CRadiosity::BuildUVsOnly (PartitionWorld's triangle normals, BuildConnectivityData)
// -> GenerateLightMaps( TRUE ) (sample size 2, a 16 x 16 map to start) ->
// AllocateLightMapForVolume (LightingSolution.cpp 2223-2700).  The UVs come from the
// kong vertices' positions, which are the .ape's own, in model space: a rigid segment's
// mesh holds them in its bone's space, and several model floats give one bone float, so
// which of them the .ape holds moves the UVs a float step or two while the mesh's
// positions stay the same.
// Only the materials of kong segment 0 get them (KongToMLMesh.cpp 870-930 walks
// paSegs[0] alone); every segment's triangles are clustered and placed, every material
// (pasm.exe forces them all lit on this path, whatever their flags: see Emulate).
// The float details are pasm.exe's (0x44BF48-0x44C5D0): vDelta stored as floats, Dot
// (0x42C680) summed z, y, x in the x87 register (53 bits), t rounded to a float before
// it is divided by nH, s + x + 0.5 divided by nW in the register and rounded once.
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/21/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.Linq;

namespace Unpasm {

	static class PasmLmUV {
		// One kong corner: the .ape vertex it was copied from and the lightmap UV pasm gives it...
		public class Corner {
			public int Seg, Vert;
			public float X, Y, Z;
			public float U, V;
			public bool Written;		// (kong segment 0: KongToMLMesh writes it)
			// (where its cluster put it: the cluster's snapped minimum, its place, the map's size and the two scaled axes)
			public float[] Min, V0, V1;
			public int PX, PY, NW, NH;

			// The UV pasm gives this corner at another position in the same cluster (0x44C52D-0x44C5C3)...
			public void At( float x, float y, float z, out float u, out float v ) {
				double dx = F( (double)x - Min[0] ), dy = F( (double)y - Min[1] ), dz = F( (double)z - Min[2] );
				float fT = F( ((dz * V1[2] + dy * V1[1]) + dx * V1[0]) + (double)PY + 0.5 );
				u = F( (((dz * V0[2] + dy * V0[1]) + dx * V0[0]) + (double)PX + 0.5) / NW );
				v = F( (double)fT / NH );
			}
		}

		class Tri {
			public Corner[] C = new Corner[3];
			public bool HasLM, Written;
			public float Nx, Ny, Nz, CenX, CenY, CenZ, Radius;
			public Tri[] Edge = new Tri[3];
			public int EdgeMatches;
			public bool Toggle;
			public Tri Next;
		}

		static readonly HashSet<int> s_Translucent = new HashSet<int> { 2, 5, 8, 16, 18, 20, 21, 22, 23, 29, 30, 31 };	// (KongDef.cpp _IsTranslucent)

		static float F( double d ) { return (float)d; }

		// The kong materials of one .ape segment in pasm's order (equal materials merged, KongDef.cpp AddMatToSeg's order),
		// each as the .ape materials whose triangles it holds...
		static bool s_bKongLOD = Environment.GetEnvironmentVariable( "UNPASM_SPHKONG" ) == "4";		// (lab, sphemu: pasm's own: alike only at one LOD)
		public static List<ApeMaterial> KongFlat( ApeSegment s ) { if( Environment.GetEnvironmentVariable( "UNPASM_SPHKONG" ) == "3" ) return s.Materials.Select( ( m, i ) => new { m, i, At = s.Materials.FindIndex( z => z.LODIndex == m.LODIndex && LmData._KindKey( z ) == LmData._KindKey( m ) ) } ).OrderBy( q => q.At ).ThenBy( q => q.i ).Select( q => q.m ).ToList(); List<List<ApeMaterial>> K = _KongMtls( s ); return Environment.GetEnvironmentVariable( "UNPASM_SPHKONG" ) == "2" ? s.Materials.Select( m => (int)m.LODIndex ).Distinct().OrderBy( n => n ).SelectMany( n => K.SelectMany( L => L.Where( m => (int)m.LODIndex == n ) ) ).ToList() : K.SelectMany( L => L ).ToList(); }
		static List<List<ApeMaterial>> _KongMtls( ApeSegment s ) {
			List<List<ApeMaterial>> L = new List<List<ApeMaterial>>();
			List<string> Keys = new List<string>();
			foreach( ApeMaterial m in s.Materials ) {
				string sKey = LmData._KindKey( m ) + (s_bKongLOD ? "/" + m.LODIndex : "");
				int nHave = Keys.IndexOf( sKey );
				if( nHave >= 0 ) { L[nHave].Add( m ); continue; }
				bool bT = s_Translucent.Contains( m.Commands.ShaderNum );
				int nAt = L.Count;
				for( int j = 0; j < L.Count; j++ ) {
					ApeMaterial t = L[j][0];
					bool bTT = s_Translucent.Contains( t.Commands.ShaderNum );
					if( bT ? (bTT && m.Commands.OrderNum > t.Commands.OrderNum) : (bTT || m.Commands.OrderNum > t.Commands.OrderNum) ) { nAt = j; break; }
				}
				L.Insert( nAt, new List<ApeMaterial> { m } );
				Keys.Insert( nAt, sKey );
			}
			return L;
		}

#if LMTOOLS
		public static int[] SplitTest;
		public static bool SplitDone;
		public static int[] MoveTest;
		public static Dictionary<int, int[]> PermTest;
		public static List<List<float[][]>> LastGroups;
		public static List<int> LastGroupSeg;
		public static int EdgeDiag = Environment.GetEnvironmentVariable( "UNPASM_LMUVEDGE" ) != null ? int.Parse( Environment.GetEnvironmentVariable( "UNPASM_LMUVEDGE" ) ) : -1;
		public static int KongGroupSize( ApeFile f, int g ) { int n = 0; foreach( ApeSegment Seg in f.Segments ) foreach( List<ApeMaterial> G in _KongMtls( Seg ) ) { if( n++ == g ) return G.Sum( m => (int)m.NumIndices / 3 ); } return 0; }
		public static int KongGroupCount( ApeFile f ) { return f.Segments.Sum( Seg => _KongMtls( Seg ).Count ); }
#endif
		static bool _ZeroArea( Corner a, Corner b, Corner c ) {
			Func<Corner, Corner, bool> Short = ( p, q ) => { double x = F( p.X - q.X ), y = F( p.Y - q.Y ), z = F( p.Z - q.Z ); return F( x * x + y * y + z * z ) < 0.00000001f; };
			return Short( a, b ) || Short( b, c ) || Short( c, a );
		}

		// Every kong corner of the mesh with its lightmap UV; null (and why) where the mesh is not one this follows (a segment
		// of several bones, split by pasm in ways not emulated here)...
		public static List<Corner> Emulate( ApeFile f, out string sWhy ) {
			sWhy = null;
			List<Tri> Tris = new List<Tri>();
			List<Corner> All = new List<Corner>();
			List<List<Tri>> Groups = new List<List<Tri>>();
			List<int> GroupSeg = new List<int>();
			for( int s = 0; s < f.Segments.Count; s++ ) {
				ApeSegment Seg = f.Segments[s];
				// (one bone for the whole segment, or none: one kong segment)
				HashSet<int> Bones = new HashSet<int>();
				foreach( ApeVert v in Seg.Verts ) {
					for( int w = 0; w < (int)v.NumWeights && w < 4; w++ ) if( v.Weight[w] != 0 ) Bones.Add( (int)v.BoneIndex[w] );
				}
				if( Seg.Skinned != 0 && Bones.Count > 1 ) { sWhy = "segment " + s + " has " + Bones.Count + " bones"; return null; }
				foreach( List<ApeMaterial> Group in _KongMtls( Seg ) ) {
					// (pasm.exe's object path is not the source's: InitWithKongData (0x447660) calls AddVolumeKongMesh (0x446B10) with
					// a last argument of 1 that skips the LMG_StaticallyLightMaterial test and makes every material lightmapped
					// (0x446C00-0x446C7D: no DO_NOT_LM, NO_DRAW or ADD shader left out), and GenerateLMSTs (0x423839-0x423A04)
					// writes every material of segment 0 with no flag test)
					ApeMaterial m0 = Group[0];
					bool bHasLM = true;
					bool bWritten = s == 0;
					List<Tri> Own = new List<Tri>();
					foreach( ApeMaterial m in Group ) {
						for( int k = 0; k + 2 < (int)m.NumIndices; k += 3 ) {
							Corner[] c = new Corner[3];
							for( int j = 0; j < 3; j++ ) {
								int nV = (int)Seg.Indices[(int)m.FirstIndex + k + j];
								Vec3 p = Seg.Verts[nV].Pos;
								c[j] = new Corner { Seg = s, Vert = nV, X = p.X, Y = p.Y, Z = p.Z, Written = bWritten };
							}
							if( _ZeroArea( c[0], c[1], c[2] ) ) continue;
							Own.Add( new Tri { C = c, HasLM = bHasLM, Written = bWritten } );
						}
					}
					// (two-sided: the back faces, v1 v0 v2, after the material's triangles)
					if( m0.Layers.Count > 0 && m0.Layers[0].TwoSided != 0 ) {
						int n = Own.Count;
						for( int i = 0; i < n; i++ ) {
							Corner[] o = Own[i].C;
							Func<Corner, Corner> Dup = x => new Corner { Seg = x.Seg, Vert = x.Vert, X = x.X, Y = x.Y, Z = x.Z, Written = x.Written };
							Own.Add( new Tri { C = new[] { Dup( o[1] ), Dup( o[0] ), Dup( o[2] ) }, HasLM = bHasLM, Written = bWritten } );
						}
					}
					Groups.Add( Own );
					GroupSeg.Add( s );
				}
			}
#if LMTOOLS
			// (lmuvsplit's test: the last triangles of kong material SplitTest[0] from SplitTest[1] on walked after material SplitTest[2],
			// as a kong material of its own would be (one the compiled mesh merged by the lightmap flags, MLMesh::AddMaterial)...)
			SplitDone = false;
			if( SplitTest != null && SplitTest[0] < Groups.Count && SplitTest[2] < Groups.Count && SplitTest[1] < Groups[SplitTest[0]].Count ) {
				List<Tri> g = Groups[SplitTest[0]], Tail = g.GetRange( SplitTest[1], g.Count - SplitTest[1] );
				g.RemoveRange( SplitTest[1], g.Count - SplitTest[1] );
				Groups.Insert( SplitTest[2] + 1, Tail );
				SplitDone = true;
			}
			// (each kong material's triangles' corners as walked before any test: lmuvclimb's packets)
			LastGroups = Groups.Select( g => g.Select( t => t.C.Select( c => new[] { c.X, c.Y, c.Z } ).ToArray() ).ToList() ).ToList();
			LastGroupSeg = GroupSeg;
			// (lmuvclimb's orders: kong material g's triangles in the order PermTest[g] gives...)
			if( PermTest != null ) {
				foreach( KeyValuePair<int, int[]> kv in PermTest ) {
					if( kv.Key >= Groups.Count || kv.Value.Length != Groups[kv.Key].Count ) continue;
					List<Tri> g = Groups[kv.Key];
					Groups[kv.Key] = kv.Value.Select( i => g[i] ).ToList();
				}
			}
			// (lmuvmove's test: triangle MoveTest[1] of kong material MoveTest[0] moved to place MoveTest[2] in it...)
			if( MoveTest != null && MoveTest[0] < Groups.Count && MoveTest[1] < Groups[MoveTest[0]].Count && MoveTest[2] < Groups[MoveTest[0]].Count ) {
				List<Tri> g = Groups[MoveTest[0]];
				Tri t = g[MoveTest[1]];
				g.RemoveAt( MoveTest[1] );
				g.Insert( MoveTest[2], t );
				SplitDone = true;
			}
#endif
			foreach( List<Tri> g in Groups ) Tris.AddRange( g );
			foreach( Tri t in Tris ) All.AddRange( t.C );
			if( Tris.Count == 0 ) return All;
			_Bounds( Tris );
			_Normals( Tris );
			_Connect( Tris );
			_Allocate( Tris );
			return All;
		}

		static string _Key( Vec3 p, float u, float v ) {
			return _Bits( p.X ) + "," + _Bits( p.Y ) + "," + _Bits( p.Z ) + "," + _Bits( u ) + "," + _Bits( v );
		}
		static int _Bits( float f ) { return FBits.Of( f ); }
		static string _UV( float u, float v ) { return _Bits( u ) + "," + _Bits( v ); }
		static float _Step( float f, int n ) {
			if( n == 0 ) return f;
			int i = f == 0 ? 0 : _Bits( f );
			long o = i >= 0 ? i : (long)int.MinValue - i;
			o += n;
			int r = (int)(o >= 0 ? o : (long)int.MinValue - o);
			return FBits.To( r );
		}

		// The model-space positions of kong segment 0's vertices that give the compiled lightmap UVs: a vertex whose corners'
		// UVs are not among the compiled ones at its place (bone-space position and first UV set) is moved, a float step at a
		// time, to the nearest position that still gives its bone-space position and gives every one of its corners a
		// compiled UV; again until nothing moves (a move can change a cluster's corner)...
		// (returns the vertices moved; nLeft: those still wrong with none found)
		public static bool Fit = true;		// (--nolmuvfit)
		public static int FitReach = 8, FitLine = 1 << 16;
		public static int Fitted, FitLeft;
		// Segment 0's model-to-bone transform...
		static Func<Vec3, Vec3> _ToBone( XbMesh m ) {
			XbSeg Seg = m.Segs[0];
			bool bBone = Seg.BoneMtxCount >= 1 && Seg.BoneMtxIndex[0] < m.Bones.Count;
			Mtx43 M2B = bBone ? m.Bones[Seg.BoneMtxIndex[0]].ModelToBone : new Mtx43();
			return p => bBone ? Decompile.PasmToBone( M2B, p ) : p;
		}

		// The compiled lightmap UVs by place (position and first UV set)...
		static Dictionary<string, HashSet<string>> _ByPlace( XbMesh m ) {
			Dictionary<string, HashSet<string>> ByPlace = new Dictionary<string, HashSet<string>>();
			for( int b = 0; b < m.VBs.Count; b++ ) {
				XbVB VB = m.VBs[b];
				if( VB.LMOffset == 0 || VB.LMTCCount == 0 ) continue;
				for( int i = 0; i < VB.VtxCount; i++ ) {
					XbMesh.Vertex v = m.GetVertex( b, i );
					string sKey = _Key( v.Pos, v.U[0], v.V[0] );
					HashSet<string> H;
					if( !ByPlace.TryGetValue( sKey, out H ) ) ByPlace[sKey] = H = new HashSet<string>();
					H.Add( _UV( v.LMU[0], v.LMV[0] ) );
				}
			}
			return ByPlace;
		}

		// The places of a material's copies (CopyOrder, --nolmcopyorder): a triangle on the same corners as one before it in its material
		// (gomcbldd_00: a block of 8 faces and its copy, 4 of the copies on the first block's vertices) brings in no vertex, so the
		// master's first uses do not place it, and the collision data holds it only to its packet's order; but pasm's lightmap
		// clusters follow BuildConnectivityData's first-come edge links, so where each copy stands decides which copy joins which
		// neighbour (gomcbldd_00: 564 of 810 corners with the master's lightmap UVs; the copies of mtl 7 as one block after the
		// first: 810).  Every set of places for a material's copies that keeps them in their order and each collision packet's
		// faces in the packet's order is tried (up to CopyOrderTries emulations), the one with the most corners right kept where the
		// stripper still draws the material's compiled list and strips from it (StripOrder.DrawsAs, on the master's vertices the
		// lightmap UVs give)...
		public static bool CopyOrder = true;
		public static int CopyOrderTries = 120000, CopyOrdered;
		public static int PlaceCopies( ApeFile f, XbMesh m ) {
			if( !CopyOrder || f.Segments.Count == 0 || f.Segments.Count != m.Segs.Count || !Has( m ) ) return 0;
			Func<Vec3, Vec3> ToBone = _ToBone( m );
			// (the master's vertices by place and lightmap UVs)
			Dictionary<string, int[]> VBOf = new Dictionary<string, int[]>();
			for( int b = 0; b < m.VBs.Count; b++ ) {
				XbVB VB = m.VBs[b];
				if( VB.LMOffset == 0 || VB.LMTCCount == 0 ) continue;
				for( int i = 0; i < VB.VtxCount; i++ ) {
					XbMesh.Vertex v = m.GetVertex( b, i );
					VBOf[_Key( v.Pos, v.U[0], v.V[0] ) + "|" + _UV( v.LMU[0], v.LMV[0] )] = new[] { b, i };
				}
			}
			Func<int> Score = () => {
				string sWhy;
				List<Corner> All = Emulate( f, out sWhy );
				if( All == null ) return -1;
				int n = 0;
				foreach( Corner c in All ) {
					if( !c.Written ) continue;
					ApeVert av = f.Segments[c.Seg].Verts[c.Vert];
					if( VBOf.ContainsKey( _Key( ToBone( new Vec3( c.X, c.Y, c.Z ) ), av.U[0], av.V[0] ) + "|" + _UV( c.U, c.V ) ) ) n++;
				}
				return n;
			};
			int nBase = Score();
			int nCorners = 0;
			{ string sWhy; List<Corner> All = Emulate( f, out sWhy ); if( All == null ) return 0; nCorners = All.Count( c => c.Written ); }
#if LMTOOLS
			if( Environment.GetEnvironmentVariable( "UNPASM_LMUVDIAG" ) != null ) Console.WriteLine( "  lmcopyorder: {0}: corners right {1} of {2}", m.Name, nBase, nCorners );
#endif
			if( nBase < 0 || nBase == nCorners ) return 0;
			// (each collision packet's faces as stored, by their corners' places from the collision triangle's first corner)
			Func<Vec3, string> PK = v => Math.Round( v.X, 3 ).ToString( System.Globalization.CultureInfo.InvariantCulture ) + "," + Math.Round( v.Y, 3 ).ToString( System.Globalization.CultureInfo.InvariantCulture ) + "," + Math.Round( v.Z, 3 ).ToString( System.Globalization.CultureInfo.InvariantCulture );
			Dictionary<string, long> PacketOf = new Dictionary<string, long>();
			Dictionary<long, List<string>> PacketSeq = new Dictionary<long, List<string>>();
			foreach( XbCollTri t in m.CollTris.OrderBy( t => t.Order ) ) {
				string sK = PK( m.GetVertex( t.VB, t.Idx[0] ).Pos ) + "|" + PK( m.GetVertex( t.VB, t.Idx[2] ).Pos ) + "|" + PK( m.GetVertex( t.VB, t.Idx[1] ).Pos );
				long n = ((long)t.Tree << 40) | ((long)t.Node << 16) | (uint)t.Packet;
				PacketOf[sK] = n;
				List<string> L; if( !PacketSeq.TryGetValue( n, out L ) ) PacketSeq[n] = L = new List<string>();
				L.Add( sK );
			}
			// (the master's faces by their corners' places: the vertex sets on each)
			Dictionary<string, HashSet<string>> FacesOn = new Dictionary<string, HashSet<string>>();
			foreach( XbMaterial Mtl in m.Materials ) foreach( XbCluster c in Mtl.Clusters ) {
				foreach( int[] F in m.Triangles( c ) ) {
					string sK = string.Join( "|", F.Select( i => PK( m.GetVertex( c.VB, i ).Pos ) ).OrderBy( x => x, StringComparer.Ordinal ) );
					HashSet<string> H; if( !FacesOn.TryGetValue( sK, out H ) ) FacesOn[sK] = H = new HashSet<string>();
					H.Add( c.VB + ":" + string.Join( ",", F.OrderBy( i => i ) ) );
				}
			}
			int nChanged = 0;
			ApeSegment Seg = f.Segments[0];
			foreach( List<ApeMaterial> Group in _KongMtls( Seg ) ) {
				// (a kong material of one .ape material, one-sided, every triangle with area: its triangles are the walk's)
				if( Group.Count != 1 ) continue;
				ApeMaterial am = Group[0];
				if( am.Layers.Count > 0 && am.Layers[0].TwoSided != 0 ) continue;
				int nTris = (int)am.NumIndices / 3;
				if( nTris < 2 ) continue;
				uint[][] T = Enumerable.Range( 0, nTris ).Select( t => new[] { Seg.Indices[(int)am.FirstIndex + t * 3], Seg.Indices[(int)am.FirstIndex + t * 3 + 1], Seg.Indices[(int)am.FirstIndex + t * 3 + 2] } ).ToArray();
				Func<uint, string> CK = i => PK( ToBone( Seg.Verts[(int)i].Pos ) );
				Func<uint, Corner> CC = i => new Corner { X = Seg.Verts[(int)i].Pos.X, Y = Seg.Verts[(int)i].Pos.Y, Z = Seg.Verts[(int)i].Pos.Z };
				if( T.Any( t => _ZeroArea( CC( t[0] ), CC( t[1] ), CC( t[2] ) ) ) ) continue;
				string[] Key = T.Select( t => CK( t[0] ) + "|" + CK( t[1] ) + "|" + CK( t[2] ) ).ToArray();
				// (copies: on the same corners as triangles before them, more of them than the master has faces on different vertices
				// there (gomcbldd_00 mtl 7: 13 and its copy 17 each on vertices of their own, placed by their first uses; 65 and 69 both on
				// 293, 294, 295: 69 free))
				Func<string, string> SetOf = sK => string.Join( "|", sK.Split( '|' ).OrderBy( x => x, StringComparer.Ordinal ) );
				List<int> Copies = new List<int>();
				foreach( IGrouping<string, int> G in Enumerable.Range( 0, nTris ).GroupBy( t => Key[t] ) ) {
					HashSet<string> On;
					int nDistinct = FacesOn.TryGetValue( SetOf( G.Key ), out On ) ? On.Count : 1;
					int nFree = G.Count() - Math.Max( 1, nDistinct );
					if( nFree > 0 ) Copies.AddRange( G.Skip( G.Count() - nFree ) );
				}
				Copies.Sort();
#if LMTOOLS
				if( Copies.Count > 0 && Environment.GetEnvironmentVariable( "UNPASM_LMUVDIAG" ) != null ) Console.WriteLine( "  lmcopyorder: {0}: a material of {1} triangles, copies {2}", m.Name, nTris, string.Join( " ", Copies ) );
#endif
				if( Copies.Count == 0 || Copies.Count > 6 ) continue;
				List<int> Rest = Enumerable.Range( 0, nTris ).Where( t => !Copies.Contains( t ) ).ToList();
				HashSet<string> Mine = new HashSet<string>( Key );
				Func<int[], bool> PacketsKept = Q => {
					Dictionary<long, int> At = new Dictionary<long, int>();
					foreach( int t in Q ) {
						long n;
						if( !PacketOf.TryGetValue( Key[t], out n ) ) continue;
						int k; At.TryGetValue( n, out k );
						List<string> L = PacketSeq[n];
						while( k < L.Count && !Mine.Contains( L[k] ) ) k++;
						if( k >= L.Count || L[k] != Key[t] ) return false;
						At[n] = k + 1;
					}
					return true;
				};
				uint[] Was = Seg.Indices.Skip( (int)am.FirstIndex ).Take( nTris * 3 ).ToArray();
				Action<int[]> Put = Q => { for( int q = 0; q < Q.Length; q++ ) for( int k = 0; k < 3; k++ ) Seg.Indices[(int)am.FirstIndex + q * 3 + k] = T[Q[q]][k]; };
				int nBest = Score();
				int[] Best = null;
				// (the copies by collision packet: a packet keeps its own in their order, copies of different packets may stand in any order)
				List<List<int>> Chains = Copies.GroupBy( t => { long n; return PacketOf.TryGetValue( Key[t], out n ) ? n : -1 - (long)t; } ).Select( G => G.ToList() ).ToList();
				int[] Slots = new int[Copies.Count], SlotTri = new int[Copies.Count], ChainAt = new int[Chains.Count];
				int nTried = 0;
				Action<int, int> Rec = null;
				Rec = ( k, nFrom ) => {
					if( nTried >= CopyOrderTries || nBest == nCorners ) return;
					if( k == Copies.Count ) {
						int[] Q = new int[nTris];
						int r = 0, c = 0;
						for( int q = 0; q < nTris; q++ ) Q[q] = (c < Copies.Count && Slots[c] == q) ? SlotTri[c++] : Rest[r++];
						if( !PacketsKept( Q ) ) return;
						Put( Q );
						nTried++;
						int n = Score();
						if( n > nBest ) {
							bool bDraws = _DrawsAsMaster( f, m, am, ToBone, VBOf );
#if LMTOOLS
							if( n == nCorners && Environment.GetEnvironmentVariable( "UNPASM_LMUVDIAG" ) != null ) Console.WriteLine( "  lmcopyorder:   {0} right, stripper {1} ({2}): {3}", n, bDraws ? "draws as compiled" : "not as compiled", s_DrawWhy, string.Join( " ", Q ) );
#endif
							if( bDraws ) { nBest = n; Best = Q; }
						}
						return;
					}
					for( int q = nFrom; q <= nTris - (Copies.Count - k); q++ ) {
						Slots[k] = q;
						for( int ch = 0; ch < Chains.Count; ch++ ) {
							if( ChainAt[ch] >= Chains[ch].Count ) continue;
							SlotTri[k] = Chains[ch][ChainAt[ch]++];
							Rec( k + 1, q + 1 );
							ChainAt[ch]--;
						}
					}
				};
				Rec( 0, 0 );
				if( Best != null ) {
					Put( Best );
					nChanged++;
#if LMTOOLS
					if( Environment.GetEnvironmentVariable( "UNPASM_LMUVDIAG" ) != null ) Console.WriteLine( "  lmcopyorder: {0}: a material's {1} copies placed again ({2} orders): corners right {3} of {4}: {5}", m.Name, Copies.Count, nTried, nBest, nCorners, string.Join( " ", Best ) );
#endif
				} else {
					for( int q = 0; q < Was.Length; q++ ) Seg.Indices[(int)am.FirstIndex + q] = Was[q];
				}
			}
			CopyOrdered += nChanged;
			return nChanged;
		}
		// (does the stripper draw the compiled list and strips of the material from its triangles as walked, on the master's vertices
		// that the emulated lightmap UVs pick: false where a corner has none or no compiled list holds those faces)
		static string s_DrawWhy;
		static bool _DrawsAsMaster( ApeFile f, XbMesh m, ApeMaterial am, Func<Vec3, Vec3> ToBone, Dictionary<string, int[]> VBOf ) {
			s_DrawWhy = "";
			string sWhy;
			List<Corner> All = Emulate( f, out sWhy );
			if( All == null ) return false;
			// (the material's corners: Emulate walks the kong materials in order, so find this one's run by its vertices in segment 0)
			ApeSegment Seg = f.Segments[0];
			int nTris = (int)am.NumIndices / 3;
			Dictionary<int, Corner> ByVert = new Dictionary<int, Corner>();
			List<int[]> P = new List<int[]>();
			int nVB = -1;
			// (corners of the material's triangles in order: All holds each triangle's corners in the walk; match them by vertex run)
			for( int i = 0; i + nTris * 3 <= All.Count; i += 3 ) {
				bool bAt = true;
				for( int k = 0; k < nTris * 3 && bAt; k++ ) if( All[i + k].Seg != 0 || All[i + k].Vert != (int)Seg.Indices[(int)am.FirstIndex + k] ) bAt = false;
				if( !bAt ) continue;
				for( int t = 0; t < nTris; t++ ) {
					int[] F = new int[3];
					for( int k = 0; k < 3; k++ ) {
						Corner c = All[i + t * 3 + k];
						ApeVert av = Seg.Verts[c.Vert];
						int[] bi;
						if( !VBOf.TryGetValue( _Key( ToBone( new Vec3( c.X, c.Y, c.Z ) ), av.U[0], av.V[0] ) + "|" + _UV( c.U, c.V ), out bi ) ) { s_DrawWhy = "a corner on no vertex"; return false; }
						if( nVB >= 0 && bi[0] != nVB ) return false;
						nVB = bi[0];
						F[k] = bi[1];
					}
					P.Add( F );
				}
				break;
			}
			if( P.Count != nTris ) { s_DrawWhy = "material not found in the walk"; return false; }
			Func<int[], string> SetKey = a => string.Join( ",", a.OrderBy( v => v ) );
			List<string> Want = P.Select( SetKey ).OrderBy( x => x ).ToList();
			foreach( XbMaterial Mtl in m.Materials ) {
				foreach( XbCluster c in Mtl.Clusters ) {
					if( c.VB != nVB ) continue;
					List<int[]> VT = m.Triangles( c );
					if( VT.Count != P.Count || !VT.Select( SetKey ).OrderBy( x => x ).SequenceEqual( Want ) ) continue;
					List<int[]> ListFaces = VT.Take( c.ListTriCount ).ToList(), StripFaces = VT.Skip( c.ListTriCount ).ToList();
					s_DrawWhy = "list at " + c.ListStart;
					if( P.Count * 3 < 36 ) return StripFaces.Count == 0 && Enumerable.Range( 0, P.Count ).All( t => P[t].SequenceEqual( ListFaces[t] ) );
					return StripOrder.DrawsAs( P, ListFaces, StripFaces );
				}
			}
			s_DrawWhy = "no compiled list with those faces";
			return false;
		}

		// Does the mesh hold lightmap UVs pasm made (a vertex buffer with them)?
		public static bool Has( XbMesh m ) {
			return m.VBs.Exists( vb => vb.LMOffset != 0 && vb.LMTCCount > 0 );
		}

		// Segment 0's vertices whose corners all have compiled UVs as they stand, held there: a move is allowed only where every
		// corner keeps a compiled UV (SphereFit.Allow).  Unpin() lets go...
		static Dictionary<int, List<Corner>> s_Pinned;
		static Dictionary<int, HashSet<string>> s_PinWant;
		public static int Right, Wrong;		// (Pin's count of segment 0's vertices: all corners right, not)
		public static void Pin( ApeFile f, XbMesh m ) {
			s_Pinned = null; s_PinWant = null;
			Right = Wrong = 0;
			if( f.Segments.Count == 0 || f.Segments.Count != m.Segs.Count ) return;
			string sWhy;
			List<Corner> All = Emulate( f, out sWhy );
			if( All == null ) return;
			Func<Vec3, Vec3> ToBone = _ToBone( m );
			Dictionary<string, HashSet<string>> ByPlace = _ByPlace( m );
			s_Pinned = new Dictionary<int, List<Corner>>();
			s_PinWant = new Dictionary<int, HashSet<string>>();
			foreach( IGrouping<int, Corner> G in All.Where( c => c.Written && c.Min != null ).GroupBy( c => c.Vert ) ) {
				ApeVert av = f.Segments[0].Verts[G.Key];
				HashSet<string> Want;
				if( !ByPlace.TryGetValue( _Key( ToBone( av.Pos ), av.U[0], av.V[0] ), out Want ) ) continue;
				if( !G.All( c => Want.Contains( _UV( c.U, c.V ) ) ) ) { Wrong++; continue; }
				Right++;
				s_Pinned[G.Key] = G.ToList();
				s_PinWant[G.Key] = Want;
			}
		}
		public static void Unpin() { s_Pinned = null; s_PinWant = null; }
		public static bool Allows( int nSeg, int nVert, float[] q ) {
			if( s_Pinned == null || nSeg != 0 ) return true;
			List<Corner> L;
			if( !s_Pinned.TryGetValue( nVert, out L ) ) return true;
			HashSet<string> Want = s_PinWant[nVert];
			return L.All( c => { float u, v; c.At( q[0], q[1], q[2], out u, out v ); return Want.Contains( _UV( u, v ) ); } );
		}

		static List<int[]> s_Offsets;
		static List<int[]> _Offsets() {
			if( s_Offsets != null ) return s_Offsets;
			List<int[]> L = new List<int[]>();
			for( int dx = -FitReach; dx <= FitReach; dx++ ) {
				for( int dy = -FitReach; dy <= FitReach; dy++ ) {
					for( int dz = -FitReach; dz <= FitReach; dz++ ) if( dx != 0 || dy != 0 || dz != 0 ) L.Add( new[] { dx, dy, dz } );
				}
			}
			s_Offsets = L.OrderBy( d => Math.Max( Math.Abs( d[0] ), Math.Max( Math.Abs( d[1] ), Math.Abs( d[2] ) ) ) ).ThenBy( d => Math.Abs( d[0] ) + Math.Abs( d[1] ) + Math.Abs( d[2] ) )
				.ThenBy( d => d[0] ).ThenBy( d => d[1] ).ThenBy( d => d[2] ).ToList();
			return s_Offsets;
		}
		public static int FitPositions( ApeFile f, XbMesh m, out int nLeft ) {
			nLeft = 0;
			if( f.Segments.Count == 0 || f.Segments.Count != m.Segs.Count ) return 0;
			Func<Vec3, Vec3> ToBone = _ToBone( m );
			Dictionary<string, HashSet<string>> ByPlace = _ByPlace( m );
			if( ByPlace.Count == 0 ) return 0;
			ApeSegment Ape = f.Segments[0];
			int nMoved = 0;
			HashSet<int> Moved = new HashSet<int>();
			for( int nRound = 0; nRound < 4; nRound++ ) {
				string sWhy;
				List<Corner> All = Emulate( f, out sWhy );
				if( All == null ) return nMoved;
				Dictionary<int, List<Corner>> ByVert = new Dictionary<int, List<Corner>>();
				foreach( Corner c in All ) {
					if( !c.Written || c.Min == null ) continue;
					List<Corner> L;
					if( !ByVert.TryGetValue( c.Vert, out L ) ) ByVert[c.Vert] = L = new List<Corner>();
					L.Add( c );
				}
				int nHere = 0;
				nLeft = 0;
				foreach( KeyValuePair<int, List<Corner>> kv in ByVert.OrderBy( kv => kv.Key ) ) {
					ApeVert av = Ape.Verts[kv.Key];
					Vec3 pBone = ToBone( av.Pos );
					HashSet<string> Want;
					if( !ByPlace.TryGetValue( _Key( pBone, av.U[0], av.V[0] ), out Want ) ) continue;
					Func<float, float, float, bool> Gives = ( x, y, z ) => kv.Value.All( c => { float u, v; c.At( x, y, z, out u, out v ); return Want.Contains( _UV( u, v ) ); } );
					if( Gives( av.Pos.X, av.Pos.Y, av.Pos.Z ) ) continue;
					// (nearest first: the largest step, then the sum of steps, then x, y, z)
					bool bFound = false;
					foreach( int[] d in _Offsets() ) {
						Vec3 q = new Vec3( _Step( av.Pos.X, d[0] ), _Step( av.Pos.Y, d[1] ), _Step( av.Pos.Z, d[2] ) );
						Vec3 b = ToBone( q );
						if( b.X != pBone.X || b.Y != pBone.Y || b.Z != pBone.Z ) continue;
						if( !Gives( q.X, q.Y, q.Z ) ) continue;
						av.Pos = q;
						bFound = true;
						break;
					}
					// (a coordinate far finer than its bone-space float, e.g. a door's y near 0 beside a bone offset of 14.5: along
					// one axis at a time as far as the bone-space position holds (it is monotone in each), the nearest value that puts
					// the corners' U right and the nearest that puts their V right, on one axis or two)
					if( !bFound ) {
						Vec3 p0 = av.Pos;
						float[] a0 = { p0.X, p0.Y, p0.Z };
						Func<float[], Vec3> V3 = a => new Vec3( a[0], a[1], a[2] );
						Func<float[], int, bool> Part = ( a, nPart ) => kv.Value.All( c => { float u, v; c.At( a[0], a[1], a[2], out u, out v ); string sPart = nPart == 0 ? _Bits( u ) + "," : "," + _Bits( v ); return Want.Any( w => nPart == 0 ? w.StartsWith( sPart ) : w.EndsWith( sPart ) ); } );
						// (a part is right where some compiled pair at the place has it)
						Func<float[], bool> Same = a => { Vec3 b = ToBone( V3( a ) ); return b.X == pBone.X && b.Y == pBone.Y && b.Z == pBone.Z; };
						float[][,] Best = new float[3][,];
						float?[,] afFix = new float?[3, 2];
						int[,] anFix = new int[3, 2];
						for( int j = 0; j < 3; j++ ) {
							for( int nDir = -1; nDir <= 1; nDir += 2 ) {
								for( int k = 1; k <= FitLine; k++ ) {
									float[] a = (float[])a0.Clone();
									a[j] = _Step( a0[j], nDir * k );
									if( !Same( a ) ) break;
									for( int nPart = 0; nPart < 2; nPart++ ) {
										if( (afFix[j, nPart] == null || k < anFix[j, nPart]) && Part( a, nPart ) ) { afFix[j, nPart] = a[j]; anFix[j, nPart] = k; }
									}
								}
							}
						}
						int nBest = int.MaxValue;
						float[] aBest = null;
						for( int ju = 0; ju < 3; ju++ ) {
							for( int jv = 0; jv < 3; jv++ ) {
								float[] a = (float[])a0.Clone();
								int nCost = 0;
								if( afFix[ju, 0] != null ) { a[ju] = afFix[ju, 0].Value; nCost += anFix[ju, 0]; }
								if( afFix[jv, 1] != null ) {
									if( jv == ju && afFix[ju, 0] != null && afFix[jv, 1].Value != a[ju] ) continue;
									a[jv] = afFix[jv, 1].Value; nCost += jv == ju && afFix[ju, 0] != null ? 0 : anFix[jv, 1];
								}
								if( nCost >= nBest || !Same( a ) || !Gives( a[0], a[1], a[2] ) ) continue;
								nBest = nCost; aBest = a;
							}
						}
						if( aBest != null ) { av.Pos = V3( aBest ); bFound = true; }
					}
					if( bFound ) { nHere++; Moved.Add( kv.Key ); }
					else nLeft++;
				}
				nMoved = Moved.Count;
				if( nHere == 0 ) break;
			}
			return nMoved;
		}

		// AssignLightsToTri: each triangle's box centre and radius...
		static void _Bounds( List<Tri> Tris ) {
			foreach( Tri t in Tris ) {
				float x0 = t.C[0].X, y0 = t.C[0].Y, z0 = t.C[0].Z, x1 = x0, y1 = y0, z1 = z0;
				for( int j = 1; j < 3; j++ ) {
					x0 = Math.Min( x0, t.C[j].X ); y0 = Math.Min( y0, t.C[j].Y ); z0 = Math.Min( z0, t.C[j].Z );
					x1 = Math.Max( x1, t.C[j].X ); y1 = Math.Max( y1, t.C[j].Y ); z1 = Math.Max( z1, t.C[j].Z );
				}
				t.CenX = F( (double)F( (double)x0 + x1 ) * 0.5 ); t.CenY = F( (double)F( (double)y0 + y1 ) * 0.5 ); t.CenZ = F( (double)F( (double)z0 + z1 ) * 0.5 );
				double ox = F( x1 - t.CenX ), oy = F( y1 - t.CenY ), oz = F( z1 - t.CenZ );
				t.Radius = F( Math.Sqrt( F( ox * ox + oy * oy + oz * oz ) ) );
			}
		}

		// PartitionWorld: the unit face normal from the corners' float edges...
		static void _Normals( List<Tri> Tris ) {
			foreach( Tri t in Tris ) {
				Corner a = t.C[0], b = t.C[1], c = t.C[2];
				double e0x = F( (double)b.X - a.X ), e0y = F( (double)b.Y - a.Y ), e0z = F( (double)b.Z - a.Z );
				double e1x = F( (double)c.X - a.X ), e1y = F( (double)c.Y - a.Y ), e1z = F( (double)c.Z - a.Z );
				double nx = F( e0y * e1z - e0z * e1y ), ny = F( e0z * e1x - e0x * e1z ), nz = F( e0x * e1y - e0y * e1x );
				float fMag2 = F( nx * nx + ny * ny + nz * nz );
				if( fMag2 != 0 ) {
					float fMag = F( 1.0 / Math.Sqrt( fMag2 ) );		// (fsqrt, then 1.0f / it in the register: 0x455422)
					t.Nx = F( nx * fMag ); t.Ny = F( ny * fMag ); t.Nz = F( nz * fMag );
				} else {
					t.Nx = (float)nx; t.Ny = (float)ny; t.Nz = (float)nz;
				}
			}
		}

		// BuildConnectivityData (LMCONNECTIVITY_FAST off) with EdgeMatch / VtxEqual (LightingSolution.h 576-640)...
		static bool _VtxEqual( Corner a, Corner b ) {
			return Math.Abs( (double)a.X - b.X ) < 0.01f && Math.Abs( (double)a.Y - b.Y ) < 0.01f && Math.Abs( (double)a.Z - b.Z ) < 0.01f;
		}
		static void _Connect( List<Tri> Tris ) {
			for( int i = 0; i < Tris.Count; i++ ) {
				Tri p = Tris[i];
				for( int j = i + 1; j < Tris.Count && p.EdgeMatches < 3; j++ ) {
					Tri q = Tris[j];
					float fD = F( (double)p.Radius + q.Radius );
					if( Math.Abs( (double)p.CenX - q.CenX ) > fD || Math.Abs( (double)p.CenY - q.CenY ) > fD || Math.Abs( (double)p.CenZ - q.CenZ ) > fD ) continue;
					int nNum = 0;
					int[] m0 = new int[2], m1 = new int[2];
					for( int a = 0; a < 3 && nNum < 2; a++ ) {
						for( int b = 0; b < 3; b++ ) {
							if( _VtxEqual( p.C[a], q.C[b] ) ) { m0[nNum] = a; m1[nNum] = b; nNum++; break; }
						}
					}
					if( nNum != 2 ) continue;
#if LMTOOLS
					if( EdgeDiag >= 0 && (i == EdgeDiag || j == EdgeDiag) ) Console.WriteLine( "    lmedge: {0} edge {1} <- {2} edge {3} (matches {4}, {5})", i, _EdgeOf( m0 ), j, _EdgeOf( m1 ), p.EdgeMatches + 1, q.EdgeMatches + 1 );
#endif
					p.Edge[_EdgeOf( m0 )] = q; p.EdgeMatches++;
					q.Edge[_EdgeOf( m1 )] = p; q.EdgeMatches++;
				}
			}
		}
		static int _EdgeOf( int[] m ) {
			if( (m[0] == 0 && m[1] == 1) || (m[1] == 0 && m[0] == 1) ) return 0;
			if( (m[0] == 1 && m[1] == 2) || (m[1] == 1 && m[0] == 2) ) return 1;
			return 2;
		}

		// FindST's axis (>=)...
		static int _Axis( Tri t ) {
			float ax = Math.Abs( t.Nx ), ay = Math.Abs( t.Ny ), az = Math.Abs( t.Nz );
			return (ax >= ay && ax >= az) ? 0 : ((ay >= ax && ay >= az) ? 1 : 2);
		}

		static void _Neighbours( Tri t, Tri Orig, int nAxis, List<Tri> Out ) {
			for( int i = 0; i < 3; i++ ) {
				Tri q = t.Edge[i];
				if( q == null ) continue;
				double fDot = ((double)Orig.Nz * q.Nz + (double)Orig.Ny * q.Ny) + (double)Orig.Nx * q.Nx;
				if( !q.Toggle && fDot > 0.9f && q.HasLM && _Axis( q ) == nAxis ) {
					Out.Add( q );
					q.Toggle = true;
					_Neighbours( q, Orig, nAxis, Out );
				}
			}
		}

		// AllocLMapBlock: the lowest place a w x h block fits along the map's skyline...
		static bool _AllocBlock( int[] anAlloc, int w, int h, out int x, out int y, int nW, int nH ) {
			int best = nH;
			x = y = 0;
			if( w > nW || h > nH ) return false;
			for( int i = 0; i <= nW - w; i++ ) {
				int best2 = 0, j;
				for( j = 0; j < w; j++ ) {
					if( anAlloc[i + j] >= best ) break;
					if( anAlloc[i + j] > best2 ) best2 = anAlloc[i + j];
				}
				if( j == w ) { x = i; y = best = best2; }
			}
			if( best + h > nH ) return false;
			for( int i = 0; i < w; i++ ) anAlloc[x + i] = best + h;
			return true;
		}

		static float _Round3( float v ) {
			return F( (double)(int)(((double)v + (double)0.0005f) * 1000.0) * (double)0.001f );
		}

		// GenerateLightMaps( TRUE ) for the one volume: AllocateLightMapForVolume, again from the start with a bigger map
		// (or sample size) whenever a cluster does not fit...
		static void _Allocate( List<Tri> Tris ) {
			int nW = 16, nH = 16;
			float fSampleSize = 2.0f;
			int[] anAlloc = new int[1024];
			while( !_AllocateOnce( Tris, anAlloc, ref nW, ref nH, ref fSampleSize ) ) {
				if( nW < 1024 || nH < 1024 ) {
					if( nW > nH && nH < 1024 ) nH <<= 1;
					else nW <<= 1;
				} else {
					fSampleSize = F( (double)fSampleSize * 2.0 );
				}
				Array.Clear( anAlloc, 0, Math.Min( nW, anAlloc.Length ) );
			}
		}

		static bool _AllocateOnce( List<Tri> Tris, int[] anAlloc, ref int nW, ref int nH, ref float fSampleSize ) {
			float fOO = F( 1.0 / fSampleSize );
			foreach( Tri t in Tris ) { t.Toggle = false; t.Next = null; }
			// (clusters: neighbours on the same FindST axis within 0.9 of the first triangle, depth first)
			List<Tri> Heads = new List<Tri>();
			foreach( Tri t in Tris ) {
				if( t.Toggle || !t.HasLM ) continue;
				t.Toggle = true;
				List<Tri> N = new List<Tri>();
				_Neighbours( t, t, _Axis( t ), N );
				Tri p = t;
				foreach( Tri q in N ) { p.Next = q; p = q; }
				p.Next = null;
				Heads.Add( t );
			}
			foreach( Tri Head in Heads ) {
				float[] mn = { Head.C[0].X, Head.C[0].Y, Head.C[0].Z }, mx = (float[])mn.Clone();
				for( Tri t = Head; t != null; t = t.Next ) {
					for( int j = 0; j < 3; j++ ) {
						float[] p = { t.C[j].X, t.C[j].Y, t.C[j].Z };
						for( int a = 0; a < 3; a++ ) {
							if( p[a] < mn[a] ) mn[a] = p[a];
							if( p[a] > mx[a] ) mx[a] = p[a];
						}
					}
				}
				for( int a = 0; a < 3; a++ ) { mx[a] = _Round3( mx[a] ); mn[a] = _Round3( mn[a] ); }
				for( int a = 0; a < 3; a++ ) mn[a] = F( Math.Floor( (double)mn[a] * fOO ) * fSampleSize );
				if( Math.Abs( mn[2] ) < 0.000001f ) mn[2] = 0.0f;
				for( int a = 0; a < 3; a++ ) mx[a] = F( Math.Ceiling( (double)mx[a] * fOO ) * fSampleSize );
				int[] Size = new int[3];
				for( int a = 0; a < 3; a++ ) Size[a] = (int)(uint)(((double)mx[a] - mn[a]) * fOO) + 5;
				float[] v0 = new float[3], v1 = new float[3];
				// (the head's axis as FindST's, >=: pasm.exe 0x44C1FC-0x44C2C3; the source's strict > is not what was built)
				int w, h, nAxis = _Axis( Head );
				if( nAxis == 0 ) { w = Size[1]; h = Size[2]; v0[1] = fOO; v1[2] = fOO; }
				else if( nAxis == 1 ) { w = Size[0]; h = Size[2]; v0[0] = fOO; v1[2] = fOO; }
				else { w = Size[0]; h = Size[1]; v0[0] = fOO; v1[1] = fOO; }
				if( w > nW ) { float fS = F( (double)nW / w ); for( int a = 0; a < 3; a++ ) v0[a] = F( (double)v0[a] * fS ); w = nW; }
				if( h > nH ) { float fS = F( (double)nH / h ); for( int a = 0; a < 3; a++ ) v1[a] = F( (double)v1[a] * fS ); h = nH; }
				if( w < 6 ) { float fS = F( 6.0 / w ); for( int a = 0; a < 3; a++ ) v0[a] = F( (double)v0[a] * fS ); w = 6; }
				if( h < 6 ) { float fS = F( 6.0 / h ); for( int a = 0; a < 3; a++ ) v1[a] = F( (double)v1[a] * fS ); h = 6; }
				int x, y;
				if( !_AllocBlock( anAlloc, w, h, out x, out y, nW, nH ) ) return false;
#if LMTOOLS
				if( Environment.GetEnvironmentVariable( "UNPASM_LMUVCLUST" ) != null ) {
					int nTris = 0; for( Tri t = Head; t != null; t = t.Next ) nTris++;
					List<string> Mem = new List<string>(); for( Tri t = Head; t != null; t = t.Next ) Mem.Add( Tris.IndexOf( t ) + "[" + string.Join( ";", t.C.Select( c => c.X.ToString( "R" ) + "," + c.Y.ToString( "R" ) + "," + c.Z.ToString( "R" ) ) ) + "]e" + string.Join( ",", t.Edge.Select( q => q == null ? "-" : Tris.IndexOf( q ).ToString() ) ) );
					Console.WriteLine( "    lmcluster: map {0}x{1} head tri {2} axis {6}: {7} tris, block {8}x{9} at {10},{11}: {12}", nW, nH, Tris.IndexOf( Head ), 0, 0, 0, nAxis, nTris, w, h, x, y, string.Join( " ", Mem ) );
				}
#endif
				for( Tri t = Head; t != null; t = t.Next ) {
					foreach( Corner c in t.C ) {
						c.Min = mn; c.V0 = v0; c.V1 = v1; c.PX = x; c.PY = y; c.NW = nW; c.NH = nH;
						c.At( c.X, c.Y, c.Z, out c.U, out c.V );
					}
				}
			}
			return true;
		}
	}
}

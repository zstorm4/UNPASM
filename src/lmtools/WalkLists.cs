//////////////////////////////////////////////////////////////////////////////////////
// WalkLists.cs - lmtools walklists: what a source of whole triangles ("#! walk") will give every compiled list, before pasm: its triangles cut
//   by the clipper's port (core\PasmClip.cs) and filed by volume, then each list checked as KindOrder.Right does a source of pieces.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// walklists <mst> <folder of .wld> <out folder> [<world>...] [-v]: <out>\<world>.tsv as "wldkinds -strips", a line a world printed
//////////////////////////////////////////////////////////////////////////////////////
// Modification History:
//
// Date     Who         Description
// -------- ----------  --------------------------------------------------------------
// 12/24/26 3DS port    Created.
//////////////////////////////////////////////////////////////////////////////////////

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {
	static class WalkLists {
		// The pieces, one segment a volume, each source material's in the order pasm files them; a two-sided one's backs, cut for themselves,
		// after its fronts (Both: the materials that hold them already)...
		public static ApeFile Cut( ApeFile f, byte[] aWorld, HashSet<ApeMaterial> Both ) {
			var C = new PasmClip( aWorld ); var Out = new ApeFile(); var Segs = new SortedDictionary<int, ApeSegment>();
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) {
				bool bTwo = m.Layers.Count > 0 && m.Layers[0].TwoSided != 0;
				var Mine = new Dictionary<int, ApeMaterial>(); var Idx = new Dictionary<int, List<uint>>();
				for( int nPass = 0; nPass < (bTwo ? 2 : 1); nPass++ ) for( int i = 0; i + 2 < m.NumIndices; i += 3 ) {
					ApeVert[] x = Enumerable.Range( 0, 3 ).Select( k => sg.Verts[(int)sg.Indices[(int)m.FirstIndex + i + k]] ).ToArray();
					PasmClip.Vert[] t = x.Select( v => new PasmClip.Vert { P = v.Pos, A = new[] { v.Norm.X, v.Norm.Y, v.Norm.Z, v.U[0], v.V[0], v.A } } ).ToArray();
					Vec3 fn = PasmClip.FaceNormal( t );
					if( nPass == 1 ) {
						t = new[] { t[1], t[0], t[2] }.Select( v => new PasmClip.Vert { P = v.P, A = v.A.Select( ( a, k ) => k < 3 ? -a : a ).ToArray() } ).ToArray(); fn = new Vec3( -fn.X, -fn.Y, -fn.Z );
					}
					foreach( PasmClip.Piece p in C.Clip( t, fn ) ) {
						ApeSegment s; ApeMaterial q;
						if( !Segs.TryGetValue( p.Vol, out s ) ) Segs[p.Vol] = s = new ApeSegment { Name = string.Format( "vol{0:D2}", p.Vol ), Unused = sg.Unused };
						if( !Mine.TryGetValue( p.Vol, out q ) ) { Mine[p.Vol] = q = LmWalk.Copy( m ); Idx[p.Vol] = new List<uint>(); s.Materials.Add( q ); if( bTwo ) Both.Add( q ); }
						foreach( PasmClip.Vert v in p.V ) {
							BinWriter W = new BinWriter(); x[0].Write( W ); ApeVert a = ApeVert.Read( new ApeReader( W.ToArray() ) );
							a.Pos = v.P; a.Norm = new Vec3( v.A[0], v.A[1], v.A[2] ); a.U[0] = v.A[3]; a.V[0] = v.A[4]; a.A = v.A[5];
							Idx[p.Vol].Add( (uint)s.Verts.Count ); s.Verts.Add( a );
						}
					}
				}
				foreach( var kv in Mine ) { ApeSegment s = Segs[kv.Key]; kv.Value.FirstIndex = (uint)s.Indices.Count; kv.Value.NumIndices = (uint)Idx[kv.Key].Count; s.Indices.AddRange( Idx[kv.Key] ); }
			}
			Out.Name = f.Name; Out.Segments.AddRange( Segs.Values );
			return Out;
		}

		public static int Run( string[] asArgs ) {
			KindOrder.s_bSay = asArgs.Contains( "-v" ); asArgs = asArgs.Where( x => x != "-v" ).ToArray(); Directory.CreateDirectory( asArgs[3] );
			var Want = new HashSet<string>( asArgs.Skip( 4 ), StringComparer.OrdinalIgnoreCase );
			using( Mst M = new Mst( asArgs[1] ) ) foreach( MstEntry e in M.Entries.Where( x => x.Ext == "wld" && (Want.Count == 0 || Want.Contains( x.Base )) ) ) {
				string sFile = Path.Combine( asArgs[2], e.Base.ToLowerInvariant() + ".wld" ); if( !File.Exists( sFile ) ) continue;
				XbWorld w = XbWorld.Read( M, e ); KindOrder.Both.Clear();
				ApeFile f = Cut( ApeFile.Read( File.ReadAllBytes( sFile ) ), M.Read( e ), KindOrder.Both );
				using( var Tsv = new StreamWriter( Path.Combine( asArgs[3], e.Base.ToLowerInvariant() + ".tsv" ) ) ) Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Strips( f, w, Tsv, e.Base.ToLowerInvariant() ) );
				Console.WriteLine( "{0}: {1}", e.Base, KindOrder.Undrawn( f, w ) );
			}
			return 0;
		}
	}
}

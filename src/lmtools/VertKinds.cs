//////////////////////////////////////////////////////////////////////////////////////
// VertKinds.cs - vertkinds: who made each vertex colour of a compiled world, the artist or pasm's bake.
//
// Author: 3DS port
//////////////////////////////////////////////////////////////////////////////////////
// pasm overwrites a world vertex's colour only where its material is statically lit and has APE_MAT_FLAGS_VERT_RADIOSITY
// (ApeToWorldFile.cpp 1291); every other world vertex compiles to the source's own colour.  The compiled material does not
// keep that flag (KongDef.cpp 1261 leaves it out of the ML compare too, so one compiled material can hold both), so it is
// taken triangle by triangle from the recovered source...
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
using System.Text;

namespace Unpasm {
	static class VertKinds {
		// (the source's kinds of a triangle: 1 = vertex radiosity, 2 = not)
		static Dictionary<string, int> _Source( ApeFile f, bool bTex ) {
			var K = new Dictionary<string, int>();
			foreach( ApeSegment sg in f.Segments ) foreach( ApeMaterial m in sg.Materials ) {
				uint nFlags = m.Flags | m.Commands.Flags;
				foreach( ApeLayer l in m.Layers.Take( (int)Math.Max( 1, m.LayersUsed ) ) ) nFlags |= l.Commands.Flags;
				int n = (nFlags & Decompile.MAT_VERT_RADIOSITY) != 0 && (nFlags & 1) == 0 ? 1 : 2;
				string sTex = bTex && m.Layers.Count > 0 ? (m.Layers[0].Texnames[ApeLayer.TEXTURE_DIFFUSE] ?? "").ToLowerInvariant() + "|" : "";
				for( int i = (int)m.FirstIndex; i + 2 < m.FirstIndex + m.NumIndices; i += 3 ) {
					string k = sTex + LmData.TriKey( sg.Verts[(int)sg.Indices[i]].Pos, sg.Verts[(int)sg.Indices[i + 1]].Pos, sg.Verts[(int)sg.Indices[i + 2]].Pos );
					int h; K[k] = n | (K.TryGetValue( k, out h ) ? h : 0);
				}
			}
			return K;
		}

		// vertkinds <mst> <folder of .wld sources> <out.tsv> [<world>...]: a line for each vertex buffer of each volume mesh:
		// world, mesh, buffer, its vertices' kinds as runs (<count><kind> ...): V = pasm's vertex radiosity, L = lightmapped,
		// A = additive, P = unlit, N = no drawn triangle's.  A vertex two kinds use is V if one of them is.  A triangle the source has not takes its
		// material's usual kind; with -strict U...
		public static int Run( string[] asArgs ) {
			bool bStrict = asArgs.Contains( "-strict" );
			var Only = new HashSet<string>( asArgs.Skip( 4 ).Where( x => x != "-strict" ), StringComparer.OrdinalIgnoreCase );
			using( Mst M = new Mst( asArgs[1] ) )
			using( StreamWriter W = new StreamWriter( asArgs[3] ) ) {
				W.NewLine = "\n";
				foreach( MstEntry e in M.Entries.Where( x => x.Ext == "wld" && (Only.Count == 0 || Only.Contains( x.Base )) ).OrderBy( x => x.Base, StringComparer.OrdinalIgnoreCase ) ) {
					ApeFile f = ApeFile.Read( File.ReadAllBytes( Path.Combine( asArgs[2], e.Base + ".wld" ) ) );
					var KT = _Source( f, true ); var K = _Source( f, false );
					XbWorld w = XbWorld.Read( M, e );
					var Tris = new SortedDictionary<char, int>(); var Verts = new SortedDictionary<char, int>();
					int nNone = 0, nBoth = 0, nShared = 0, nMixed = 0;
					for( int v = 0; v < w.Meshes.Count; v++ ) {
						XbMesh Mesh = w.Meshes[v];
						char[][] Kinds = Mesh.VBs.Select( x => Enumerable.Repeat( 'N', x.VtxCount ).ToArray() ).ToArray();
						foreach( XbMaterial m in Mesh.Materials ) {
							bool bAdd = Shaders.Surface[m.SurfaceShader].Name.StartsWith( "ADD_" );
							string sTex = (m.Layers[0] == null ? "" : m.Layers[0].Name ?? "").ToLowerInvariant() + "|";
							var L = new List<Tuple<int, int[], char>>(); int nV = 0, nP = 0;
							foreach( XbCluster c in m.Clusters ) foreach( int[] t in Mesh.Triangles( c ) ) {
								char ch = m.LightMaps.Count > 0 ? 'L' : bAdd ? 'A' : '?';
								if( ch == '?' ) {
									string k = LmData.TriKey( Mesh.GetVertex( c.VB, t[0] ).Pos, Mesh.GetVertex( c.VB, t[1] ).Pos, Mesh.GetVertex( c.VB, t[2] ).Pos );
									int n;
									if( !KT.TryGetValue( sTex + k, out n ) && !K.TryGetValue( k, out n ) ) nNone++;
									else if( n == 3 ) { nBoth++; ch = 'V'; }
									else { ch = n == 1 ? 'V' : 'P'; if( n == 1 ) nV++; else nP++; }
								}
								L.Add( Tuple.Create( c.VB, t, ch ) );
							}
							if( nV > 0 && nP > 0 ) nMixed++;
							if( bStrict ) L = L.Select( x => x.Item3 == '?' ? Tuple.Create( x.Item1, x.Item2, 'U' ) : x ).ToList();
							foreach( var x in L ) {
								char ch = x.Item3 == '?' ? (nV >= nP && nV > 0 ? 'V' : 'P') : x.Item3;
								int n; Tris[ch] = (Tris.TryGetValue( ch, out n ) ? n : 0) + 1;
								foreach( int i in x.Item2 ) {
									char h = Kinds[x.Item1][i];
									if( h != 'N' && h != ch && (h == 'V' || ch == 'V') ) nShared++;
									if( h == 'N' || ch == 'V' ) Kinds[x.Item1][i] = ch;
								}
							}
						}
						for( int b = 0; b < Kinds.Length; b++ ) {
							StringBuilder S = new StringBuilder();
							for( int i = 0; i < Kinds[b].Length; ) {
								int j = i; while( j < Kinds[b].Length && Kinds[b][j] == Kinds[b][i] ) j++;
								S.Append( j - i ).Append( Kinds[b][i] ).Append( ' ' ); int n; Verts[Kinds[b][i]] = (Verts.TryGetValue( Kinds[b][i], out n ) ? n : 0) + j - i; i = j;
							}
							W.WriteLine( "{0}\t{1}\t{2}\t{3}", e.Base, v, b, S.ToString().TrimEnd() );
						}
					}
					Console.WriteLine( "{0,-14} triangles {1}; vertices {2}; not in the source {3}, both kinds there {4}, vertices of both {5}, materials of both {6}", e.Base,
						string.Join( " ", Tris.Select( x => x.Key + " " + x.Value ) ), string.Join( " ", Verts.Select( x => x.Key + " " + x.Value ) ), nNone, nBoth, nShared, nMixed );
				}
			}
			return 0;
		}
	}
}

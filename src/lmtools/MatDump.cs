using System;
using System.IO;
using System.Linq;

namespace Unpasm {
	// lmtools matdump <.wld or .ape source> <texture>: the source's materials that name a texture, with what pasm makes their shader and masks from...
	static class MatDump {
		public static int Run( string[] asArgs ) {
			ApeFile f = ApeFile.Read( File.ReadAllBytes( asArgs[1] ) );
			foreach( ApeSegment sg in f.Segments ) for( int i = 0; i < sg.Materials.Count; i++ ) {
				ApeMaterial m = sg.Materials[i]; if( !m.Layers.Any( l => l.Texnames.Any( t => (t ?? "").ToLowerInvariant() == asArgs[2] ) ) ) continue;
				Console.WriteLine( "{0}.{1}: shader {2} flags {3:x}/{4:x} order {5} layers {6} tris {7}", sg.Name, i, m.Commands.ShaderNum, m.Flags, m.Commands.Flags, m.Commands.OrderNum, m.LayersUsed, m.NumIndices / 3 );
				for( int k = 0; k < m.LayersUsed; k++ ) { ApeLayer l = m.Layers[k]; Console.WriteLine( "   layer {0}: {1}; two-sided {2} shininess {3} strength {4} emissive {5}/{6} {7} specular {8} alpha x{9} ID {10}", k, string.Join( " ", l.Texnames.Select( ( t, n ) => string.IsNullOrEmpty( t ) ? "" : n + "=" + t ).Where( t => t != "" ) ), l.TwoSided, l.Shininess, l.ShinStr, l.Commands.UseEmissiveColor, l.Commands.EmissiveMotifID, l.SelfIllumRGB, l.Commands.UseSpecularColor, l.UnitAlphaMultiplier, l.Commands.ID ); }
			}
			return 0;
		}
	}
}
namespace Unpasm {
	// lmtools onelayer <mst>: compiled materials whose layer 1 is the very texture instance of layer 0 (the art had one layer under a two-layer shader)...
	static class OneLayer {
		public static int Run( string[] asArgs ) {
			int nAll = 0, nWas = 0;
			using( Mst M = new Mst( asArgs[1] ) ) foreach( MstEntry e in M.Entries.Where( x => x.Ext == "wld" || x.Ext == "ape" ) ) {
				var Ms = new System.Collections.Generic.List<XbMesh>(); if( e.Ext == "wld" ) Ms.AddRange( XbWorld.Read( M, e ).Meshes ); else { try { Ms.Add( XbMesh.Read( M, e ) ); } catch( Exception ) { continue; } }
				for( int v = 0; v < Ms.Count; v++ ) for( int m = 0; m < Ms[v].Materials.Count; m++ ) {
					XbMaterial x = Ms[v].Materials[m]; if( x.Layers[0] == null || x.Layers[1] == null ) continue; nAll++;
					if( x.Layers[0].Offset != x.Layers[1].Offset ) { if( x.Layers[0].Name == x.Layers[1].Name ) Console.WriteLine( "  {0} {1}.{2}: {3} twice, two instances", e.Base, v, m, x.Layers[0].Name ); continue; }
					nWas++; Console.WriteLine( "  {0} {1}.{2}: {3} once for both", e.Base, v, m, x.Layers[0].Name );
				}
			}
			Console.WriteLine( "{0} two-layer materials, {1} with one instance", nAll, nWas ); return 0;
		}
	}
}

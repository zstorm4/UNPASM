// A2Lab.cs - mesh agent 2's experiments on the triangle order NvTriStrip was given (lmtools a2 ...)...
//
// Modification History:
// 12/19/26 unpasm      Created.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class A2Lab {
		public static int Run( string[] asArgs ) {
			switch( asArgs[1] ) {
			case "dump":	return _Dump( asArgs );
			case "strip":	return _Strip( asArgs );
			case "shadervar":	return _ShaderVar( asArgs );
			}
			Console.Error.WriteLine( "lmtools a2 dump <raw .ape> | strip <faces file>" );
			return 1;
		}

		// Every display list of a compiled mesh as text a script can read: vertices' positions, the list's faces, the
		// strips' indices as stored, the collision triangles with packet and order.  a2 dump <raw .ape>
		static int _Dump( string[] asArgs ) {
			XbMesh m = XbMesh.Read( File.ReadAllBytes( asArgs[2] ), uint.MaxValue );
			var Inv = System.Globalization.CultureInfo.InvariantCulture;
			for( int v = 0; v < m.VBs.Count; v++ ) {
				XbVB VB = m.VBs[v];
				Console.WriteLine( "vb {0} {1} {2} {3}", v, VB.VtxCount, VB.BytesPerVertex, VB.InfoIndex );
				for( int i = 0; i < VB.VtxCount; i++ ) {
					int n = (int)VB.Offset + i * VB.BytesPerVertex;
					Console.WriteLine( "v {0} {1} {2} {3} {4} {5}", v, i, BitConverter.ToSingle( m.Data, n + VB.OffsetPos ).ToString( "R", Inv ), BitConverter.ToSingle( m.Data, n + VB.OffsetPos + 4 ).ToString( "R", Inv ),
						BitConverter.ToSingle( m.Data, n + VB.OffsetPos + 8 ).ToString( "R", Inv ), BitConverter.ToString( m.Data, n, VB.BytesPerVertex ).Replace( "-", "" ) );
				}
			}
			for( int nMtl = 0; nMtl < m.Materials.Count; nMtl++ ) {
				XbMaterial Mtl = m.Materials[nMtl];
				for( int nCl = 0; nCl < Mtl.Clusters.Count; nCl++ ) {
					XbCluster c = Mtl.Clusters[nCl];
					ushort[] anIB = m.IBs[c.IB];
					Console.WriteLine( "cluster {0} {1} seg {2} vb {3} lod {4} part {5} liststart {6} avg {7} {8} {9} shader {10}", nMtl, nCl, c.Seg, c.VB, c.LOD, c.Part, c.ListStart,
						Mtl.AveragePos.X.ToString( "R", Inv ), Mtl.AveragePos.Y.ToString( "R", Inv ), Mtl.AveragePos.Z.ToString( "R", Inv ), Mtl.SurfaceShader );
					Console.WriteLine( "list {0}", string.Join( " ", Enumerable.Range( 0, c.ListTriCount * 3 ).Select( i => anIB[c.ListStart + i] ) ) );
					foreach( XbStrip s in c.Strips ) {
						Console.WriteLine( "strip {0} {1}", s.Start, string.Join( " ", Enumerable.Range( 0, s.TriCount + 2 ).Select( i => anIB[s.Start + i] ) ) );
					}
				}
			}
			foreach( XbCollTri t in m.CollTris ) {
				Console.WriteLine( "coll seg {0} vb {1} node {2} packet {3} order {4} idx {5} {6} {7} mask {8} type {9}", t.Seg, t.VB, t.Node, t.Packet, t.Order, t.Idx[0], t.Idx[1], t.Idx[2], t.Mask, t.Type );
			}
			return 0;
		}

		// Copies of a source .ape with every material given shader number n (0..<count>), one layer, and the base layer's
		// environment slot named: what does this pasm make of each?  a2 shadervar <in .ape> <out folder> <prefix> <count> <env texture> [<layers>]
		static int _ShaderVar( string[] asArgs ) {
			int nCount = int.Parse( asArgs[5] );
			int nLayers = asArgs.Length > 7 ? int.Parse( asArgs[7] ) : 1;
			for( int n = 0; n < nCount; n++ ) {
				ApeFile f = ApeFile.Read( File.ReadAllBytes( asArgs[2] ) );
				string sName = asArgs[4] + n.ToString( "00" );
				f.Name = sName;
				foreach( ApeSegment s in f.Segments ) foreach( ApeMaterial m in s.Materials ) {
					m.Commands.ShaderNum = n;
					m.LayersUsed = (uint)nLayers;
					for( int i = 0; i < m.Layers.Count; i++ ) m.Layers[i].Commands.ShaderNum = n;
					m.Layers[0].Texnames[ApeLayer.TEXTURE_ENVIRONMENT] = asArgs[6] == "-" ? "" : asArgs[6];
					if( nLayers == 2 ) { m.Layers[1].Textured = 1; m.Layers[1].Texnames[ApeLayer.TEXTURE_DIFFUSE] = asArgs[6]; m.Layers[0].Texnames[ApeLayer.TEXTURE_ENVIRONMENT] = ""; }
				}
				File.WriteAllBytes( Path.Combine( asArgs[3], sName + ".ape" ), f.Write() );
			}
			return 0;
		}

		// A file of faces (three indices a line, in input order) through the stripper as pasm calls it: the list and
		// the strips that come out.  a2 strip <faces file>
		static int _Strip( string[] asArgs ) {
			List<int> In = new List<int>();
			foreach( string s in File.ReadAllLines( asArgs[2] ) ) {
				string[] a = s.Split( new[] { ' ', ',', '\t' }, StringSplitOptions.RemoveEmptyEntries );
				if( a.Length < 3 ) continue;
				In.Add( int.Parse( a[0] ) ); In.Add( int.Parse( a[1] ) ); In.Add( int.Parse( a[2] ) );
			}
			List<List<int[]>> S;
			List<int[]> L;
			NvStrip.Generate( In.ToArray(), 24, 12, out S, out L );
			Console.WriteLine( "list {0}", string.Join( " ", L.Select( f => f[0] + " " + f[1] + " " + f[2] ) ) );
			foreach( List<int[]> st in S ) Console.WriteLine( "strip {0}", string.Join( " | ", st.Select( f => f[0] + " " + f[1] + " " + f[2] ) ) );
			return 0;
		}
	}
}

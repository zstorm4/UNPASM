// A2Lab.cs - mesh agent 2's experiments on the triangle order NvTriStrip was given (lmtools a2 ...)...
//
// Modification History:
// 12/19/26 Claude      Created.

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
			case "partners":	return _PartnerRuns( asArgs );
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
			int nX87;
			if( int.TryParse( Environment.GetEnvironmentVariable( "A2_X87" ), out nX87 ) ) NvStrip.X87 = nX87;
			NvStrip.Generate( In.ToArray(), 24, 12, out S, out L );
			Console.WriteLine( "list {0}", string.Join( " ", L.Select( f => f[0] + " " + f[1] + " " + f[2] ) ) );
			foreach( List<int[]> st in S ) Console.WriteLine( "strip {0}", string.Join( " | ", st.Select( f => f[0] + " " + f[1] + " " + f[2] ) ) );
			List<List<int>> Idx;
			NvStrip.GenerateIndices( In.ToArray(), 24, 12, out Idx, out L );
			foreach( List<int> st in Idx ) Console.WriteLine( "idx {0}", string.Join( " ", st ) );
			return 0;
		}

		// Do a polygon's two triangles come one right after the other?  Over source .ape files, each material's triangles in
		// their order: pairs of faces across an edge in one plane (normals within 1.5 degrees, each the other's best: as
		// StripInvert._Partners) and how many of them are not next to each other.  a2 partners <APE folder> <names file>...
		static int _PartnerRuns( string[] asArgs ) {
			long nPairs = 0, nApart = 0, nMtls = 0, nMtlsApart = 0;
			foreach( string sLine in File.ReadAllLines( asArgs[3] ) ) {
				string sName = sLine.Trim();
				if( sName.Length == 0 ) continue;
				string sPath = Path.Combine( asArgs[2], sName + ".ape" );
				if( !File.Exists( sPath ) ) continue;
				ApeFile f = ApeFile.Read( File.ReadAllBytes( sPath ) );
				for( int nSeg = 0; nSeg < f.Segments.Count; nSeg++ ) {
					ApeSegment Seg = f.Segments[nSeg];
					for( int nMtl = 0; nMtl < Seg.Materials.Count; nMtl++ ) {
						ApeMaterial M = Seg.Materials[nMtl];
						int N = (int)M.NumIndices / 3;
						if( N < 2 ) continue;
						int[][] F = new int[N][];
						for( int i = 0; i < N; i++ ) F[i] = new[] { (int)Seg.Indices[(int)M.FirstIndex + i * 3], (int)Seg.Indices[(int)M.FirstIndex + i * 3 + 1], (int)Seg.Indices[(int)M.FirstIndex + i * 3 + 2] };
						int[] anP = _Pairs( F, v => Seg.Verts[v].Pos );
						int nP = 0, nA = 0;
						List<string> Apart = new List<string>();
						for( int i = 0; i < N; i++ ) {
							if( anP[i] <= i ) continue;
							nP++;
							if( anP[i] != i + 1 ) { nA++; if( Apart.Count < 8 ) Apart.Add( i + "-" + anP[i] ); }
						}
						nPairs += nP; nApart += nA; nMtls++;
						if( nA > 0 ) nMtlsApart++;
						Console.WriteLine( "{0}\t{1}\t{2}\t{3}\t{4}\t{5}\t{6}", sName, nSeg, nMtl, N, nP, nA, string.Join( " ", Apart ) );
					}
				}
			}
			Console.Error.WriteLine( "partners: {0} materials, {1} pairs, {2} not next to each other ({3} materials with any)", nMtls, nPairs, nApart, nMtlsApart );
			return 0;
		}
		static int[] _Pairs( int[][] F, Func<int, Vec3> Pos ) {
			int N = F.Length;
			double[][] Nrm = new double[N][];
			for( int id = 0; id < N; id++ ) {
				Vec3 a = Pos( F[id][0] ), b = Pos( F[id][1] ), c = Pos( F[id][2] );
				double ux = (double)b.X - a.X, uy = (double)b.Y - a.Y, uz = (double)b.Z - a.Z;
				double vx = (double)c.X - a.X, vy = (double)c.Y - a.Y, vz = (double)c.Z - a.Z;
				double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
				double fLen = Math.Sqrt( nx * nx + ny * ny + nz * nz );
				Nrm[id] = fLen > 0 ? new[] { nx / fLen, ny / fLen, nz / fLen } : new[] { 0.0, 0.0, 0.0 };
			}
			Dictionary<long, List<int>> ByEdge = new Dictionary<long, List<int>>();
			Func<int, int, long> Key = ( a, b ) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
			for( int id = 0; id < N; id++ ) for( int k = 0; k < 3; k++ ) {
				long key = Key( F[id][k], F[id][(k + 1) % 3] );
				List<int> L;
				if( !ByEdge.TryGetValue( key, out L ) ) ByEdge[key] = L = new List<int>();
				L.Add( id );
			}
			int[] anP = new int[N];
			for( int id = 0; id < N; id++ ) {
				anP[id] = -1;
				double fBest = 0.9996;
				for( int k = 0; k < 3; k++ ) foreach( int id2 in ByEdge[Key( F[id][k], F[id][(k + 1) % 3] )] ) {
					if( id2 == id ) continue;
					double fDot = Nrm[id][0] * Nrm[id2][0] + Nrm[id][1] * Nrm[id2][1] + Nrm[id][2] * Nrm[id2][2];
					if( fDot > fBest ) { fBest = fDot; anP[id] = id2; }
				}
			}
			int[] anOut = new int[N];
			for( int id = 0; id < N; id++ ) anOut[id] = anP[id] >= 0 && anP[anP[id]] == id ? anP[id] : -1;
			return anOut;
		}
	}
}

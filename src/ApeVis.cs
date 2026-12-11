// ApeVis.cs : an APE world's vis volumes and cells read back (LmData.SnapCells steps vertices off their planes)...
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Unpasm {

	static class ApeVis {
		const int CELL_BYTES = 4672, MAX_CELLS = 16, MAX_POINTS = 156, MAX_EDGES = 79, MAX_FACES = 26, MAX_DEGREE = 6;

		public class Face { public int[] Points, Edges; public Vec3 Normal, Centroid; }
		public class Cell { public string Name; public List<Vec3> Points = new List<Vec3>(); public List<int[]> Edges = new List<int[]>(); public List<Face> Faces = new List<Face>(); public float Radius; public Vec3 Center; public uint Flags; }
		public class Volume { public List<Cell> Cells = new List<Cell>(); public float Radius; public Vec3 Center; public uint Flags; }

		public static List<Volume> Volumes( ApeFile f ) {
			var List = new List<Volume>();
			foreach( ApeRaw Raw in f.VisVolumes ) {
				ApeReader R = new ApeReader( Raw.Bytes );
				Volume v = new Volume();
				int nCells = (int)R.U32();
				for( int c = 0; c < MAX_CELLS; c++ ) {
					int nStart = R.N;
					if( c < nCells ) {
						v.Cells.Add( _Cell( R ) );
					}
					R.N = nStart + CELL_BYTES;
				}
				v.Radius = R.F32(); v.Center = R.V3(); v.Flags = R.U32();
				List.Add( v );
			}
			return List;
		}

		static Cell _Cell( ApeReader R ) {
			Cell c = new Cell();
			c.Name = R.Str( 32 );
			int nPoints = (int)R.U32();
			for( int i = 0; i < MAX_POINTS; i++ ) {
				Vec3 p = R.V3();
				if( i < nPoints ) c.Points.Add( p );
			}
			int nEdges = (int)R.U32();
			for( int i = 0; i < MAX_EDGES; i++ ) {
				int a = R.U16(), b = R.U16(), nf = (int)R.U32(), f0 = R.U16(), f1 = R.U16();
				R.N += 4;
				if( i < nEdges ) c.Edges.Add( new int[] { a, b, nf, f0, f1 } );
			}
			int nFaces = (int)R.U32();
			for( int i = 0; i < MAX_FACES; i++ ) {
				int nStart = R.N;
				int nDegree = (int)R.U32();
				int[] an = new int[MAX_DEGREE], ae = new int[MAX_DEGREE];
				for( int d = 0; d < MAX_DEGREE; d++ ) an[d] = R.U16();
				for( int d = 0; d < MAX_DEGREE; d++ ) ae[d] = R.U16();
				Face fc = new Face();
				fc.Points = an.Take( Math.Min( nDegree, MAX_DEGREE ) ).ToArray();
				fc.Edges = ae.Take( Math.Min( nDegree, MAX_DEGREE ) ).ToArray();
				fc.Normal = R.V3(); fc.Centroid = R.V3();
				if( i < nFaces ) c.Faces.Add( fc );
				R.N = nStart + 56;
			}
			c.Radius = R.F32(); c.Center = R.V3(); c.Flags = R.U32();
			return c;
		}
	}
}

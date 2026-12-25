		// The volume's segment has an average of its own: every material's corners in pasm's order, each material's triangles as the source has them (not list by
		// list), a two-sided one's backs after its fronts, the undrawn ones too; the count's inverse as the processor's rcpss gives it...
		static float[][] _SegCorners( ApeSegment sg, List<ApeMaterial> Kong, Func<ApeMaterial, IEnumerable<uint>> IdxOf ) {
			var Out = new List<float[]>();
			foreach( ApeMaterial m in Kong ) {
				uint[] I = IdxOf( m ).ToArray(); foreach( uint i in I ) { Vec3 p = sg.Verts[(int)i].Pos; Out.Add( new[] { p.X, p.Y, p.Z } ); }
				if( m.Layers.Count > 0 && m.Layers[0].TwoSided != 0 ) for( int k = 0; k + 2 < I.Length; k += 3 ) foreach( int c in new[] { 1, 0, 2 } ) { Vec3 p = sg.Verts[(int)I[k + c]].Pos; Out.Add( new[] { p.X, p.Y, p.Z } ); }
			}
			return Out.ToArray();
		}
		static void _SegCheck( World x, string sWorld ) {
			var Kong = KindOrder.KongOrder( x.F ); int nOk = 0, nAll = 0; string sNot = "";
			foreach( var g in KindOrder.Materials( x.F, x.W ).GroupBy( a => a.Sg ) ) {
				XbMesh Mesh = x.W.Meshes[g.First().Vol]; ApeSegment sg = g.Key; nAll++; float[][] C = _SegCorners( sg, Kong[sg], m => sg.Indices.GetRange( (int)m.FirstIndex, (int)m.NumIndices ) );
				float fX = 0, fY = 0, fZ = 0, fR = IntelSse.Rcp( (float)C.Length ); foreach( float[] p in C ) { fX = (float)(fX + p[0]); fY = (float)(fY + p[1]); fZ = (float)(fZ + p[2]); }
				Vec3 W = Mesh.Segs[0].Sphere.Pos;
				if( (float)(fX * fR) == W.X && (float)(fY * fR) == W.Y && (float)(fZ * fR) == W.Z ) nOk++; else sNot += string.Format( " mesh {0} ({1:R} {2:R} {3:R} for {4:R} {5:R} {6:R})", g.First().Vol, (float)(fX * fR), (float)(fY * fR), (float)(fZ * fR), W.X, W.Y, W.Z );
			}
			Console.WriteLine( "{0}: segments' averages retail's in {1} of {2} volumes{3}", sWorld, nOk, nAll, sNot );
		}


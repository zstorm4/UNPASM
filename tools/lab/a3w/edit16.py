p='D:/unpasm-source/Output/meshwork/a3w/src/src/core/KindOrder.cs';s=open(p).read()
def r(a,b):
	global s
	assert s.count(a)==1,(s.count(a),a[:70]);s=s.replace(a,b)
r("static _Cut _CutLists( string[][] Face, string[][] Turn, int nFronts ) {\n			var C = new _Cut();","""// (more than one cut can fit: all of one list fronts and all of the other their backs reads the same either way.  Then the one with the
		// most fronts where the source has them now, IsFront: its charts were laid from those)
		static _Cut _CutLists( string[][] Face, string[][] Turn, int nFronts, Func<int, int, bool> IsFront ) {
			_Cut Best = null; int nBest = -1;
			var C = new _Cut();""")
r("					if( bOk ) return C;\n","""					if( !bOk ) continue;
					int nNow = Enumerable.Range( 0, s ).Count( k => IsFront( nA, k ) ) + Enumerable.Range( 0, t ).Count( k => IsFront( 1 - nA, k ) );
					if( nNow > nBest ) { nBest = nNow; Best = C; }
""")
r("""				}
			}
			return null;
		}

		public static string Direct""","""				}
			}
			return Best;
		}

		public static string Direct""")
r("					Cut = _CutLists( Face, Turn, bTwo ? nTris : nTris / 2 );","""					var Now = new HashSet<string>();
					for( int n = 0; n < (bTwo ? nTris : nTris / 2); n++ ) Now.Add( _Wound( sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3]].Pos, sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3 + 1]].Pos, sg.Verts[(int)sg.Indices[(int)m.FirstIndex + n * 3 + 2]].Pos ) );
					Cut = _CutLists( Face, Turn, bTwo ? nTris : nTris / 2, ( j, k ) => { int[] t = L[j].Want[k]; return Now.Contains( _Wound( L[j].Mesh.GetVertex( L[j].C.VB, t[0] ).Pos, L[j].Mesh.GetVertex( L[j].C.VB, t[1] ).Pos, L[j].Mesh.GetVertex( L[j].C.VB, t[2] ).Pos ) ); } );""")
open(p,'w',newline='\n').write(s)

exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
p='lmtools/JointOrder.cs'
s=open(p,encoding='utf-8',newline='').read()
a=s.index("				BinWriter Wm = new BinWriter(); MatOf[k].Write( Wm ); ApeMaterial M = ApeMaterial.Read( new ApeReader( Wm.ToArray() ) ); M.FirstIndex")
s=s[:a]+'''				Orders[k] = Order; Tos[k] = To; foreach( var kv in Pieces ) PiecesOf[kv.Key] = kv.Value;
			}
			{
				var Lk = new List<ApeMaterial>(); foreach( string k in Kinds ) KindOrder.LinkIn( Lk, MatOf[k] ); var NameOf = Kinds.ToDictionary( k => MatOf[k], k => k );
				Func<long, Vec3[]> At = n => { if( n < 0 ) { float[] q = Corner[(int)(-1L - n)]; return new[] { new Vec3( q[0], q[1], q[2] ), new Vec3( q[3], q[4], q[5] ), new Vec3( q[6], q[7], q[8] ) }; } ApeSegment sg = x.F.Segments[(int)(n / 1000000000L)]; ApeMaterial a = sg.Materials[(int)(n / 1000000L % 1000)]; return Enumerable.Range( 0, 3 ).Select( c => sg.Verts[(int)sg.Indices[(int)a.FirstIndex + (int)(n % 1000000L) * 3 + c]].Pos ).ToArray(); };
				_KeyOrder( x, Lk.Select( m => NameOf[m] ).ToList(), MatOf, Orders, Tos, At, sWorld, bSay );
			}
			foreach( string k in Kinds ) {
				List<long> Order = Orders[k]; var Pieces = PiecesOf;
'''+s[a:]
s=s.replace("			int nWhole = 0, nPar = 0, nNoCorner = 0;\n			foreach( string k in Kinds ) {\n","			int nWhole = 0, nPar = 0, nNoCorner = 0; var Orders = new Dictionary<string, List<long>>(); var Tos = new Dictionary<string, Dictionary<long, HashSet<long>>>(); var PiecesOf = new Dictionary<long, List<long>>();\n			foreach( string k in Kinds ) {\n",1)
s=s.replace("		// The world's source as the art had it: one segment",open('../../work/keys_part.cs',encoding='utf-8').read()+"		// The world's source as the art had it: one segment",1)
open(p,'w',encoding='utf-8',newline='').write(s)
ed('core/KindOrder.cs',[("		// Each segment's materials in the order pasm walks them in its volume","		public static void LinkIn( List<ApeMaterial> Seq, ApeMaterial m ) { _Link( Seq, m ); }\n		// Each segment's materials in the order pasm walks them in its volume")])

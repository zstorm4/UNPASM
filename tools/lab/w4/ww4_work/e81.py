exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
p='lmtools/JointOrder.cs'; s=open(p,encoding='utf-8',newline='').read()
i=s.index("					if( !bGood ) Console.WriteLine( \"{0}: the volumes' keys: no order found"); j=s.index("\n",i)+1
s=s[:j]+'''					// (undrawn kinds the keys did not lay: by their vertices' numbers and collision packets alone)
					if( !bGood ) { var FarWas = Tl.Far; Tl.Far = new Dictionary<int, long>(); foreach( string k in Kinds.Where( q => Und( q ) && Tl.Un.ContainsKey( q ) && Orders[q].Count > 0 ).ToList() ) { int nDp; List<long> L = Tl.Undrawn( k, 0, out nDp ); Console.WriteLine( "{0}: undrawn {1}, {2} triangles: {3}", sWorld, MatOf[k].Layers[0].Texnames[0], Orders[k].Count, L == null ? "no order gives their vertices' numbers, " + nDp + " laid" : "in an order that gives their vertices' numbers" ); if( L != null ) Orders[k] = L; } Tl.Far = FarWas; }
'''+s[j:]
s=s.replace("			List<long> _Undrawn( string k, long p0, out int nDeep ) {\n","			public List<long> Undrawn( string k, long p0, out int nDeep ) { if( !m_Hit.ContainsKey( k ) ) m_Hit[k] = Orders[k].ToDictionary( n => n, n => { Vec3[] q = At( n ); return Tch.Of( q[0], q[1], q[2] ); } ); return _Undrawn( k, p0, out nDeep ); }\n			List<long> _Undrawn( string k, long p0, out int nDeep ) {\n",1)
open(p,'w',encoding='utf-8',newline='').write(s)

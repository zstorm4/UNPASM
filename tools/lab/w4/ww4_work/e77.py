exec(open('../../work/e17.py',encoding='utf-8').read().split("ed('core/Recovery")[0])
ed('lmtools/JointOrder.cs',[
("foreach( string q in Kinds ) if( Grp( q ) < Grp( k ) ) Tl.After[k].Add( q );","""foreach( string q in Kinds ) if( Grp( q ) < Grp( k ) ) (Und( q ) != Und( k ) ? Tl.Soft : Tl.After)[k].Add( q );
					if( bSay ) foreach( string k in Kinds.Where( Und ) ) Console.WriteLine( "      undrawn kind {0}: shader {1}, order {2}, place {3} of {4}, {5} triangles, {6} translucent drawn kinds", MatOf[k].Layers[0].Texnames[0], MatOf[k].Commands.ShaderNum, MatOf[k].Commands.OrderNum, Kinds.IndexOf( k ), Kinds.Count, Orders[k].Count, Kinds.Count( q => KindOrder.IsTranslucent( MatOf[q] ) && !Und( q ) ) );"""),
])

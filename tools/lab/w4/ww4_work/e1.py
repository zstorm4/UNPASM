def ed(p,reps):
    s=open(p,encoding='utf-8',newline='').read(); nl='\r\n' if '\r\n' in s else '\n'
    for a,b in reps:
        a=a.replace('\n',nl); b=b.replace('\n',nl)
        assert a in s,(p,a); s=s.replace(a,b,1)
    open(p,'w',encoding='utf-8',newline='').write(s)
ed('core/KindOrder.cs',[('public List<int> From = new List<int>(); }','public List<int> From = new List<int>(); public List<Mat> Src = new List<Mat>(); public List<bool> Back = new List<bool>(); }'),
 ('h[nAt].Item1.From.Add( (int)(n / 3) );','h[nAt].Item1.From.Add( (int)(n / 3) ); h[nAt].Item1.Src.Add( a ); h[nAt].Item1.Back.Add( nPass == 1 );')])
ed('lmtools/Program.cs',[('case "wldkinds":	return WorldKinds.Run( asArgs );','case "wldkinds":	return WorldKinds.Run( asArgs );\n				case "lmjoint":	return JointOrder.Run( asArgs );')])
ed('lmtools/LightPack.cs',[('static bool _Budget(','public static bool _Budget('),('static void _Boxes(','public static void _Boxes('),('static int _Axis(','public static int _Axis(')])

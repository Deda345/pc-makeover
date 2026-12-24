using System; using System.Collections.Generic; using System.Runtime.InteropServices;
public struct RECT{public int L,T,R,B;} public struct PT{public int X,Y;}
[ComImport,Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IDW { void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)]string m,[MarshalAs(UnmanagedType.LPWStr)]string w);
 [return:MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)]string m);
 [return:MarshalAs(UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint i); uint GetMonitorDevicePathCount();
 RECT GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)]string m); void SetBackgroundColor(uint c); uint GetBackgroundColor(); void SetPosition(int p); int GetPosition(); }
[ComImport,Guid("6D5140C1-7436-11CE-8034-00AA006009FA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface ISP { [return:MarshalAs(UnmanagedType.IUnknown)] object QueryService(ref Guid s, ref Guid r); }
[ComImport,Guid("000214E2-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface ISB { void a();void b();void c();void d();void e();void f();void g();void h();void i();void j();void k();void l(); [return:MarshalAs(UnmanagedType.IUnknown)] object QueryActiveShellView(); }
[ComImport,Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IFV { uint GetCurrentViewMode(); void SetCurrentViewMode(uint m); [return:MarshalAs(UnmanagedType.IUnknown)] object GetFolder(ref Guid r);
 IntPtr Item(int i); int ItemCount(uint f); [return:MarshalAs(UnmanagedType.IUnknown)] object Items(uint f, ref Guid r); int GetSelectionMarkedItem(); int GetFocusedItem();
 PT GetItemPosition(IntPtr p); PT GetSpacing(); PT GetDefaultSpacing(); [PreserveSig] int GetAutoArrange(); void SelectItem(int i,uint f);
 void SelectAndPositionItems(uint n,[MarshalAs(UnmanagedType.LPArray)]IntPtr[] a,[MarshalAs(UnmanagedType.LPArray)]PT[] p,uint f); }
[ComImport,Guid("000214E6-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface ISF { void a();void b();void c();void d();void e();void f();void g();void h(); void GetDisplayNameOf(IntPtr p,uint f,IntPtr r); }
public static class Desk {
 [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 [DllImport("shlwapi.dll",CharSet=CharSet.Unicode)] static extern int StrRetToBSTR(IntPtr r,IntPtr p,[MarshalAs(UnmanagedType.BStr)] out string s);
 public static IDW Wall(){ SetProcessDPIAware(); return (IDW)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD"))); }
 public static string Walls(){ var d=Wall(); string s="position|"+d.GetPosition()+"\n"; for(uint i=0;i<d.GetMonitorDevicePathCount();i++){ var m=d.GetMonitorDevicePathAt(i); try{var r=d.GetMonitorRECT(m); s+=m+"|"+r.L+","+r.T+"|"+d.GetWallpaper(m)+"\n";}catch(Exception){} } return s; }
 public static void SetAt(int left,string file){ var d=Wall(); for(uint i=0;i<d.GetMonitorDevicePathCount();i++){ var m=d.GetMonitorDevicePathAt(i); try{ if(d.GetMonitorRECT(m).L==left) d.SetWallpaper(m,file);}catch(COMException){} } }
 public static IFV View(){ SetProcessDPIAware(); dynamic w=Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"))); int h; object loc=0, root=null; object disp=w.FindWindowSW(ref loc,ref root,8,out h,1);
  Guid s=new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"), r=new Guid("000214E2-0000-0000-C000-000000000046"); return (IFV)((ISB)((ISP)disp).QueryService(ref s,ref r)).QueryActiveShellView(); }
 static string Name(ISF f,IntPtr p){ IntPtr r=Marshal.AllocHGlobal(600); try{ f.GetDisplayNameOf(p,0x8000,r); string s; StrRetToBSTR(r,p,out s); return s; } finally{Marshal.FreeHGlobal(r);} }
 public static string List(){ var v=View(); Guid g=new Guid("000214E6-0000-0000-C000-000000000046"); var f=(ISF)v.GetFolder(ref g); var sp=v.GetSpacing(); string o="spacing "+sp.X+"x"+sp.Y+" autoarrange(0=on) "+v.GetAutoArrange()+"\n"; int n=v.ItemCount(2); for(int i=0;i<n;i++){ var p=v.Item(i); var q=v.GetItemPosition(p); o+=Name(f,p)+"|"+q.X+"|"+q.Y+"\n"; Marshal.FreeCoTaskMem(p);} return o; }
 public static string Place(Dictionary<string,int[]> want){ var v=View(); Guid g=new Guid("000214E6-0000-0000-C000-000000000046"); var f=(ISF)v.GetFolder(ref g); int n=v.ItemCount(2); var ids=new List<IntPtr>(); var pts=new List<PT>(); string miss=""; for(int i=0;i<n;i++){ var p=v.Item(i); string s=Name(f,p); int[] q; if(want.TryGetValue(s,out q)){ ids.Add(p); PT t; t.X=q[0]; t.Y=q[1]; pts.Add(t);} else miss+=s+"; "; } v.SelectAndPositionItems((uint)ids.Count,ids.ToArray(),pts.ToArray(),0x80); return "placed "+ids.Count+" not listed: "+miss; }
}

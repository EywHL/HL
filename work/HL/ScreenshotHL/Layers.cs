using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Automation;

static class Layers {
    delegate bool Visitor(IntPtr hwnd,IntPtr state);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visitor visitor,IntPtr state);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out RECT bounds);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int key,out int value,int size);
    [DllImport("user32.dll")] static extern IntPtr ChildWindowFromPointEx(IntPtr hwnd,Point location,uint flags);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr hwnd,ref Point location);
    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left,Top,Right,Bottom; }

    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] static extern int FrameRect(IntPtr hwnd,int key,out RECT bounds,int size);
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr hwnd,int index);
    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("gdi32")] static extern IntPtr CreateRectRgn(int l,int t,int r,int b);
    [DllImport("user32")] static extern int GetWindowRgn(IntPtr h,IntPtr region);
    [DllImport("gdi32")] static extern bool PtInRegion(IntPtr region,int x,int y);
    [DllImport("gdi32")] static extern bool DeleteObject(IntPtr handle);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    static readonly uint Self=(uint)Process.GetCurrentProcess().Id;
    public static bool Contains(IntPtr h,Point at){
        RECT rect;
        if(!IsWindowVisible(h)||!GetWindowRect(h,out rect))return false;
        IntPtr region=CreateRectRgn(0,0,0,0);
        if(region==IntPtr.Zero)return true;
        try{return GetWindowRgn(h,region)==0||PtInRegion(region,at.X-rect.Left,at.Y-rect.Top);}
        finally{DeleteObject(region);}
    }
    // Hit-test the windows behind our frozen overlay. FromPoint would return the overlay itself.
    public static List<KeyValuePair<IntPtr,Rectangle>> Snapshot(IntPtr overlay){
        var windows=new List<KeyValuePair<IntPtr,Rectangle>>();
        EnumWindows(delegate(IntPtr hwnd,IntPtr unused){
            if(hwnd==overlay || !IsWindowVisible(hwnd) || IsIconic(hwnd))return true;
            RECT r;
            if((GetWindowLongW(hwnd,-20)&0x80020)==0x80020){
                uint pid;GetWindowThreadProcessId(hwnd,out pid);
                if(pid!=Self)return true;
            }
            if(FrameRect(hwnd,9,out r,16)!=0&&!GetWindowRect(hwnd,out r))return true;
            var box=Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
            if(box.Width<=0 || box.Height<=0)return true;
            int cloaked;
            if(DwmGetWindowAttribute(hwnd,14,out cloaked,4)==0 && cloaked!=0)return true;
            windows.Add(new KeyValuePair<IntPtr,Rectangle>(hwnd,box));
            return true;
        },IntPtr.Zero);
        return windows;
    }
    public static List<Rectangle> At(IntPtr target,Point point,Rectangle root){
        IntPtr prev=SetThreadDpiAwarenessContext(new IntPtr(-4));try{
        var path=new List<Rectangle>{root};
        // Native child windows also work in applications without a UI Automation provider.
        var hwnd=target;
        for(int n=0;n<20;n++){
            var local=point;
            if(!ScreenToClient(hwnd,ref local))break;
            var child=ChildWindowFromPointEx(hwnd,local,5);
            if(child==IntPtr.Zero || child==hwnd)break;
            RECT raw;
            if(!GetWindowRect(child,out raw))break;
            var box=Rectangle.Intersect(root,Rectangle.FromLTRB(raw.Left,raw.Top,raw.Right,raw.Bottom));
            if(box.Contains(point) && !path.Contains(box))path.Add(box);
            hwnd=child;
        }
        try{
            var current=AutomationElement.FromHandle(target);
            var clock=Stopwatch.StartNew();
            var request=new CacheRequest();
            request.Add(AutomationElement.BoundingRectangleProperty);request.Add(AutomationElement.IsOffscreenProperty);
            using(request.Activate()){
                for(int depth=0;depth<28 && clock.ElapsedMilliseconds<260;depth++){
                    var children=current.FindAll(TreeScope.Children,Condition.TrueCondition);
                    AutomationElement hit=null;
                    long best=long.MaxValue;
                    Rectangle found=Rectangle.Empty;
                    foreach(AutomationElement child in children){
                        var rect=child.Cached.BoundingRectangle;
                        if(child.Cached.IsOffscreen||rect.IsEmpty || !rect.Contains(point.X,point.Y))continue;
                        var box=Rectangle.Intersect(root,Rectangle.FromLTRB((int)rect.Left,(int)rect.Top,(int)Math.Ceiling(rect.Right),(int)Math.Ceiling(rect.Bottom)));
                        long area=(long)box.Width*box.Height;
                        if(area<best && box.Width>=8 && box.Height>=8){
                            hit=child;
                            best=area;
                            found=box;
                        }
                    }
                    if(hit==null)break;
                    if(!path.Contains(found))path.Add(found);
                    current=hit;
                }
            }
        }catch(Exception){
            // The target can close or deny access while the cursor moves.
        }
        path.RemoveAll(b=>b!=root&&(b.Width<14||b.Height<10||b.Width*b.Height<300));
        path.Sort((a,b)=>((long)a.Width*a.Height).CompareTo((long)b.Width*b.Height));
        return path;
        }finally{if(prev!=IntPtr.Zero)SetThreadDpiAwarenessContext(prev);}
    }
}

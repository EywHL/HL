using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;

namespace HL {
partial class MainWindow {
    public Action<string> ToStudio;
    uint clipMods=3,clipKey=83;
    int clipId=211;
    bool listening,bound,capturing;
    [DllImport("user32.dll")] static extern short GetKeyState(int key);
    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr ctx);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr handle);
    [DllImport("user32.dll",EntryPoint="GetForegroundWindow")] static extern IntPtr CurrentWindow();
    IntPtr previousFocus;
    static bool Allowed(uint mods,uint vk){
        return mods<=7 && (vk>=112 && vk<=122 || vk==44 || mods!=0 && (vk>=65 && vk<=90 || vk>=48 && vk<=57 || vk==32 || vk>=96 && vk<=105));
    }
    static string Label(uint mods,uint vk){
        return ((mods&2)!=0?"Ctrl + ":"")+((mods&1)!=0?"Alt + ":"")+((mods&4)!=0?"Shift + ":"")+
            (vk>=48 && vk<=57?((char)vk).ToString():vk==44?"PrtSc":((Forms.Keys)vk).ToString());
    }
    void ReadBinding(string mods,string key){
        uint m,k;
        if(uint.TryParse(mods,out m) && uint.TryParse(key,out k) && Allowed(m,k)){clipMods=m;clipKey=k;}
    }
    void InitClipKey(){
        face.Binding=Label(clipMods,clipKey);
        bound=RegisterHotKey(hwnd,clipId,clipMods|0x4000,clipKey);
        face.Conflict=!bound;
        if(!bound){
            face.KeyNote="快捷键已占用，点击上方按键更改";
            if(tray!=null)tray.ShowBalloonTip(3000,global::Labels.Text("HL · 截图快捷键已占用"),global::Labels.Text("点击小窗相机截图，或在偏好设置里更换快捷键。"),Forms.ToolTipIcon.Info);
        }
    }
    bool Bind(uint mods,uint vk){
        if(bound && mods==clipMods && vk==clipKey)return true;
        if(!Allowed(mods,vk))return false;
        int next=clipId==211?212:211;
        if(!RegisterHotKey(hwnd,next,mods|0x4000,vk))return false;
        if(bound)UnregisterHotKey(hwnd,clipId);
        clipId=next;clipKey=vk;clipMods=mods;bound=true;
        face.Binding=Label(mods,vk);Save();return true;
    }
    void BeginKeys(){
        previousFocus=CurrentWindow();
        face.Listening=listening=true;face.Conflict=false;
        face.Modifiers=clipMods;
        face.KeyNote="点击已选的修饰键可取消选择";
        SetWindowLong(hwnd,ExStyle,GetWindowLong(hwnd,ExStyle)&~NoActivate);
        Focusable=true;
        if(!Activate() && !SetForegroundWindow(hwnd))face.KeyNote="请用鼠标选择快捷键";
        Focus();face.InvalidateVisual();
    }
    void PickKey(Point p){
        if(p.Y<55 || p.Y>=460){EndKeys();return;}
        for(int j=0;j<3;j++)if(Face.ModifierArea(j).Contains(p)){
            face.Modifiers^=new uint[]{2,1,4}[j];
            face.KeyNote=face.Modifiers==0?"单键可选 F1–F11 或 PrtSc":"点击下方按键即可保存";
            face.Conflict=false;face.InvalidateVisual();return;
        }
        for(int i=0;i<48;i++)if(Face.GridArea(i).Contains(p)){
            uint key=Face.GridKey(i);
            if(!Allowed(face.Modifiers,key))face.KeyNote="请先选择 Ctrl、Alt 或 Shift";
            else if(Bind(face.Modifiers,key)){EndKeys();return;}
            else face.KeyNote="快捷键已占用，请换一组";
            face.Conflict=true;face.InvalidateVisual();return;
        }
    }
    void EndKeys(){
        if(!listening)return;
        listening=face.Listening=false;
        face.Conflict=!bound;
        face.KeyNote=bound?"":"快捷键已占用，点击上方按键更改";
        Focusable=false;
        SetWindowLong(hwnd,ExStyle,GetWindowLong(hwnd,ExStyle)|NoActivate);
        if(CurrentWindow()==hwnd && previousFocus!=IntPtr.Zero && previousFocus!=hwnd)SetForegroundWindow(previousFocus);
        face.InvalidateVisual();
    }
    bool KeyInput(int msg,IntPtr wp){
        if(!listening)return false;
        if(msg==6 && (wp.ToInt64()&65535)==0){EndKeys();return false;}
        if(msg!=0x100 && msg!=0x104)return false;
        uint key=(uint)wp.ToInt32();
        if(key==27){EndKeys();return true;}
        if(key==16 || key==17 || key==18 || key==91 || key==92)return true;
        uint mods=(GetKeyState(18)<0?1u:0u)|(GetKeyState(17)<0?2u:0u)|(GetKeyState(16)<0?4u:0u);
        if(GetKeyState(91)<0 || GetKeyState(92)<0 || !Allowed(mods,key))face.KeyNote="请用组合键或 F1–F11，按 Esc 取消";
        else if(Bind(mods,key)){EndKeys();return true;}
        else face.KeyNote="快捷键已占用，请换一组。按 Esc 保留原设置";
        face.Conflict=true;face.InvalidateVisual();return true;
    }
    void Hotkey(int id){
        if(listening){
            if(id==clipId)EndKeys();
            else {face.KeyNote="与监测快捷键冲突，请换一组。按 Esc 取消";face.Conflict=true;face.InvalidateVisual();}
            return;
        }
        if(capturing)return;
        if(id==clipId && bound)Snap(Mode.Region);
        else if(id>=100 && id<=103)Command(id-100);
    }
    async void Snap(Mode mode){
        if(capturing || closing || listening)return;
        capturing=true;
        face.MouseAt=new Point(-1,-1);face.InvalidateVisual();
        try{
            await Task.Delay(130);
            if(closing)return;
            var done=new TaskCompletionSource<bool>();
            var thread=new Thread(delegate(){
                try{
                    try{SetThreadDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){}
                    using(var context=new Forms.ApplicationContext())
                    using(var control=new Forms.Control()){
                        control.CreateControl();
                        control.BeginInvoke(new Action(async delegate{
                            global::Pin pin=null;
                            try{
                                System.Drawing.Rectangle area;
                                using(var clip=new global::Overlay(mode,null,null)){
                                    clip.ToStudio=ToStudio;clip.ShowDialog();
                                    pin=clip.CreatedPin;
                                    if(!clip.RequestScroll)return;
                                    area=clip.ScrollArea;
                                }
                                await Task.Delay(220);
                                string note=null;
                                using(var image=global::Capture.Scroll(area,text=>note=text))
                                if(image!=null)using(var result=new global::Overlay(Mode.Region,image,note)){result.ToStudio=ToStudio;result.ShowDialog();pin=result.CreatedPin;}
                            }catch(Exception ex){done.TrySetException(ex);}
                            finally{
                                bool pinned=pin!=null && !pin.IsDisposed;
                                if(pinned)pin.FormClosed+=delegate{context.ExitThread();};
                                done.TrySetResult(true);
                                if(!pinned)context.ExitThread();
                            }
                        }));
                        Forms.Application.Run(context);
                    }
                }catch(Exception ex){done.TrySetException(ex);}
            });
            thread.IsBackground=true;
            thread.SetApartmentState(ApartmentState.STA);thread.Start();
            await done.Task;
        }catch(Exception ex){
            if(tray!=null && !closing)tray.ShowBalloonTip(3000,global::Labels.Text("HL · 截图失败"),ex.Message,Forms.ToolTipIcon.Warning);
        }finally{
            capturing=false;
        }
    }
}
}

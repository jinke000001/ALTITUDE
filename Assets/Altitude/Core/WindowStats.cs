using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Altitude
{
    // Declares user activity only while driving. Queries the game's own NSApplication, never the desktop or other apps.
    public sealed class WindowStats
    {
        const string ObjC="/usr/lib/libobjc.A.dylib";
        [DllImport(ObjC)] static extern IntPtr objc_getClass(string name);
        [DllImport(ObjC)] static extern IntPtr sel_registerName(string name);
        [DllImport(ObjC, EntryPoint="objc_msgSend")] static extern IntPtr Get(IntPtr self,IntPtr selector);
        [DllImport(ObjC, EntryPoint="objc_msgSend")] static extern IntPtr One(IntPtr self,IntPtr selector,IntPtr other);
        [DllImport(ObjC, EntryPoint="objc_msgSend")] static extern IntPtr String(IntPtr self,IntPtr selector,string text);
        [DllImport(ObjC, EntryPoint="objc_msgSend")] static extern IntPtr Begin(IntPtr self,IntPtr selector,ulong option,IntPtr reason);
        [DllImport(ObjC, EntryPoint="objc_msgSend")] static extern void End(IntPtr self,IntPtr selector,IntPtr token);
        [DllImport(ObjC)] static extern IntPtr objc_retain(IntPtr obj);
        [DllImport(ObjC)] static extern void objc_release(IntPtr obj);
        readonly RunEvidence log;
        IntPtr windowNumber,byNumber,number,activity,windows,count,at,mainCandidate;
        bool diagnostics;
        readonly IntPtr app,main,active,occlusion,visible,mini,screen,rate,low,thermal;
        bool limited;
        readonly IntPtr process;
        int state=-1;
        double checkAt;
        public WindowStats(RunEvidence run)
        {
            log=run;
            if(Application.platform!=RuntimePlatform.OSXPlayer)return;
            diagnostics=!string.IsNullOrEmpty(run.Folder);
            try{
                app=Get(objc_getClass("NSApplication"),sel_registerName("sharedApplication"));
                process=Get(objc_getClass("NSProcessInfo"),sel_registerName("processInfo"));
                main=sel_registerName("mainWindow");
                number=sel_registerName("windowNumber");
                windows=sel_registerName("windows");count=sel_registerName("count");
                at=sel_registerName("objectAtIndex:");mainCandidate=sel_registerName("canBecomeMainWindow");
                byNumber=sel_registerName("windowWithWindowNumber:");
                active=sel_registerName("isActive");
                occlusion=sel_registerName("occlusionState");
                visible=sel_registerName("isVisible");
                mini=sel_registerName("isMiniaturized");
                screen=sel_registerName("screen");
                rate=sel_registerName("maximumFramesPerSecond");
                thermal=sel_registerName("thermalState");low=sel_registerName("isLowPowerModeEnabled");
            }catch(Exception ex){limited=true;log.Event("window-unavailable",ex.GetType().Name);}
        }
        public void Active(bool race)
        {
            if(app==IntPtr.Zero||limited||race==(activity!=IntPtr.Zero))return;
            if(race){
                // NSActivityUserInitiatedAllowingIdleSystemSleep (Foundation NSProcessInfo.h).
                // Allow idle display and system sleep. No system preferences are written.
                const ulong activeAllowSleep=0x00FFFFFFUL&~(1UL<<20);
                var reason=String(objc_getClass("NSString"),sel_registerName("stringWithUTF8String:"),"ALTITUDE timed descent");
                activity=objc_retain(Begin(process,sel_registerName("beginActivityWithOptions:reason:"),activeAllowSleep,reason));
                log.Event("activity",activity!=IntPtr.Zero?"start":"unavailable");
            }else{
                End(process,sel_registerName("endActivity:"),activity);
                objc_release(activity);
                activity=IntPtr.Zero;
                log.Event("activity","end");
            }
        }
        public bool CanPlay
        {
            get{
                if(Application.platform!=RuntimePlatform.OSXPlayer)return true;
                // The native check also runs without a QA directory. A fresh
                // observation is required before accepting a remote resume.
                if(!Application.isFocused)return false;
                Sample(true);
                if(limited||state<0||(state&(1<<28))==0)return Application.isFocused;
                return (state&31)==23; // focused, active, visible, not miniaturized, exposed
            }
        }
        public void Sample(bool immediate=false)
        {
            if(app==IntPtr.Zero||limited||!immediate&&(!diagnostics||Time.realtimeSinceStartupAsDouble<checkAt))return;
            try{Observe();}
            catch(Exception ex){limited=true;log.Event("window-unavailable",ex.GetType().Name);}
        }
        void Observe()
        {
            checkAt=Time.realtimeSinceStartupAsDouble+.12;
            var w=Get(app,main);
            if(w!=IntPtr.Zero)windowNumber=Get(w,number);
            else if(windowNumber!=IntPtr.Zero)w=One(app,byNumber,windowNumber);
            int Bool(IntPtr o,IntPtr p)=>((int)Get(o,p).ToInt64())&1;
            // A player launched under another window can have no mainWindow
            // until first activation. Inspect only this application's windows.
            // If several could own the game, keep availability unknown.
            if(w==IntPtr.Zero){
                IntPtr list=Get(app,windows);
                int n=(int)Get(list,count).ToInt64();
                for(int k=0;k<n;k++){
                    var item=One(list,at,new IntPtr(k));
                    if(Bool(item,mainCandidate)==0||Bool(item,visible)==0)continue;
                    if(w!=IntPtr.Zero){w=IntPtr.Zero;break;}
                    w=item;
                }
                if(w!=IntPtr.Zero)windowNumber=Get(w,number);
            }
            int code=(Application.isFocused?1:0)+2*Bool(app,active)+4*Bool(w,visible)+8*Bool(w,mini)
                +16*(((int)Get(w,occlusion).ToInt64()>>1)&1)+32*Bool(process,low)
                +64*(int)Get(process,thermal).ToInt64()+256*(int)Get(Get(w,screen),rate).ToInt64();
            if(w!=IntPtr.Zero)code|=1<<28;
            if(code==state)return;
            state=code;
            log.Event("window",$"found={w!=IntPtr.Zero} focus={code&1} active={(code>>1)&1} visible={(code>>2)&1} minimized={(code>>3)&1} exposed={(code>>4)&1} lowPower={(code>>5)&1} thermal={(code>>6)&3} maxHz={(code>>8)&0xFFFF}");
        }
    }
}

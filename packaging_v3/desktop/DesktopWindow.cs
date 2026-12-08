// Windows x64 desktop shell for the existing authenticated V3 service.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

[assembly: AssemblyTitle("环境变量方案管理器 · 独立桌面版")]
[assembly: AssemblyProduct("EnvManager V3 Desktop")]
[assembly: AssemblyVersion("3.1.0.0")]
[assembly: AssemblyFileVersion("3.1.0.0")]

internal sealed class DesktopWindow : Form {
    readonly string data, engine, mode;
    readonly int activation;
    readonly WebView2 view = new WebView2();
    readonly Label loading = new Label { Text="正在打开环境变量方案管理器…", Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleCenter };
    Process owner;
    bool pageHasCaption=false,layoutReady=false;
    readonly Screen launchScreen=Screen.FromPoint(Cursor.Position);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
    [StructLayout(LayoutKind.Sequential)] struct NativeRect { public int left,top,right,bottom; }
    int WindowDpi(){try{return (int)GetDpiForWindow(Handle);}catch(EntryPointNotFoundException){using(var g=CreateGraphics())return (int)Math.Round(g.DpiX);}}
    protected override void OnLoad(EventArgs e){
        base.OnLoad(e);
        var work=launchScreen.WorkingArea;
        // Place the HWND on the intended monitor before asking for its DPI.
        Location=new Point(work.Left+work.Width/2,work.Top+work.Height/2);
        int dpi=WindowDpi();MinimumSize=WindowLayout.Minimum(work,dpi);
        Bounds=WindowLayout.Initial(work,dpi);layoutReady=true;
    }
    bool starting=true, finished=false, asking=false;
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window,int message,IntPtr w,IntPtr l);

    DesktopWindow(string dir, bool isolated,int msg) {
        data=dir; mode=isolated?"file":"windows"; activation=msg;
        engine=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"engine","EnvManagerV3.exe");
        Text="环境变量方案管理器"+(isolated?" · 隔离桌面版":" · 桌面版");
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath); StartPosition=FormStartPosition.Manual;
        // A single product toolbar replaces both the Windows caption and the
        // old framed web header. Keep native system-menu/resize/snap semantics.
        FormBorderStyle=FormBorderStyle.None;
        BackColor=Color.FromArgb(249,251,249);
        Padding=new Padding(3);
        AutoScaleMode=AutoScaleMode.Dpi;
        view.Dock=DockStyle.Fill; Controls.Add(view);Controls.Add(loading);
        Shown+=async delegate { await StartDesktop(); };
        FormClosing+=CloseRequested;
        FormClosed+=delegate { if(owner!=null){try{owner.StandardInput.Close();}catch(InvalidOperationException){}owner.Dispose();} };
    }
    protected override CreateParams CreateParams {
        get {
            var p=base.CreateParams;
            p.Style=(p.Style&~0x00C00000)|0x00040000|0x00080000|0x00010000|0x00020000;
            return p;
        }
    }
    [StructLayout(LayoutKind.Sequential)] struct MinMaxInfo {
        public Point reserved, maxSize, maxPosition, minTrack, maxTrack;
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==activation){if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;Activate();}
        // Expose the whole window as client space, without an OS-painted title.
        if(m.Msg==0x83 && m.WParam!=IntPtr.Zero){ m.Result=IntPtr.Zero; return; }
        if(m.Msg==0x02e0 && layoutReady && m.LParam!=IntPtr.Zero && WindowState==FormWindowState.Normal){
            var r=(NativeRect)Marshal.PtrToStructure(m.LParam,typeof(NativeRect));
            var desired=Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom);
            var work=Screen.FromRectangle(desired).WorkingArea;int dpi=(int)(m.WParam.ToInt64()&0xffff);
            base.WndProc(ref m);
            MinimumSize=WindowLayout.Minimum(work,dpi);Bounds=WindowLayout.Constrain(desired,work,dpi);
            return;
        }
        if(m.Msg==0x24 && m.LParam!=IntPtr.Zero){
            base.WndProc(ref m);
            var info=(MinMaxInfo)Marshal.PtrToStructure(m.LParam,typeof(MinMaxInfo));
            var screen=Screen.FromHandle(Handle);var work=screen.WorkingArea;var bounds=screen.Bounds;
            info.maxPosition=new Point(work.Left-bounds.Left,work.Top-bounds.Top);info.maxSize=new Point(work.Width,work.Height);
            Marshal.StructureToPtr(info,m.LParam,false);return;
        }
        if(m.Msg==0x84 && WindowState==FormWindowState.Normal){
            var raw=m.LParam.ToInt64();
            var point=PointToClient(new Point((short)(raw&0xffff),(short)((raw>>16)&0xffff)));
            var b=Padding.Left;
            bool l=point.X<b,r=point.X>=ClientSize.Width-b,t=point.Y<b,bt=point.Y>=ClientSize.Height-b;
            int hit=t?(l?13:r?14:12):bt?(l?16:r?17:15):l?10:r?11:0;
            if(hit!=0){m.Result=(IntPtr)hit;return;}
        }
        base.WndProc(ref m);
    }
    void SendCaptionState(){
        if(pageHasCaption&&view.CoreWebView2!=null)
            view.CoreWebView2.PostWebMessageAsString(WindowState==FormWindowState.Maximized?"caption:maximized":"caption:normal");
    }
    protected override void OnResize(EventArgs e){
        base.OnResize(e);
        int inset=WindowState==FormWindowState.Normal?3:0;
        if(Padding.Left!=inset)Padding=new Padding(inset);
        if(view!=null)SendCaptionState();
    }
    async Task EnableCaption(CoreWebView2 web,string origin){
        // Window commands only. No host objects, arbitrary native dispatch,
        // environment APIs, file access, or mutation authority are exposed.
        web.Settings.IsNonClientRegionSupportEnabled=true;
        web.Settings.IsWebMessageEnabled=true;
        web.WebMessageReceived+=(sender,args)=>{
            Uri uri;
            if(!Uri.TryCreate(args.Source,UriKind.Absolute,out uri)||
               uri.GetLeftPart(UriPartial.Authority)!=origin||uri.AbsolutePath!="/"||uri.Query!="")return;
            string command;try{command=args.TryGetWebMessageAsString();}catch(ArgumentException){return;}
            switch(command){
                case "caption:ready":pageHasCaption=true;SendCaptionState();break;
                case "caption:minimize":WindowState=FormWindowState.Minimized;break;
                case "caption:maximize":WindowState=WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized;break;
                case "caption:close":Close();break;
            }
        };
        using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("EnvManager.DesktopChrome.js"),Encoding.UTF8)){
            var literal=new JavaScriptSerializer().Serialize(origin);
            await web.AddScriptToExecuteOnDocumentCreatedAsync("if(window===window.top && location.origin==="+literal+" && location.pathname==='/'){"+reader.ReadToEnd()+"}");
        }
    }
    async Task StartDesktop(){
        try{
            if(!File.Exists(engine))throw new InvalidOperationException("缺少随应用打包的运行服务，请保留完整的便携目录。");
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(data,"DesktopWebView2"),null);
            await view.EnsureCoreWebView2Async(env);
            if(IsDisposed)return;
            var web=view.CoreWebView2;
            web.Settings.AreHostObjectsAllowed=false; web.Settings.IsWebMessageEnabled=false;
            web.Settings.AreDevToolsEnabled=false; web.Settings.IsStatusBarEnabled=false;
            web.NewWindowRequested+=(o,e)=>e.Handled=true;
            web.PermissionRequested+=(o,e)=>e.State=CoreWebView2PermissionState.Deny;
            // Dismissed windows are not a reason to leave an unlocked service behind.
            // EOF is handled by the backend only after all active requests can finish.
            var psi=new ProcessStartInfo(engine,"--no-browser --desktop-owner --backend "+mode+" --data-dir \""+data+"\""){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardInput=true,RedirectStandardError=true,
                WorkingDirectory=Path.GetDirectoryName(engine),StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
            };
            psi.EnvironmentVariables["PYTHONIOENCODING"]="utf-8";
            owner=Process.Start(psi);
            var errorText=owner.StandardError.ReadToEndAsync();
            string json=await owner.StandardOutput.ReadLineAsync();
            if(json==null){
                string message=(await errorText).Trim();throw new InvalidOperationException(
                message.Length==0?"无法启动本机服务。":message+"\n如果浏览器版正在运行，请先在原窗口点击「退出」。");
            }
            var args=new JavaScriptSerializer().Deserialize<Launch>(json);
            Uri url;
            if(args==null||args.status!="listening"||args.backend!=mode||!Uri.TryCreate(args.url,UriKind.Absolute,out url)||
               url.Scheme!="http"||url.Host!="127.0.0.1"||url.AbsolutePath!="/"||url.UserInfo!=""||!url.Fragment.StartsWith("#ticket=",StringComparison.Ordinal))
                throw new InvalidOperationException("本机服务没有返回有效的启动凭据。");
            string origin=url.GetLeftPart(UriPartial.Authority);
            web.NavigationStarting+=(o,e)=>{Uri dest;if(!Uri.TryCreate(e.Uri,UriKind.Absolute,out dest)||dest.GetLeftPart(UriPartial.Authority)!=origin)e.Cancel=true;};
            web.NavigationCompleted+=(o,e)=>{if(e.IsSuccess){loading.Hide();view.Focus();}else if(!finished){loading.Text="未能载入本机界面，请关闭窗口后重新打开。";}};
            owner.Exited+=delegate {if(!IsDisposed&&IsHandleCreated)try{BeginInvoke((Action)(()=>{finished=true;Close();}));}catch(InvalidOperationException){}};
            owner.EnableRaisingEvents=true; starting=false;
            await EnableCaption(web,origin);
            if(IsDisposed)return;
            web.Navigate(url.AbsoluteUri);
        }catch(Exception error){
            finished=true;if(!IsDisposed){MessageBox.Show(this,error.Message,"桌面版未能启动",MessageBoxButtons.OK,MessageBoxIcon.Warning);Close();}
        }finally{starting=false;}
    }
    async void CloseRequested(object sender,FormClosingEventArgs e){
        if(finished||owner==null||owner.HasExited||starting)return;
        if(e.CloseReason==CloseReason.WindowsShutDown)return;
        e.Cancel=true;if(asking)return;
        asking=true;
        try{
            // The product flushes drafts, blocks unfinished review/execution and asks
            // for confirmation. It alone is allowed to approve a normal shutdown.
            string result=await view.CoreWebView2.ExecuteScriptAsync("typeof requestQuit==='function' ? (requestQuit(), 'asked') : 'not-ready'");
            if(result=="\"not-ready\""){finished=true;Close();}
        }catch(Exception){if(owner!=null&&owner.HasExited){finished=true;Close();}}
        finally{asking=false;}
    }
    sealed class Launch{public string status{get;set;}public string backend{get;set;}public string url{get;set;}}

    [STAThread] static int Main(string[] args){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        bool isolated=args.Length==2&&args[0]=="--isolated";
        if(args.Length!=0&&!isolated){MessageBox.Show("用法：EnvManagerDesktop.exe [--isolated 数据目录]");return 2;}
        string normal=Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"EnvManagerV3"));
        string data=isolated?Path.GetFullPath(args[1]):normal;
        data=data.TrimEnd('\\','/');if(data.Length<3||data.StartsWith("\\\\")||(isolated&&String.Equals(data,normal,StringComparison.OrdinalIgnoreCase))){
            MessageBox.Show("请选择独立的本地测试目录。");return 2;}
        var seed=WindowsIdentity.GetCurrent().User.Value+"|"+data.ToUpperInvariant();
        string hash;using(var sha=SHA256.Create()){hash=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(seed))).Replace("-","");}
        int msg=RegisterWindowMessage("EnvManagerV3.Desktop.Activate."+hash);bool first;
        using(var gate=new Mutex(true,@"Local\EnvManagerV3.Desktop."+hash,out first)){
            if(!first){PostMessage(new IntPtr(0xffff),msg,IntPtr.Zero,IntPtr.Zero);return 0;}
            Application.Run(new DesktopWindow(data,isolated,msg));
        }return 0;
    }
}

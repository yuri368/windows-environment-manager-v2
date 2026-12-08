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
[assembly: AssemblyVersion("3.0.0.0")]
[assembly: AssemblyFileVersion("3.0.0.1208")]

internal sealed class DesktopWindow : Form {
    readonly string data, engine, mode;
    readonly int activation;
    readonly WebView2 view = new WebView2();
    readonly Label loading = new Label { Text="正在打开环境变量方案管理器…", Dock=DockStyle.Fill, TextAlign=ContentAlignment.MiddleCenter };
    Process owner;
    bool starting=true, finished=false, asking=false;
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr window,int message,IntPtr w,IntPtr l);

    DesktopWindow(string dir, bool isolated,int msg) {
        data=dir; mode=isolated?"file":"windows"; activation=msg;
        engine=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"engine","EnvManagerV3.exe");
        Text="环境变量方案管理器"+(isolated?" · 隔离桌面版":" · 桌面版");
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath); StartPosition=FormStartPosition.CenterScreen; Size=new Size(1200,800); MinimumSize=new Size(560,410);
        AutoScaleMode=AutoScaleMode.Dpi;
        view.Dock=DockStyle.Fill; Controls.Add(view);Controls.Add(loading);
        Shown+=async delegate { await StartDesktop(); };
        FormClosing+=CloseRequested;
        FormClosed+=delegate { if(owner!=null){try{owner.StandardInput.Close();}catch(InvalidOperationException){}owner.Dispose();} };
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==activation){if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;Activate();}
        base.WndProc(ref m);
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

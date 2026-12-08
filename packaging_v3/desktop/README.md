# 环境变量方案管理器 · 独立桌面版

双击 **EnvManagerDesktop.exe**，会在独立的 Windows 窗口中打开，无系统浏览器标签页。将整个便携目录保留在一起。依赖 Windows 自带或已安装的 Microsoft Edge WebView2 Runtime，不需要安装 Python、Node、管理员服务或计划任务。

桌面模式只有一条应用标题／导航栏：左侧保留名称、环境状态和工作台切换，右侧是窗口控件；窄窗仅将工具操作挪到下一行。标题区域可拖动或双击，边缘可调整大小。关闭仍通过原有草稿和执行检查。此布局仅由独立桌面入口加载，浏览器版布局不变。

普通模式沿用原 V3 数据目录 `%LOCALAPPDATA%\EnvManagerV3`。桌面版和浏览器版不能同时使用同一数据目录；如果原版正在运行，请在原版点「退出」再启动桌面版。再次打开桌面版会切回已有窗口。点右上角关闭或界面里的「退出」，应用会检查未完成编辑和执行，再询问确认。

**隔离试用**：运行 `EnvManagerDesktop.exe --isolated "D:\你的独立测试目录"`。该模式只写测试目录中的文件后端，窗口标题带「隔离桌面版」。不要指定普通模式的数据目录。

这是本地构建，不是新的 GitHub Release；精确来源与校验值见 `desktop-build.json`。原 V3 启动脚本、浏览器入口和 v3.0.0 便携包不受影响。

## 重建

在 Windows x64 上先按项目原有 `packaging_v3/build.ps1 -BundleOnly` 构建并验证引擎；再用同目录下的 `desktop/build-desktop.ps1 -EngineBuild <已验证输出目录> -Destination <新目录> -Revision <Git提交>`。桌面壳从锁定的 Microsoft.Web.WebView2 NuGet 包 1.0.4258.31 取 WinForms 控件和 x64 loader，使用 Windows .NET Framework 编译器生成。图标来自项目已有的环境滑块标识。

# Windows 环境变量方案管理器 V3

把环境变量按应用和方案整理起来。切换 JDK、Python 或其他工具链前，先核对要改哪些变量，再决定是否写入 Windows。

[**下载 v3.1.1 独立桌面版**](https://github.com/yuri368/windows-environment-manager-v2/releases/tag/v3.1.1) · [隔离试用](#隔离试用不改动-windows) · [TOML 示例](env.example.toml) · [反馈问题](https://github.com/yuri368/windows-environment-manager-v2/issues)

## 下载和启动

v3.1.1 修正了发行打包流程，独立桌面功能与 v3.1.0 相同。

| 入口 | 怎么打开 | 适合谁 |
| --- | --- | --- |
| **独立桌面版（Windows x64）** | 从 [v3.1.1 发布页](https://github.com/yuri368/windows-environment-manager-v2/releases/tag/v3.1.1) 下载便携 ZIP，完整解压，双击 **EnvManagerDesktop.exe**。需要 Microsoft Edge WebView2 Runtime，无需另装 Python 或 Node.js。 | 想在独立窗口操作，不打开浏览器标签页。 |
| **浏览器版（Windows x64）** | 使用 [v3.0.0 安装包或便携包](https://github.com/yuri368/windows-environment-manager-v2/releases/tag/v3.0.0)，或[从源码运行](#从源码运行与构建)。便携入口为 **EnvManagerV3.exe**。 | 想用默认浏览器操作，或需要原机器安装版支持的系统变量写入。 |

不要只复制单个 EXE。两个入口都在本机处理数据，服务只监听回环地址，不需要注册账号。默认共用 V3 的配置与历史。若另一个入口已打开，请先在原窗口退出，再启动新入口。浏览器版关闭标签页不会关闭后台服务，请点顶部「退出」。

## 三步开始

1. **导入或新建配置。** 在「导入配置」中载入 TOML，或在配置编辑器按应用、方案、变量逐层建立。导入后使用受管副本，后续保存不会覆盖源文件。
2. **准备方案。** 在工作台选择应用、方案和值来源，可同时准备多个应用。「Windows 环境」页也可直接查看原始值、编辑列表中的某一项并生成计划。保存配置和编辑草稿都不会立即修改系统。
3. **预览 → 审阅 → 执行。** 核对作用域、当前值和预计结果，点击「审阅此计划」，再点击「执行已审阅计划」。相关环境值发生变化时，需要重新审阅。执行后，已打开的终端或其他程序可能需要重启，才能读到新环境。

### 用户变量与系统变量

- **用户（User）**：当前 Windows 帐户的变量。桌面便携版在普通模式下可以写入。
- **系统（System）**：整台机器的变量。桌面便携版和用户安装版可以查看，但不能写入。系统写入需要 [v3.0.0 机器安装版](https://github.com/yuri368/windows-environment-manager-v2/releases/tag/v3.0.0) 的受保护部署，并在执行时请求 UAC 确认。不要用管理员身份启动便携版来尝试绕过限制。

### 查看历史与恢复

在「历史」中展开记录，可对照修改前后的值以及元素的新增、删除、替换和移动。符合条件的记录提供「恢复历史前值」，仍要先预览，再审阅、执行。外部修改或状态连续性中断时，旧记录仍可查看，但不一定能直接恢复。

## 隔离试用（不改动 Windows）

在桌面版解压目录打开 PowerShell，指定一个新测试目录：

```powershell
.\EnvManagerDesktop.exe --isolated "$env:TEMP\EnvManagerV3-demo"
```

页面会标记「隔离环境」。导入 [env.example.toml](env.example.toml)，准备一个样例方案，完成一次预览、审阅和执行，再到「历史」查看结果。测试环境值只写入指定目录内的 `environment.json`，测试配置和历史也保存在该目录。隔离模式不读写真实 Windows 环境变量。

## 配置示例

下面给同一个应用准备两套 Java 方案。路径仅为示例；正常模式应用前请换成实际目录。

```toml
[Java]
default_option = "JDK17"

[Java.JDK17]
JAVA_HOME = { default_value = 'C:\Tools\Java\jdk-17', scope = "User", mode = "replace", editable = true }
Path = { default_value = '%JAVA_HOME%\bin', scope = "User", mode = "+append", editable = false }

[Java.JDK21]
JAVA_HOME = { default_value = 'C:\Tools\Java\jdk-21', scope = "User", mode = "replace", editable = true }
Path = { default_value = '%JAVA_HOME%\bin', scope = "User", mode = "+append", editable = false }
```

本工具管理变量，不安装软件，也不自动寻找软件路径。更多写法见[完整示例](env.example.toml)、[配置规范](AGENTS.md)和 [V3 运行说明](ui-v3/docs/product-v3/RUNNING.md)。

## 数据与备份

普通模式把受管 TOML、工作输入、草稿、操作历史和恢复记录保存在 `%LOCALAPPDATA%\EnvManagerV3`。备份前先退出程序，再复制整个目录。只备份 TOML 可以带走方案定义，但不会带走草稿和历史。机器安装版的系统执行回执另存在受保护目录；复制用户数据不会把恢复授权迁移到其他机器。V2 的配置和历史不会自动导入 V3。

## 从源码运行与构建

开发需要 Python 和 Node.js。源码默认在浏览器中打开；以下命令显式使用文件后端，避免修改真实环境：

```powershell
python -m pip install -r requirements-v3.txt
python -m envmanager_v3 --backend file --data-dir .\local-state\v3-isolated
```

- [运行与数据说明](ui-v3/docs/product-v3/RUNNING.md) · [数据库说明](ui-v3/docs/product-v3/DATABASE.md)
- [构建与产物校验](ui-v3/docs/product-v3/BUILD.md) · [独立桌面版构建](packaging_v3/desktop/README.md)
- [升级与备份实现](ui-v3/docs/product-v3/UPGRADE.md) · [V2 原生 Qt 版文档](docs/README_V2.md)

本项目采用 [GPL-3.0-only](LICENSE) 开源许可证。第三方许可见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)；发布包也附有所含运行时和依赖的许可文件。

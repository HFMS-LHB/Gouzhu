# 苟住（Gouzhu）

> 面向慢性病随访（如肾病）的个人健康指标追踪 App：记录血压、肌酐、尿蛋白等指标，自动判断异常、查看长期趋势，并支持本地 / WebDAV 加密备份。

基于 **.NET MAUI** 构建，一套代码同时运行在 **Windows** 与 **Android** 上，界面遵循浅色 / 深色主题设计。

![Windows 健康页](doc/images/dashboard-light.png)

## 功能特性

### 健康管理

- **只展示关注的指标**：指标管理里创建的全部指标，只有设为"关注"的才出现在健康页
- 两列卡片网格：最新值、单位、异常箭头、记录时间、正常范围
- **卡片拖拽排序**：长按后拖动调整顺序，顺序持久化
- 概览卡：关注指标数、需关注指标数、当天日期
- 左右滑动切换标签页（仅概览卡 / 标题区域，避免与卡片滚动、拖拽冲突）

### 指标管理

- **两级结构**：分类首页（文件夹卡片）→ 点开查看该分类下所有指标
- 内置分类：尿常规 / 血常规 / 肾功能 / 电解质与酸碱 / 免疫与感染 / 营养与代谢 / 其他，支持**自定义分类**
- **分类管理**：重命名、删除（二次确认，指标移到"未分类"）、排序、新建
- 分类卡片支持拖拽排序
- 指标类型：单数值 / 双数值 / 阴阳性 / 定性（多分类）
- 定性指标支持自定义档位（如尿蛋白 `-`、`±`、`1+`、`2+`…），每个档位单独设置是否视为异常，支持 `N+` 模板展开

### 记录与趋势

- 记录录入：按指标类型动态渲染表单，日期时间可改，支持备注
- 趋势图：LiveCharts2 折线图，定性 / 阴阳性使用阶梯线，档位映射为序号
- 历史记录可折叠（默认最近 6 条，"展开全部 / 收起"）
- 长页面滚动后出现"回到顶部"按钮

### 样式与主题

- 浅色 / 深色 / 跟随系统
- 卡片统一 `Border` + 圆角 + 1px 描边，Windows 使用轻阴影，Android 用描边避免圆角裁切问题
- Windows 端去掉了 WinUI 原生输入框 / 按钮的多余边框，与 Android 观感一致

### 备份与恢复

- **本地自动备份**：数据变动后自动备份；默认保留 **10** 份（可设 1~100）；支持自定义备份文件夹
- 手动立即备份、备份列表分页（默认最近 5 条，可展开全部）、恢复（二次确认）、删除
- **WebDAV 云端备份**：坚果云 / Nextcloud 等，备份文件使用 **AES-256-GCM + PBKDF2-SHA256** 加密后上传，支持测试连接、上传、云端列表与**从云端恢复**
- **备份与恢复**：独立的一级侧边栏页面，集中管理本地自动备份与 WebDAV 加密云同步
- **应用内自动更新检测**：启动时按 24 小时节流静默检测 GitHub Release（优先读取 `update-manifest.json`，自动兼容回退 Releases API），支持可选 GitHub 加速前缀与失效直连回退、SHA-256 完整性校验、版本忽略及一键唤起 Windows MSIX / Android APK 安装器

![指标管理](doc/images/metrics-light.png)

## 截图

| 健康页 | 指标管理（分类首页） |
| --- | --- |
| ![健康页](doc/images/dashboard-light.png) | ![指标管理](doc/images/metrics-light.png) |

| 指标详情与趋势 | 记录录入 |
| --- | --- |
| ![详情](doc/images/detail-light.png) | ![录入](doc/images/record-entry-light.png) |

| 定性指标详情 | 定性档位设置 |
| --- | --- |
| ![定性详情](doc/images/categorical-detail.png) | ![档位设置](doc/images/categorical-edit.png) |

| Android 健康页 | Android 指标管理 |
| --- | --- |
| ![Android 健康页](doc/images/android-dashboard-light.png) | ![Android 指标管理](doc/images/android-metrics.png) |

## 技术栈

| 类别 | 选型 |
| --- | --- |
| 框架 | .NET 11 + .NET MAUI 11（Windows / Android） |
| 架构 | MVVM（CommunityToolkit.Mvvm 8.4.2）+ 微软官方依赖注入 |
| 数据 | EF Core 10 + SQLite（`EnsureCreated` + 追加列做轻量升级） |
| 图表 | LiveCharts2（SkiaSharp） |
| 目标平台 | Windows 10.0.17763+、Android API 24+ |

## 项目结构

```
Gouzhu/
├─ src/Gouzhu/                   # App 源码（MAUI 单项目）
│  ├─ Models/                    # 指标、记录、分类、异常结果、备份文档
│  ├─ Data/                      # DbContext、数据库初始化与 schema 升级
│  ├─ Services/                  # 指标服务、异常判断、导航、主题、备份、WebDAV
│  ├─ ViewModels/                # 各页面 ViewModel（全部业务逻辑）
│  ├─ Views/                     # XAML 页面（健康 / 指标 / 设置 / 详情 / 编辑 / 备份…）
│  ├─ Controls/                  # 指标类型图标等
│  ├─ Behaviors/                 # 数字输入过滤等行为
│  ├─ Platforms/                 # Windows / Android 平台代码与清单
│  └─ Resources/                 # 颜色、样式、图标、启动图
├─ doc/                          # 开发文档、PRD、备份方案、截图
├─ tools/                        # UI 自动化验证脚本、本地 WebDAV 测试服务器
└─ AGENTS.md                     # 项目开发规范
```

## 快速开始

### 环境要求

- .NET SDK **11.0.100** 或更高
- MAUI 工作负载：`dotnet workload install maui-windows`（Android 再加 `maui-android`）
- Android 构建：JDK 17 + Android SDK（`platforms;android-37`、`build-tools;37.0.0`、`platform-tools`）

### Windows 运行

```bash
dotnet restore src/Gouzhu/Gouzhu.csproj
dotnet build src/Gouzhu/Gouzhu.csproj -c Debug
# 运行生成的 exe
src/Gouzhu/bin/Debug/net11.0-windows10.0.19041.0/win-x64/Gouzhu.exe
```

### Android 打包

csproj 默认只构建 Windows 目标，打 Android 包时覆盖目标框架：

```bash
dotnet publish src/Gouzhu/Gouzhu.csproj \
  -f net11.0-android -c Release \
  -p:TargetFrameworks=net11.0-android \
  -p:AndroidPackageFormat=apk \
  -p:RuntimeIdentifier=android-arm64
```

产物：`src/Gouzhu/bin/Release/net11.0-android/android-arm64/publish/com.gouzhu.app-Signed.apk`

安装到手机（需开启 USB 调试）：

```bash
adb install -r com.gouzhu.app-Signed.apk
```

> 打包 Android 后如果 Windows 构建报 `NETSDK1005`（assets 缺少 windows 目标），先执行一次 `dotnet restore src/Gouzhu/Gouzhu.csproj` 再构建。

### Windows MSIX 打包（自签名）

```powershell
# 1. 生成与 Package.appxmanifest 中 Publisher（CN=Gouzhu）一致的自签名证书
$cert = New-SelfSignedCertificate -Type Custom -Subject 'CN=Gouzhu' `
  -KeyUsage DigitalSignature -FriendlyName 'Gouzhu Self Signed' `
  -CertStoreLocation 'Cert:\CurrentUser\My' `
  -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3', '2.5.29.19={text}')
$pwd = ConvertTo-SecureString 'GouzhuPfx!2026' -Force -AsPlainText
Export-PfxCertificate -Cert $cert -FilePath "$PWD\cert.pfx" -Password $pwd

# 2. 生成 x64 MSIX
dotnet publish src/Gouzhu/Gouzhu.csproj `
  -f net11.0-windows10.0.19041.0 -c Release `
  -p:WindowsPackageType=MSIX -p:GenerateAppxPackageOnBuild=true `
  -p:UapAppxPackageBuildMode=SideloadOnly -p:AppxBundle=Never `
  -p:AppxPackageSigningEnabled=true `
  -p:PackageCertificateKeyFile="$PWD\cert.pfx" -p:PackageCertificatePassword=GouzhuPfx!2026
```

MSIX 需要先安装 `.cer` 到「本地计算机 → 受信任人」，否则会提示证书链不受信任。

## 自动发布（GitHub Actions）

工作流：[.github/workflows/release.yml](.github/workflows/release.yml)

- **打 tag 发布**：推送 `v*` 标签（如 `v1.0.0`）后，自动构建并创建 GitHub Release，产物命名：

  | 平台 / 文件 | 产物 |
  | --- | --- |
  | Android（arm64 APK） | `Gouzhu-<version>-android-arm64v8.apk` |
  | Windows（x64，自签名 MSIX） | `Gouzhu-<version>-windows-x64.msix` |
  | Windows 证书 | `Gouzhu-<version>-windows-x64.cer` |
  | 自动更新清单 / 校验和 | `update-manifest.json`、`SHA256SUMS.txt` |

- MSIX 采用 **self-contained** 打包（内置 .NET 运行时与 Windows App SDK，约 120 MB），目标机器无需预装运行时
- Windows 与 Android 均优先使用 GitHub Secrets **长期固定签名密钥**（未配置时自动回退临时自签名 / 缓存 debug keystore）：配置后新电脑只需首次安装 `.cer`，后续发版可直接覆盖升级，无需重装证书
- **手动触发**：Actions 页面 `Run workflow` 只上传 Artifact（版本号自动使用 `0.0.<run_number>`），不创建 Release

#### 配置 Windows 长期签名证书（推荐，10 年有效期）

1. 在本机运行项目提供的脚本（交互式输入强密码，默认输出到 `Desktop\gouzhu-win-cert`，**切勿提交到仓库**）：

```powershell
pwsh -File tools/new-windows-signing-cert.ps1
```

脚本会自动生成 `CN=Gouzhu`（与 `Package.appxmanifest` 的 `Publisher` 一致）的 10 年期代码签名证书，导出 `GouzhuSigning.pfx` 和 `Gouzhu.cer`，并把 `.pfx` 的单行 Base64 复制到剪贴板。

2. 在 GitHub 仓库 **Settings → Secrets and variables → Actions** 中添加：

   | Secret 名称 | 说明 |
   | --- | --- |
   | `WINDOWS_CERT_BASE64` | 脚本复制到剪贴板的 `.pfx` 单行 Base64 字符串 |
   | `WINDOWS_CERT_PASSWORD` | 生成 `.pfx` 时设置的强密码 |

#### 配置 Android 固定签名密钥（推荐）

1. 在本机生成一次 keystore（**妥善备份，切勿提交到仓库**）：

```bash
keytool -genkeypair -v -keystore gouzhu-release.keystore -alias gouzhu \
  -keyalg RSA -keysize 2048 -validity 10000
```

2. 将 keystore 转为 Base64（PowerShell）：

```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes("gouzhu-release.keystore")) | Set-Clipboard
```

3. 在 GitHub 仓库 **Settings → Secrets and variables → Actions** 中添加：

   | Secret 名称 | 说明 |
   | --- | --- |
   | `ANDROID_KEYSTORE_BASE64` | 上一步生成的 keystore Base64 字符串 |
   | `ANDROID_KEYSTORE_PASSWORD` | keystore 密码 |
   | `ANDROID_KEY_ALIAS` | 密钥别名（如 `gouzhu`） |
   | `ANDROID_KEY_PASSWORD` | 可选，密钥密码；不填时默认与 `ANDROID_KEYSTORE_PASSWORD` 相同 |

```bash
git tag v1.0.0
git push origin v1.0.0
```

## 数据存储位置

| 内容 | Windows | Android |
| --- | --- | --- |
| 数据库 | `%LOCALAPPDATA%\Gouzhu\com.gouzhu.app\Data\gouzhu.db3` | `/data/user/0/com.gouzhu.app/files/gouzhu.db3` |
| 偏好设置 | `...\Gouzhu\com.gouzhu.app\Settings\preferences.dat` | SharedPreferences |
| 安全存储（WebDAV 口令） | `...\Settings\securestorage.dat` | Android Keystore |
| 默认备份目录 | `文档\苟住备份` | `.../files/Backups` |

> Windows 目录中的 `Gouzhu` 来自 `Package.appxmanifest` 的 `PublisherDisplayName`；旧版本使用模板默认的 `User Name`，新版首次启动会自动迁移数据库与设置并清理旧目录。

## 备份与恢复

入口：**设置 → 数据管理 → 备份与恢复**

- **本地**：JSON 备份（分类 / 指标 / 记录，保留 Id），默认保存到文档目录，自动清理最旧文件
- **WebDAV**：设置服务器地址、用户名、应用密码、远程目录与加密口令后即可上传 / 恢复；文件为 `.gzbak`，AES-256-GCM 加密
- 恢复为**覆盖式**，执行前有二次确认

详细设计见 [数据备份方案](doc/数据备份方案.md)。

## 架构说明

- **严格 MVVM**：所有业务逻辑在 ViewModel；XAML 代码后置只保留视图相关行为（手势、生命周期）
- **依赖注入**：`MauiProgram` 中注册服务、ViewModel 与页面；页面通过构造函数注入 ViewModel
- **异常判断**：`MetricEvaluationService.CheckAbnormal(record, metric)` 统一封装；双数值任一越界即整体异常
- **图表数据**：ViewModel 将 `MetricRecord` 转换为 `DateTimePoint` / `LiveCharts2` 序列，View 只负责绑定
- **数据库升级**：`EnsureCreated` + `PRAGMA table_info` 检查并 `ALTER TABLE ADD COLUMN`，兼容旧库

## 文档

- [开发文档](doc/开发文档.md) — 需求、架构、数据模型、界面模块、样式、验证记录
- [数据备份方案](doc/数据备份方案.md) — 备份格式、加密、WebDAV、恢复策略
- [产品需求文档](doc/Gouzhu_PRD.md) — 原始 PRD

## 开发规范

见 [AGENTS.md](AGENTS.md)：严格 MVVM、微软官方 DI、LiveCharts2 数据转换在 ViewModel、异常判断封装、明暗主题与卡片阴影、源码在 `src`、文档在 `doc`。

## 已知限制

- iOS / MacCatalyst 未验证（需 macOS + Xcode）
- Android APK 使用调试签名、仅 arm64-v8a，适合个人安装
- WebDAV 已在本地测试服务器验证，真实服务（坚果云 / Nextcloud）需自备账号测试
- 恢复为覆盖式，暂不支持合并导入
- 分类删除后指标归入"未分类"，历史记录不受影响

## 版本

当前版本：**1.0**（`ApplicationVersion` 1）

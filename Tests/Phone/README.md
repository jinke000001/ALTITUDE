# 手机输入回归

在 ALTITUDE 根目录运行。只对本机、项目自己的服务和合成输入做自动测试。真机操作、Wi-Fi、画面和最终手感见 [试玩卡](../../Tools/Phone/试玩卡.md)。

## 入口

|命令|范围|
|---|---|
|`python3 -B Tests/Phone/FirstUse.py`|离线读取 Mac 源码当前可选顺序，核对网页与原生按钮、练习场和开局门槛。用 Swift 和合成重力直接测试正式 InputGate，不启动应用、网络、相机或设备。|
|`python3 -B Tests/Phone/Offline/OfflineMenu.py`|将实际 Mac 菜单、PhoneLink 与 InputGate 在内存中接起来，验证换项、启程、暂停、故障、恢复及重试。只用 Swift 和 .NET 10，不监听端口。|
|`SERIES=pad01 Tests/Phone/FiveSports.sh`|实际插件分别与 macOS WebKit 和 iOS 连接类对测。模拟两种握姿、五项运动和两个练习，比较回传轴值与 SwiftUI 圆点的真实渲染位置。|
|`Tests/Phone/Harness.sh && SERIES=pad02 FIVE_SPORTS=1 node Tests/Phone/BrowserCheck.cjs`|Chromium 在回环地址上模拟 5 个横屏尺寸的安全区、三指并发、拖出、取消和回正。|
|`python3 -B Tests/Phone/PackageCheck.py`|只读核验插件签名、C# 导入和内嵌网页。追加 `--app Builds/版本号/ALTITUDE.app` 检查导出包。可用 `--trace` 指定匿名 CSV 核验字段和采集连续性。|
|`Tests/Phone/run.sh`|准备锁定测试包，先跑纯本地检查，再用 127.0.0.1 核验原生和网页会话。|
|`Tests/Phone/run.sh --same-host`|额外在 Mac 的私有网络接口短暂监听。实际加载 Assets 的 Mach-O，通过匿名管道将内存纹理交给本机模拟扫码器，启动自有 Swift 客户端与临时浏览器，无需 iPhone。|
|`SERIES=本次编号 Tests/Phone/BridgeCheck.sh --stream`|独立进程分别运行 .NET 接收端和 Swift 发送端，连续 120 秒模拟转向。记录中同项目 0、比赛状态 2 的两次回正之间是连续转向片段。|
|`SERIES=本次编号 Tests/Phone/MotionCheck.sh --strict`|原生模拟连续转向 120 秒。|
|`SERIES=本次编号 Tests/Phone/NativeBundleCheck.sh --soak`|真实插件、同一 Mac 内加密传输、模拟重力、30 分钟耐久和结束后 9 次故障注入。|
|`SERIES=本次编号 Tests/Phone/VisualReview.sh`|在 macOS 对同一个 SwiftUI 控件做尺寸与可读性检查。|

单独运行时将“本次编号”换成新的短英文或数字。长测与性能跑分尽量错开。临时产物在 `.work/Phone/`，结果在 `Evidence/Phone/`。请勿将二维码、真实配对数据或原始姿态文件对外发送。

## 首用离线复核

`FirstUse.py` 可追加 `--mac Builds/版本号/ALTITUDE.app` 和 `--ios 本地目录/AltitudePad.app`，读取已有未配置签名的 iOS 构建及 Mac 权限说明。无需配置设备、证书、Unity 或 Node。需要 Python 3、系统 Swift 编译器与 macOS SDK。输入源固定为脚本旁边的 `GripCheck.swift` 和当前 `Tools/Phone/Mac/InputGate.swift`。脚本解析当前源码识别可选项目，屏幕切换由测试驱动，无法代替验收导出包菜单。

合成玩家从正对屏幕开始，绕屏幕法线转向，再绕水平轴调节握角。核对前置相机在左和右时，屏幕与桌面 45°、52°、60° 三种倾角，灵敏度 80%、100%、125% 下的双轴死区、3% 回正和 5% 起步阈值、满量程及换项。标准档 ±3% 相当于转向约 2.08°、俯仰 1.73°，±5% 相当于 2.91°、2.15°。姿态与屏幕的位置关系仍待实体 iPhone 核实。

保留一项风险复现。屏幕与桌面只成 20° 时，Mac 拒绝以此为零点。30° 时可校准，随后前推 22° 会触发倾角保护。此时只能松开踏板，抬高手柄，重新校准再主动继续。真机验收要分别观察握姿保护和无线断线，不能把两者混为一项。

`Offline/OfflineMenu.py` 另需 .NET 10 和同一版的 `Tests/QA/RecordBoundary.cs`、`world_review.py`、`arch_review.py`。它编译当前游戏的菜单、Update 和输入方法，使用正式 PhoneLink 与 InputGate。Swift 的临时库只用内存模拟设备，禁用传输和相机，世界、局内推进和本地记录用 QA 的内存实现。每次运行输出来源 SHA256。左右横握和触控三轮分别向前、向后各走完一次当前菜单，验证回正后出发、保留倒计时按键、复位、暂停、静默 240 ms、手动恢复、重试和返回山图。另在每轮内交替注入 10 次不同通道连接。此处直接模拟连接事件，无扫码动作，不能计入真实通道切换或 30 分钟的验收次数。

### 继续时抢按踏板

给 `Offline/OfflineMenu.py` 追加 `--early-pedal`，检查暂停期间倾斜手机，点继续，在新画面第一个样本按住踏板 550 毫秒，再只松踏板、只回正转向、最后双轴一起回中的顺序。反方向轮次用 Mac 回车替代手机继续，早于首个暂停样本。门槛保持到两个方向都回中，期间应保持连接。

程序直接使用当前源码，也可追加 `--candidate .work/Phone/flow-v4` 对比同目录候选 InputGate.swift、NativeBridge.swift、PhoneLink.cs。旧版 46d9edee 对应源码在此扩展测试暴露过残留角度，详见本机 Evidence/Phone 的 111–124。默认场景不刻意抢按。修订版让接收器在等待松手时返回不可用的控制样本年龄，传感器停滞判断仍读取原始时间。

## 复核对象

- `BridgeCheck.sh` 与 `BridgeCheck.sh --touch` 用 .NET 载入实际 `PhoneLink.cs`、`PadEvidence.cs` 和 `AltitudePhone.bundle`，只替代 Unity 的纹理分配和测试参数。指定 SERIES 时记录匿名的模拟 phone.csv。控制器端分别用 Swift 的原生连接逻辑和 Chromium 的触摸事件。用 `WebKitCheck.sh` 另查 macOS WKWebView。三者都无法代表真实 iOS 扫码、权限和无线延迟。
- `GateCheck.sh` 检查输入范围、按键松开、菜单、转向方向、两轴分离、传感器停滞、过期包、换项和掉线锁定。只在内存中推进模拟时间。
- `SessionCheck.cjs` 使用短时测试会话检查来源、其他设备、同一设备重入及过期。生产邀请和重连窗口各为 120 秒。专用测试只在本机回环地址启动监听，缩短为 1.2 秒。
- `Replay.sh` 离线重算原始姿态投影及接收状态。原始流从校准后才开始时，首个回正前的样本明确跳过。应用实际使用的轴还会受重置、切换和游戏状态约束。
- `AnalyzeCheck.py` 与 `FramesCheck.py` 校验工具本身，所有样本均为人工构造，包含缺失数据、分位数、单位、帧率换算、帧号重复和阈值边界。

## 本机复测条件

Mac arm64、Xcode 27.3、Swift 6.4.4、Python 3.9.6、Node 26.13.1、Google Chrome 和 .NET 10。可选依赖只装在项目暂存区。初次运行 prepare.sh 会从官方来源取锁定包及 Phone Wand v0.10.0，核对归档并在内存中试跑上游会话。游戏和手机端均可离线编译，不依赖这些回归工具。

新版耐久对照在 `NativeBundleCheck.sh --soak` 后追加 `--multi`。沿用合成重力严格 60 Hz，记录最后一次会话的初始回正并切换 10 次项目、横握方向和灵敏度。回放从首帧核验。裸 `--soak` 沿用旧 0 与 5 之间的换项顺序和记录起点。两者均在同一 Mac 的私有接口自发自收，未切换触控与体感传输通道。正式的真机耐久和输入模式切换仍需独立测试。

首尾静置统计对齐模拟器的原始采样时钟。启用 --multi 会在正式计时前开始采集，接收相对时间与主动转向时刻有偏移。新脚本让首尾静置各持续 60.25 秒，要求已回正采样跨度不少于 60 秒且双轴、踏板始终为零。以下离线检查只支持本机合成重力的 1,800 秒 --multi 档。96 是旧时窗，后续日志去掉 --legacy-window。不要对真实手机记录使用仿真时钟推算。

```sh
swiftc -parse-as-library -swift-version 5 -D SOAK_CLOCK_CHECK Tests/Phone/SoakClock.swift -o .work/Phone/clock-check
.work/Phone/clock-check --multi-trace --legacy-window < Evidence/Phone/96-native-synthetic.csv
```

## 对照已导出的独立包

以下是开发复测命令。示例固定 0.1.21，换包时同时替换路径和对应源码提交。通过本机生成的 `Evidence/<版本>/app.sha256` 核对程序、Info.plist、Assembly-CSharp.dll 和插件四个文件。再查插件签名、网页和本地网络说明。证据目录未纳入 Git，复测须使用该次构建留下的原始清单。`--revision` 只接受十六进制提交号，核对提交中的项目版本号。省略时测试当前源码。

```sh
app=Builds/0.1.21/ALTITUDE.app
rev=d0a15dd
python3 -B Tests/Phone/AppCheck.py --app "$app" --revision "$rev"
python3 -B Tests/Phone/Offline/OfflineMenu.py --app "$app" --revision "$rev" --early-pedal
```

第二条使用独立包编译好的 PhoneLink。菜单函数取对应提交，体感、触控、网络和场景使用内存替身。切换每个项目两遍，再查出发、按住踏板、暂停、提前按键、重连、重试及模拟输入通道切换。只检查游戏接受的控制值，不验证运动物理或实际画面。测试不会打开游戏、写玩家记录或连接设备。

下列命令会让正式插件在一个私有地址和随机端口监听，客户端均在同一 Mac。编号不能与已有结果重复。只需校验依赖时用 `--prepare` 替代 `--same-host ... --stream`，不打开网络端口。

```sh
python3 -B Tests/Phone/AppCheck.py --app "$app" --revision "$rev" --same-host pad12 --stream
```

- 加载独立包里的 PhoneLink 和 AltitudePhone.bundle，测试分配的纹理只用于内存配对。PadEvidence 取指定源码，原生连接使用 Swift 合成姿态，触控使用 Chromium 无界面手势。`--stream` 增加 120 秒模拟连续转向。模拟抢按在单独一段中进行，直接核查恢复第一包的油门、刹车与双踏板。CSV 只含已送出的踏板值，不能用回放推断被拦截的按键。
- 最后做 10 次模拟配对、10 次切换项目以及 9 次故障注入。默认主动段 12 秒，追加 `--soak` 改为 30 分钟。记录保存在 `Evidence/Phone/<编号>-mac-<版本>/`。只提供接收端模拟结论。
- 需要集中测手机时，用 `--plan 新编号` 只打印独立包的手动启动命令。此命令尚未用于实机。Mac 普通玩家记录隔离，禁用自动截图和录屏。实际执行打印出的命令会记录游戏帧、按键和原始姿态，保留在本机。仍需独立采集显示时间及高速录像。扫码时不要拍屏。

## 耐久时钟复核

`SoakAudit.py` 只分析新版合成 `--soak --multi`，读取计时起止和采集时刻的单调时钟及 UTC 标记。每个独立重力样本都按生成器原始时间还原角度。检查项目、握法、灵敏度、回正、双踏板配对、首尾各 60 秒、序号间隙和九次注入恢复。UTC 标记用于对照外部事件，同机时钟差不能当作手到画面的延迟。

```sh
python3 -B Tests/Phone/SoakAudit.py Evidence/Phone/129-soak.log Evidence/Phone/129-native-synthetic.csv
```

`--preview` 仅查看运行中的完整行，不出合格结论。TIMER 指模拟重力源唤醒间隔，POLL 指脚本取走接收缓冲区的间隔，接收时间戳来自插件自身。三者请分开查看。

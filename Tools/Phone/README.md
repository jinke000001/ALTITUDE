# 折云山手柄

玩家入口见 [两分钟试玩卡](试玩卡.md)。如果 iPhone 已安装新版手柄，建议只按一次 **M**，用手柄扫描 Mac 上的码。想免安装试玩，可以按 **T** 用系统相机扫码，网页只提供触控。

在新版手柄的菜单、暂停或结算画面点「改用触控」或「改用体感」。等右上角显示新的输入方式，松开两个拇指，横握点「松手回正」，再点「出发」或「继续」。整局保留同一连接，倒计时或游玩中需先暂停。重新按 M 或 T 会生成新码。旧版只保留原来的输入方式。

在「计时 / 自由」旁点「山图」可展开或收起路线图。滑雪完赛后，左侧「接力骑行」直接选中金松木道，松手回正后再出发。底部「再来一次」仍重试滑雪，右侧「山图」可换项目。

两种入口共用一个手机控制位。游戏只在玩家主动配对时开启监听，切换运动保留连接并清空旧动作和校准。普通启动不记录姿态。

## 设备与构建

- **Mac 独立包** 内含 `Assets/Altitude/Phone/Plugins/AltitudePhone.bundle`，无需常驻中转进程。插件目标为 Apple Silicon、macOS 13 起。复建用 `Tools/Phone/build-mac.sh`，默认只在 `.work/Phone/` 生成本机临时签名包。需要替换插件时请先退出 Unity，再运行 `Tools/Phone/build-mac.sh install`。旧插件保留在对应临时目录的 `previous-AltitudePhone.bundle`。
- **网页触控** 用 **T** 配对，直接进入浏览器。左侧滑动可同时控制两轴，下拉抬头，上推俯冲。触控不请求动作权限。
- **原生体感及触控** 用 **M** 配对。iOS 17 起，打开 [AltitudePad.xcodeproj](iOS/AltitudePad.xcodeproj)。`Tools/Phone/build-ios.sh` 离线编译 arm64 真机目标，禁用签名，不会安装。实际装机需设备持有人在 Xcode 选择自己的签名团队和 iPhone 再运行，遇到系统安全设置或条款由持有人决定。个人免费团队的描述文件有效 7 天，到期需要重新构建安装。参见 [Apple 真机运行说明](https://developer.apple.com/documentation/xcode/running-your-app-on-simulated-or-physical-devices) 与 [Apple 个人团队说明](https://developer.apple.com/help/account/basics/about-your-developer-account/)。

## 会话与输入

- Mac 只在一个启用的物理接口私有 IPv4 地址监听，接受同子网设备。没有合适地址就提示连接 Wi-Fi。仅支持首个可用的 en 接口，访客网络隔离、多网卡或 VPN 可能导致无法连接。关闭手柄或退出应用时停止监听。
- 一次性二维码有效 120 秒。首次配对后关闭网页分发端口，只允许原设备本次会话在断开后 120 秒内重连。为保护隐私，不将配对码写入游戏日志，也不将手机输入转为系统键鼠事件。
- 网页触控用 HTTP 与 WebSocket，严格限定网页来源，一次性随机值放在地址片段并在页面载入时清除。只在可信 Wi-Fi 使用，无法防止同网窃听。原生手柄的体感与触控共用 Network.framework 的 TLS 预共享密钥，要求协商到指定套件，不安装根证书，不降级到明文。连接码由 App 内相机直接识别，只处理二维码元数据。
- 原生从 [Core Motion](https://developer.apple.com/documentation/coremotion/getting-processed-device-motion-data) 取融合重力，以横握姿势为零点。默认转向死区 0.85°，满舵 42°，俯仰死区 1.1°，满量程 22°。网页摇杆死区 3 个 CSS 像素，原生触控死区 3 点。灵敏度三档为 80%、100%、125%。
- 服务端每 40 ms 发送一次心跳，拒收超过 160 ms 的回声、旧场景、重复序号和倒退的时间戳。220 ms 没有有效输入会清空并锁定，显式切后台尽早清空。恢复后需要回正并主动继续。传感器失效时不会把旧样本当成新数据。手机只能提交手柄动作，无文件、编辑器或命令接口。
- Unity 主线程在 `Update` 里轮询 `PhoneLink`，暂停时也要继续。仅在状态或项目变化时调用 `SetState`。同一项目倒计时进入比赛允许保留已按的油门。重置后或带倾角继续时，等待新的中立样本。双踏板都松开、两个方向回到 ±3% 以内后解除 WaitingForCenter。断流时转到失联恢复流程。

## 测量和回放

独立包实测时同时设置 `-altOut` 指向新的本地记录目录并加 `-altRecord 1`。显式记录会在本机保存重力、按键及时间序列，保持文件私有。普通启动无需该参数。退出后按需执行下列命令，路径用实际记录目录替换。真机示例未运行。

```sh
python3 Tools/Phone/analyze.py Evidence/Phone/real/phone.csv --source iphone --allow-switch
Tests/Phone/Replay.sh Evidence/Phone/real/phone.csv
python3 Tools/Phone/frames.py --template > Evidence/Phone/real/turns.csv
python3 Tools/Phone/frames.py Evidence/Phone/real/turns.csv --source camera
```

- `phone.csv` 每行的 `motion` 表示当前输入方式，1 为体感、0 为触控。`events.tsv` 的 `controller` 行以 `transport=native`、`web`、`none` 区分原生、网页和停止监听。原生触控是 `transport=native motion=False`。`axes.csv` 的 `source` 标识游戏实际采用的输入。旧日志若无 `transport`，单凭触控样本不能判定是网页还是原生。
- **换源检查** 默认拒绝同次采集内改变输入方式。新版手柄使用 `--allow-switch` 分段统计，换源时必须同连接、日志连续、四轴归零、处于非比赛状态且未回正。跨段只比较 Mac 接收时刻，单列超过 100 ms 的间隔、序号缺口与锁定状态。`--json` 的 `input_mode_changes` 逐次记录边界。切换项目不计为切换输入。离线验证与已知限制见 [同次配对切换](../../Tests/Phone/Mode/README.md)。
- `analyze.py` 以 index 重新从 1 开始作为新采集段。首帧若已回正，日志只反映后续再次回正的时间。JSON 的 first_center_in_window_ms 沿用采集起点为零的时间戳，first_center_since_first_sample_ms 以该窗口首帧为零。二者只统计窗口内第一个有效回正动作，包含等待和操作时间。判断漂移只检查已确认静置的完整 60 秒窗口内的转向峰值。可用 `--capture 1 --from-ms 10000 --to-ms 130000` 选择一段连续转向，`--json` 输出明细。只对 raw=1 的不同采样计算接收间隔，分位数用最近秩法。echo_ms 是该样本到达时最近的回声耗时，包含调度延迟。序号缺口可能来自主动过滤，无法直接解释为丢包。尾部断流不会产生新样本，需核对游戏事件。网页心跳不代表姿态采样率。
- `Replay.sh` 在离线接收器重放已接收的姿态、已交付踏板、动作与屏幕状态。首个回正之前缺失的零点不会补造。此测试不重现网络时延、摄像机或车辆。原始记录保留了可能被游戏屏蔽的操作，实际应用的控制量另查 `axes.csv`。
- `frames.py` 用同一高速相机的原始逐帧序列。先确认整段逐帧保留且拍摄速率已知。变速、漏帧、补帧、方向或时间基不明时留空待核。模板预排左右各 20 次，可按实测调整次序。clip 填匿名片号，camera_fps 与 playback_fps 分别填拍摄和播放帧率，支持 240000/1001 这样的精确分数。hand、applied、body 填首次看到手动、已应用舵量变化和车身响应的帧号，前一帧都要清晰可辨。applied_turn 和 body_turn 填实际方向 L 或 R，确定无响应填 none 并记录最后可观察帧 through。仅当差值加一帧仍不超过 100 ms 才计入达标次数。另核对车身、拍摄方式和同版同档，网络回声不能代替录像。
- `Tests/Phone/prepare.sh` 只为开发测试准备可选依赖。校验版本、归档和源码，在 `.work/Phone` 使用锁定的 npm 包，不写全局配置。具体复测入口见 [控制器回归](../../Tests/Phone/README.md)。

## 技术来源

- 对 [Phone Wand v0.10.0](https://github.com/wildwinter/phone-wand/releases/tag/v0.10.0) 做过隔离试验，许可为 [MIT](https://github.com/wildwinter/phone-wand/blob/v0.10.0/LICENSE)。[Unity 客户端](https://github.com/wildwinter/phone-wand/blob/v0.10.0/docs/clients/unity.md) 目标为 Unity 6.4。本机在隔离目录运行原版会话、虚拟发送器与 Unity 包的纯 C# 核心，见[复用对照](../../Tests/Reuse/Pad/README.md)。未把上游包导入主工程，未在真机 Safari 验证。[手机连接流程](https://github.com/wildwinter/phone-wand/blob/v0.10.0/docs/phones.md) 依赖处理本地证书警告，[中转服务](https://github.com/wildwinter/phone-wand/blob/v0.10.0/packages/relay/src/server.ts) 默认监听所有地址。[会话默认值](https://github.com/wildwinter/phone-wand/blob/v0.10.0/packages/relay/src/session.ts) 在模拟静默恰满 500 ms 时仍保持按键，501 ms 才释放。正式包没有引入这个中转服务或其代码。
- 复用工作区自制「手机遥控器」的本地连接思路，结合 [Apple 网络配对示例](https://developer.apple.com/videos/play/wwdc2019/713/)、[本地网络权限说明](https://developer.apple.com/documentation/technotes/tn3179-understanding-local-network-privacy) 和 [W3C 设备方向事件规范](https://www.w3.org/TR/orientation-event/)。浏览器动作传感器需要安全上下文，普通局域网 HTTP 页面只开放触控。
- 测试用 TypeScript 5.9.3 和 Playwright Core 1.66.0 均为 Apache-2.0，只在开发机隔离运行。游戏、手机应用和触控页不带这些工具。手机图标及界面中的山峰与桥由本项目矢量绘制。
